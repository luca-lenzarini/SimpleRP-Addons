using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Sandbox;
using Dxura.RP.Game;

Log.Info( "[Simple Mining] v0.1.4 | CSX loaded" );

public sealed class SimpleMiningOptions
{
    // Enable only for testing if the custom equipment prefab cannot be loaded.
    public bool AllowNativePryBar { get; set; } = false;
    public string JobTag { get; set; } = "Mining";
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

public sealed class SimpleMiningReward
{
    public Player Player;
    public Task<bool> Payment;
}

public sealed class SimpleMiningSystem : BaseSystem
{
    private const string PickaxePrefab = "simple_mining/equipment/w_pickaxe.prefab";
    private const string NativePryBarPrefab = "gameplay/equipment/job/pry_bar/w_pry_bar.prefab";
    private const string RockPrefab = "simple_mining/entities/silver_ore.prefab";
    private const int MaxHealth = 100;
    private const int Damage = 25;
    private const uint Reward = 100;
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

        if ( Networking.IsHost ) Log.Info( "[Simple Mining] v0.1.4 | configured; use /simpleminingrock" );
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

        if ( Networking.IsHost ) PollRewards();
        if ( Networking.IsHost && placed && !rock.IsValid() && Time.Now >= respawnAt )
            SpawnRock();

        // The DXRP chat command is the input transport; no client damage or rewards.
        var local = Player.Local;
        if ( !IsMiner( local ) || !HoldsPickaxe( local ) || Input.MouseCursorVisible || local.IsTyping || !Input.Pressed( "attack1" ) )
            return;

        foreach ( var chat in Scene.GetAllComponents<Dxura.RP.Game.Chat>() )
        {
            if ( !chat.IsValid() ) continue;
            chat.ExecuteCommandHost( "simplemininghit" );
            break;
        }
    }

    public void PlaceRock( Player caller )
    {
        if ( !Networking.IsHost || !caller.IsValid() || caller.IsDead ) return;
        var trace = Scene.Trace.Ray( caller.AimRay, 500f ).IgnoreGameObjectHierarchy( caller.GameObject ).UseHitboxes().Run();
        if ( !trace.Hit || trace.GameObject == rock )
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
        if ( !Networking.IsHost || !IsConfigured || !IsMiner( player ) || !HoldsPickaxe( player ) ||
             !rock.IsValid() || health <= 0 || Time.Now < nextHit || player.InVehicle ) return;

        // Recompute the ray and range on the host. No client-supplied target, position, health or amount.
        var trace = Scene.Trace.Ray( player.AimRay, Range ).IgnoreGameObjectHierarchy( player.GameObject ).UseHitboxes().Run();
        if ( !trace.Hit || trace.GameObject != rock ) return;
        nextHit = Time.Now + HitInterval;
        health = Math.Max( 0, health - Damage );

        if ( health > 0 )
        {
            PlayerExtensions.ChatInfo( player, "Rock: " + health + "/" + MaxHealth + " HP" );
            return;
        }

        // Commit the break before any asynchronous economy call. No repeat payout for the same rock.
        var broken = rock;
        rock = null;
        respawnAt = Time.Now + RespawnSeconds;
        broken.Destroy();
        BeginReward( player );
    }

    private void BeginReward( Player player )
    {
        try
        {
            var payment = player.PayHost( Reward, "Simple Mining", false );
            if ( payment == null )
            {
                Log.Warning( "[Simple Mining] No payment task returned; no retry." );
                return;
            }
            var entry = new SimpleMiningReward();
            entry.Player = player;
            entry.Payment = payment;
            pendingRewards.Add( entry );
        }
        catch ( Exception ex )
        {
            Log.Warning( "[Simple Mining] reward error (not retried): " + ex.Message );
        }
    }

    private void PollRewards()
    {
        // DXRP CSX cannot access Result on the internal AsyncStateMachineBox<T>.
        // Observe completion first, then await the already finished task outside try/catch.
        for ( int i = pendingRewards.Count - 1; i >= 0; i-- )
        {
            var entry = pendingRewards[i];
            if ( !entry.Payment.IsCompleted ) continue;
            pendingRewards.RemoveAt( i );
            if ( entry.Payment.IsCanceled || entry.Payment.IsFaulted )
            {
                Log.Warning( "[Simple Mining] Payment failed; no automatic retry." );
                if ( entry.Player.IsValid() ) PlayerExtensions.ChatWarn( entry.Player, "Mining reward failed. Contact staff." );
                continue;
            }
            _ = FinishReward( entry );
        }
    }

    private async Task FinishReward( SimpleMiningReward entry )
    {
        bool paid = await entry.Payment;
        if ( !paid )
        {
            Log.Warning( "[Simple Mining] PayHost returned false; no automatic retry." );
            if ( entry.Player.IsValid() ) PlayerExtensions.ChatWarn( entry.Player, "Mining reward failed. Contact staff." );
            return;
        }
        Log.Info( "[Simple Mining] paid $" + Reward );
        if ( entry.Player.IsValid() ) PlayerExtensions.ChatSuccess( entry.Player, "Rock broken! +$" + Reward );
    }

    protected override void OnDestroy()
    {
        if ( Networking.IsHost && rock.IsValid() ) rock.Destroy();
        pendingRewards.Clear();

        base.OnDestroy();
    }
}
