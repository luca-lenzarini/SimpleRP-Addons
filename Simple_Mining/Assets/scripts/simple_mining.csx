using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Sandbox;
using Dxura.RP.Game;

Log.Info( "[Simple Mining] v0.2.0 | CSX loaded" );

public sealed class SimpleMiningOptions
{
    // Enable only for testing if the custom equipment prefab cannot be loaded.
    public bool AllowNativePryBar { get; set; } = false;
    public string JobTag { get; set; } = "Mining";
    public int OrePerRockMin { get; set; } = 1;
    public int OrePerRockMax { get; set; } = 3;
    public int BagCapacity { get; set; } = 30;
    public int UnitPrice { get; set; } = 50;
    public string BuyerModel { get; set; } = "models/citizen/citizen.vmdl";
}

public sealed class SimpleMiningPlaceCommand : ICommand
{
    public string Command => "simpleminingrock";
    public string Help => "Place or move the single test rock where you are looking.";
    public bool IsUsableWhileDead => false;
    public string[] RequiredPermissionIds => new string[] { "simple-mining.manage" };

    public bool ExecuteHost( Player caller, string[] args, string raw )
    {
        var system = SimpleMiningSystem.FindCurrent();
        if ( !Networking.IsHost || !caller.IsValid() || caller.IsDead || !system.IsValid() ) return false;
        system.PlaceRock( caller );
        return true;
    }
}

public sealed class SimpleMiningHitCommand : ICommand
{
    public string Command => "simplemininghit";
    public string Help => "Mine the test rock with a currently equipped pickaxe.";
    public float? CooldownOverride => 0.1f;
    public bool IsUsableWhileDead => false;
    public bool ExecuteHost( Player caller, string[] args, string raw )
    {
        var system = SimpleMiningSystem.FindCurrent();
        if ( !Networking.IsHost || !system.IsValid() ) return false;
        system.TryMine( caller );
        return true;
    }
}

public sealed class SimpleMiningPlaceBuyerCommand : ICommand
{
    public string Command => "simpleminingbuyer";
    public string Help => "Place or move the temporary ore buyer.";
    public bool IsUsableWhileDead => false;
    public string[] RequiredPermissionIds => new string[] { "simple-mining.manage" };
    public bool ExecuteHost( Player caller, string[] args, string raw )
    {
        var system = SimpleMiningSystem.FindCurrent();
        if ( !Networking.IsHost || !system.IsValid() ) return false;
        system.PlaceBuyer( caller );
        return true;
    }
}
public sealed class SimpleMiningBagCommand : ICommand
{
    public string Command => "simpleminingbag";
    public string Help => "Check your session ore bag.";
    public bool IsUsableWhileDead => false;
    public bool ExecuteHost( Player caller, string[] args, string raw )
    {
        var system = SimpleMiningSystem.FindCurrent();
        if ( !Networking.IsHost || !system.IsValid() ) return false;
        system.ShowBag( caller, false );
        return true;
    }
}
public sealed class SimpleMiningInspectCommand : ICommand
{
    public string Command => "simplemininginspect";
    public string Help => "Inspect the ore buyer.";
    public bool IsUsableWhileDead => false;
    public bool ExecuteHost( Player caller, string[] args, string raw )
    {
        var system = SimpleMiningSystem.FindCurrent();
        if ( !Networking.IsHost || !system.IsValid() ) return false;
        system.ShowBag( caller, true );
        return true;
    }
}
public sealed class SimpleMiningSellCommand : ICommand
{
    public string Command => "simpleminingsell";
    public string Help => "Look at the buyer and sell ore: /simpleminingsell all or /simpleminingsell 1";
    public bool IsUsableWhileDead => false;
    public bool ExecuteHost( Player caller, string[] args, string raw )
    {
        var system = SimpleMiningSystem.FindCurrent();
        if ( !Networking.IsHost || !system.IsValid() ) return false;
        if ( args == null || args.Length != 1 )
        {
            if ( caller.IsValid() ) PlayerExtensions.ChatWarn( caller, "Usage: /simpleminingsell all or /simpleminingsell <quantity>" );
            return true;
        }
        system.Sell( caller, args[0] );
        return true;
    }
}
public sealed class SimpleMiningBag
{
    public Player Player;
    public Guid ConnectionId;
    public long SteamId;
    public int Ore;
    public bool Selling;
}
public sealed class SimpleMiningReward
{
    public SimpleMiningBag Bag;
    public int Ore;
    public uint Amount;
    public Task<bool> Payment;
}

public sealed class SimpleMiningSystem : BaseSystem, IGameEvents
{
    private const string PickaxePrefab = "simple_mining/equipment/w_pickaxe.prefab";
    private const string NativePryBarPrefab = "gameplay/equipment/job/pry_bar/w_pry_bar.prefab";
    private const string RockPrefab = "simple_mining/entities/silver_ore.prefab";
    private const int MaxHealth = 100;
    private const int Damage = 25;
    private const float BuyerRange = 120f;
    private GameObject buyer;
    private readonly Dictionary<long, SimpleMiningBag> bags = new Dictionary<long, SimpleMiningBag>();
    private readonly Random random = new Random();
    private float nextBagSweep;
    private const float RespawnSeconds = 15f;
    private const float Range = 100f;
    private const float HitInterval = 0.55f;
    private SimpleMiningOptions options = new SimpleMiningOptions();
    private GameObject rock;
    private readonly List<SimpleMiningReward> pendingRewards = new List<SimpleMiningReward>();
    private Vector3 rockPosition;
    private int health;
    private bool placed;
    private float respawnAt;
    // Shared per rock: the test rock can take at most one successful hit per interval.
    // This also avoids an unbounded per-player cooldown table.
    private float nextHit;

    protected override void OnSystemConfigured()
    {
        options = Context.GetConfig<SimpleMiningOptions>() ?? new SimpleMiningOptions();

        options.BagCapacity = Math.Clamp( options.BagCapacity, 1, 1000 );
        options.OrePerRockMin = Math.Clamp( options.OrePerRockMin, 1, options.BagCapacity );
        options.OrePerRockMax = Math.Clamp( options.OrePerRockMax, options.OrePerRockMin, options.BagCapacity );
        options.UnitPrice = Math.Clamp( options.UnitPrice, 1, 100000 );
        if ( Networking.IsHost ) Log.Info( "[Simple Mining] v0.2.0 | session bags; /simpleminingrock and /simpleminingbuyer" );
    }

    public static SimpleMiningSystem FindCurrent()
    {
        var scene = Game.ActiveScene;
        if ( scene == null ) return null;
        foreach ( var system in scene.GetAllComponents<SimpleMiningSystem>() )
            if ( system.IsValid() && system.IsConfigured ) return system;
        return null;
    }

    private bool IsMiner( Player player )
    {
        if ( !player.IsValid() || player.IsDead || player.SteamId <= 0 || player.Job == null ) return false;
        if ( string.Equals( player.Job.Name, "Minerador", StringComparison.OrdinalIgnoreCase ) ) return true;
        if ( player.Job.JobTags == null || string.IsNullOrWhiteSpace( options.JobTag ) ) return false;
        foreach ( var tag in player.Job.JobTags )
            if ( string.Equals( tag, options.JobTag, StringComparison.OrdinalIgnoreCase ) ) return true;
        return false;
    }

    private bool HoldsPickaxe( Player player )
    {
        if ( !player.IsValid() ) return false;
        var equipment = player.CurrentEquipment;
        if ( !equipment.IsValid() || !equipment.IsDeployed || equipment.Owner != player || equipment.Resource == null )
            return false;
        var path = GameModeEquipmentDtoExtensions.PrefabPath( equipment.Resource );
        if ( string.IsNullOrWhiteSpace( path ) ) return false;
        path = path.Replace( '\\', '/' );
        return string.Equals( path, PickaxePrefab, StringComparison.OrdinalIgnoreCase ) || path.EndsWith( "/" + PickaxePrefab, StringComparison.OrdinalIgnoreCase )
            || (options.AllowNativePryBar && (string.Equals( path, NativePryBarPrefab, StringComparison.OrdinalIgnoreCase ) ||
               path.EndsWith( "/" + NativePryBarPrefab, StringComparison.OrdinalIgnoreCase )));
    }

    protected override void OnUpdate()
    {
        if ( !IsConfigured ) return;

        if ( Networking.IsHost )
        {
            PollRewards();
            if ( Time.Now >= nextBagSweep )
            {
                nextBagSweep = Time.Now + 1f;
                SweepBags();
            }
        }
        if ( Networking.IsHost && placed && !rock.IsValid() && Time.Now >= respawnAt )
            SpawnRock();

        // Input only requests action; host repeats all checks.
        var local = Player.Local;
        if ( !local.IsValid() || local.IsDead || Input.MouseCursorVisible || local.IsTyping ) return;
        if ( Input.Pressed( "use" ) )
        {
            var trace = Scene.Trace.Ray( local.AimRay, BuyerRange ).IgnoreGameObjectHierarchy( local.GameObject ).UseHitboxes().Run();
            if ( trace.Hit && trace.GameObject.IsValid() && trace.GameObject.Tags.Has( "simplemining_buyer" ) )
                SendCommand( "simplemininginspect" );
        }
        if ( IsMiner( local ) && HoldsPickaxe( local ) && Input.Pressed( "attack1" ) )
            SendCommand( "simplemininghit" );
    }

    private void SendCommand( string command )
    {
        foreach ( var chat in Scene.GetAllComponents<Dxura.RP.Game.Chat>() )
        {
            if ( !chat.IsValid() ) continue;
            chat.ExecuteCommandHost( command );
            break;
        }
    }

    private bool ActivePlayer( Player player )
    {
        return player.IsValid() && !player.IsDead && player.SteamId > 0 && player.IsConnected && !player.InVehicle;
    }

    private SimpleMiningBag GetBag( Player player )
    {
        SimpleMiningBag bag;
        if ( bags.TryGetValue( player.SteamId, out bag ) && bag.Player == player && bag.ConnectionId == player.ConnectionId )
            return bag;
        bag = new SimpleMiningBag();
        bag.Player = player;
        bag.ConnectionId = player.ConnectionId;
        bag.SteamId = player.SteamId;
        bags[player.SteamId] = bag;
        return bag;
    }

    private bool CurrentBag( SimpleMiningBag bag )
    {
        if ( !bag.Player.IsValid() || !bag.Player.IsConnected || bag.Player.ConnectionId != bag.ConnectionId ) return false;
        SimpleMiningBag current;
        return bags.TryGetValue( bag.Player.SteamId, out current ) && current == bag;
    }

    private void SweepBags()
    {
        var expired = new List<long>();
        foreach ( var pair in bags )
            if ( !CurrentBag( pair.Value ) ) expired.Add( pair.Key );
        foreach ( var id in expired ) bags.Remove( id );
    }

    public void OnPlayerDisconnectHost( long steamId )
    {
        if ( Networking.IsHost ) bags.Remove( steamId );
    }

    public void PlaceBuyer( Player caller )
    {
        if ( !Networking.IsHost || !ActivePlayer( caller ) ) return;
        var trace = Scene.Trace.Ray( caller.AimRay, 500f ).IgnoreGameObjectHierarchy( caller.GameObject ).UseHitboxes().Run();
        if ( !trace.Hit || (rock.IsValid() && trace.GameObject == rock) || (buyer.IsValid() && trace.GameObject == buyer) || trace.Normal.z < 0.7f )
        {
            PlayerExtensions.ChatWarn( caller, "Look at flat ground to place the ore buyer." );
            return;
        }
        GameObject obj = null;
        try
        {
            var model = Model.Load( options.BuyerModel );
            if ( model == null || model.IsError ) throw new Exception( "Buyer model not found: " + options.BuyerModel );
            obj = Scene.CreateObject( false );
            obj.Name = "Simple Mining - Ore Buyer";
            obj.Tags.Add( "simplemining_buyer" );
            obj.WorldPosition = trace.HitPosition + Vector3.Up;
            var renderer = obj.Components.Create<SkinnedModelRenderer>();
            renderer.Model = model;
            renderer.UseAnimGraph = true;
            var collider = obj.Components.Create<BoxCollider>();
            collider.Center = Vector3.Up * 36f;
            collider.Scale = new Vector3( 32f, 32f, 72f );
            collider.Static = true;
            var sign = Scene.CreateObject( false );
            sign.Parent = obj;
            sign.LocalPosition = Vector3.Up * 84f;
            var label = sign.Components.Create<TextRenderer>();
            label.Text = "Ore Buyer [E]";
            label.FontSize = 32f;
            label.Scale = 0.12f;
            label.Billboard = TextRenderer.BillboardMode.Always;
            sign.Enabled = true;
            obj.Enabled = true;
            if ( !obj.NetworkSpawn( new NetworkSpawnOptions { OwnerTransfer = OwnerTransfer.Fixed } ) ) throw new Exception( "Buyer NetworkSpawn failed." );
            if ( buyer.IsValid() ) buyer.Destroy();
            buyer = obj;
            PlayerExtensions.ChatSuccess( caller, "Ore buyer placed for this map session." );
        }
        catch ( Exception ex )
        {
            if ( obj.IsValid() ) obj.Destroy();
            Log.Warning( "[Simple Mining] buyer spawn failed: " + ex.Message );
            PlayerExtensions.ChatWarn( caller, "Could not spawn ore buyer. Check the server log." );
        }
    }

    private bool LookingAtBuyer( Player player )
    {
        if ( !ActivePlayer( player ) || !buyer.IsValid() ) return false;
        var trace = Scene.Trace.Ray( player.AimRay, BuyerRange ).IgnoreGameObjectHierarchy( player.GameObject ).UseHitboxes().Run();
        return trace.Hit && trace.GameObject == buyer;
    }

    public void ShowBag( Player player, bool atBuyer )
    {
        if ( !Networking.IsHost || !ActivePlayer( player ) ) return;
        if ( atBuyer && !LookingAtBuyer( player ) ) return;
        var bag = GetBag( player );
        PlayerExtensions.ChatInfo( player, "Silver ore: " + bag.Ore + "/" + options.BagCapacity + (bag.Selling ? " (sale pending)" : "") );
        if ( atBuyer )
            PlayerExtensions.ChatInfo( player, "$" + options.UnitPrice + " each | /simpleminingsell all or /simpleminingsell <quantity>" );
    }

    public void PlaceRock( Player caller )
    {
        if ( !Networking.IsHost || !caller.IsValid() || caller.IsDead ) return;
        var trace = Scene.Trace.Ray( caller.AimRay, 500f ).IgnoreGameObjectHierarchy( caller.GameObject ).UseHitboxes().Run();
        if ( !trace.Hit || (rock.IsValid() && trace.GameObject == rock) || (buyer.IsValid() && trace.GameObject == buyer) )
        {
            PlayerExtensions.ChatWarn( caller, "Look at the ground near you, not the existing rock." );
            return;
        }
        // A test-only command, not persistence or an administrative editor.
        if ( rock.IsValid() ) rock.Destroy();
        rock = null;
        rockPosition = trace.HitPosition + Vector3.Up * 19f;
        placed = true;
        respawnAt = Time.Now;
        SpawnRock();
        if ( rock.IsValid() ) PlayerExtensions.ChatInfo( caller, "Test rock placed. It is not saved across restarts." );
        else PlayerExtensions.ChatWarn( caller, "Rock prefab/model failed to load. Check the Simple Mining log." );
    }

    private void SpawnRock()
    {
        if ( !Networking.IsHost || !placed || rock.IsValid()  ) return;
        // Back off before attempting so a missing asset cannot spam the server every frame.
        respawnAt = Time.Now + RespawnSeconds;
        GameObject obj = null;
        try
        {
            var prefab = GameObject.GetPrefab( RockPrefab );
            if ( !prefab.IsValid() ) throw new Exception( "Missing rock prefab: " + RockPrefab );
            var sourceRenderer = prefab.GetComponentInChildren<ModelRenderer>( true, true );
            if ( !sourceRenderer.IsValid() || sourceRenderer.Model == null || sourceRenderer.Model.IsError )
                throw new Exception( "Rock prefab has no valid ModelRenderer model." );
            var model = sourceRenderer.Model;
            obj = Scene.CreateObject( false );
            obj.Name = "Simple Mining - Test Rock";
            obj.Tags.Add( "simplemining_rock" );
            obj.WorldPosition = rockPosition;
            var renderer = obj.Components.Create<ModelRenderer>();
            renderer.Model = model;
            renderer.Tint = Color.White;
            var size = model.Bounds.Size;
            if ( size.x <= 0f || size.y <= 0f || size.z <= 0f ) throw new Exception( "Invalid model bounds." );
            // Keep the authored ore shape; fit the rock to 36 units tall.
            obj.LocalScale = Vector3.One * (36f / size.z);
            obj.WorldPosition = rockPosition - model.Bounds.Center * obj.LocalScale;
            var collider = obj.Components.Create<BoxCollider>();
            collider.Center = model.Bounds.Center;
            collider.Scale = size;
            collider.Static = true;
            obj.Enabled = true;
            if ( !obj.NetworkSpawn( new NetworkSpawnOptions { OwnerTransfer = OwnerTransfer.Fixed } ) ) throw new Exception( "NetworkSpawn failed." );
            rock = obj;
            health = MaxHealth;
            nextHit = Time.Now;
            Log.Info( "[Simple Mining] test rock spawned | source: " + RockPrefab + " | model: " + model.Name );
        }
        catch ( Exception ex )
        {
            if ( obj.IsValid() ) obj.Destroy();
            Log.Warning( "[Simple Mining] spawn failed: " + ex.Message );
        }
    }

    public void TryMine( Player player )
    {
        if ( !Networking.IsHost || !IsConfigured || !ActivePlayer( player ) || !IsMiner( player ) || !HoldsPickaxe( player ) ||
             !rock.IsValid() || health <= 0 || Time.Now < nextHit || player.InVehicle ) return;

        // Recompute the ray and range on the host. No client-supplied target, position, health or amount.
        var trace = Scene.Trace.Ray( player.AimRay, Range ).IgnoreGameObjectHierarchy( player.GameObject ).UseHitboxes().Run();
        if ( !trace.Hit || trace.GameObject != rock ) return;
        nextHit = Time.Now + HitInterval;
        var bag = GetBag( player );
        if ( bag.Selling )
        {
            PlayerExtensions.ChatWarn( player, "Wait until your sale finishes." );
            return;
        }
        if ( bag.Ore >= options.BagCapacity )
        {
            PlayerExtensions.ChatWarn( player, "Ore bag is full. Visit the buyer." );
            return;
        }
        health = Math.Max( 0, health - Damage );
        if ( health > 0 )
        {
            PlayerExtensions.ChatInfo( player, "Rock: " + health + "/" + MaxHealth + " HP" );
            return;
        }

        // Commit break and collection together, entirely on the host.
        int count = Math.Min( options.BagCapacity - bag.Ore, random.Next( options.OrePerRockMin, options.OrePerRockMax + 1 ) );
        var broken = rock;
        rock = null;
        respawnAt = Time.Now + RespawnSeconds;
        bag.Ore += count;
        broken.Destroy();
        PlayerExtensions.ChatSuccess( player, "Rock broken! +" + count + " silver ore (" + bag.Ore + "/" + options.BagCapacity + ")" );
    }

    public void Sell( Player player, string request )
    {
        if ( !Networking.IsHost || !ActivePlayer( player ) ) return;
        if ( !LookingAtBuyer( player ) )
        {
            PlayerExtensions.ChatWarn( player, "Stand near and look at the ore buyer." );
            return;
        }
        var bag = GetBag( player );
        if ( bag.Selling ) { PlayerExtensions.ChatWarn( player, "Sale pending." ); return; }
        int count;
        if ( string.Equals( request, "all", StringComparison.OrdinalIgnoreCase ) ) count = bag.Ore;
        else if ( !int.TryParse( request, out count ) ) count = 0;
        if ( count <= 0 || count > bag.Ore )
        {
            PlayerExtensions.ChatWarn( player, "Invalid quantity. You have " + bag.Ore + " silver ore." );
            return;
        }
        uint amount = (uint)(count * options.UnitPrice);
        // Reserve the ore before starting payment. One in-flight sale per session bag.
        bag.Selling = true;
        bag.Ore -= count;
        try
        {
            var payment = player.PayHost( amount, "Simple Mining - Ore Sale", false );
            if ( payment == null ) throw new Exception( "No payment task returned." );
            var entry = new SimpleMiningReward();
            entry.Bag = bag;
            entry.Ore = count;
            entry.Amount = amount;
            entry.Payment = payment;
            pendingRewards.Add( entry );
        }
        catch ( Exception ex )
        {
            UncertainSale( bag, count, amount, ex.Message );
        }
    }

    private void UncertainSale( SimpleMiningBag bag, int count, uint amount, string reason )
    {
        // Transport failures may be ambiguous: do not grant a second payment or restore
        // ore automatically. Staff can reconcile using the log.
        bag.Selling = false;
        Log.Warning( "[Simple Mining] uncertain sale | steam=" + bag.SteamId + " | ore=" + count + " | amount=" + amount + " | " + reason );
        if ( CurrentBag( bag ) ) PlayerExtensions.ChatWarn( bag.Player, "Sale outcome uncertain. Contact staff; no automatic retry." );
    }

    private void PollRewards()
    {
        for ( int i = pendingRewards.Count - 1; i >= 0; i-- )
        {
            var entry = pendingRewards[i];
            if ( !entry.Payment.IsCompleted ) continue;
            pendingRewards.RemoveAt( i );
            if ( entry.Payment.IsCanceled || entry.Payment.IsFaulted )
            {
                UncertainSale( entry.Bag, entry.Ore, entry.Amount, "Payment task canceled or faulted" );
                continue;
            }
            _ = FinishReward( entry );
        }
    }

    private async Task FinishReward( SimpleMiningReward entry )
    {
        bool paid = await entry.Payment;
        var bag = entry.Bag;
        bag.Selling = false;
        if ( !paid )
        {
            if ( CurrentBag( bag ) )
            {
                bag.Ore += entry.Ore;
                PlayerExtensions.ChatWarn( bag.Player, "Sale refused. Your ore was returned." );
            }
            Log.Warning( "[Simple Mining] PayHost returned false." );
            return;
        }
        Log.Info( "[Simple Mining] sold " + entry.Ore + " silver ore for $" + entry.Amount );
        if ( CurrentBag( bag ) )
            PlayerExtensions.ChatSuccess( bag.Player, "Sold " + entry.Ore + " silver ore for $" + entry.Amount + "!" );
    }

    protected override void OnDestroy()
    {
        if ( Networking.IsHost && rock.IsValid() ) rock.Destroy();
        if ( Networking.IsHost && buyer.IsValid() ) buyer.Destroy();
        if ( pendingRewards.Count > 0 ) Log.Warning( "[Simple Mining] system stopping with pending sales: " + pendingRewards.Count );
        pendingRewards.Clear();
        bags.Clear();

        base.OnDestroy();
    }
}

