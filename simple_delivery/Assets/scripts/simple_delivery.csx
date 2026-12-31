using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Sandbox;
using Sandbox.UI;
using Dxura.RP.Game;
using Dxura.RP.Game.UI;
using Dxura.RP.Shared;

Log.Info( "[Simple Delivery] v1.1.2 | Seletor de rotas e ícone da Backpack." );
TabMenuSectionRegistry.Reload();

public static class SimpleDeliveryText
{
    public static string Get( string key, string fallback )
    {
        var reference = "#simple.delivery." + key;
        var resolved = LabelResolver.ResolveText( reference );
        return string.IsNullOrWhiteSpace( resolved ) || resolved == reference ? fallback : resolved;
    }
}

public sealed class SimpleDeliveryOptions
{
    public int MinimumRouteDistance { get; set; } = 256;
    public int BagCapacity { get; set; } = 5;
    public int Bag1Capacity { get; set; } = 10;
    public int Bag2Capacity { get; set; } = 20;
    public int Bag3Capacity { get; set; } = 30;
    public List<SimpleDeliveryLevel> ProgressionLevels { get; set; } = SimpleDeliveryLevel.Defaults();
}

public sealed class SimpleDeliveryLevel
{
    public int Experience { get; set; }
    public int RewardBonusPercent { get; set; }

    public static List<SimpleDeliveryLevel> Defaults()
    {
        return new List<SimpleDeliveryLevel>
        {
            new SimpleDeliveryLevel { Experience = 0 },
            new SimpleDeliveryLevel { Experience = 100, RewardBonusPercent = 5 },
            new SimpleDeliveryLevel { Experience = 250, RewardBonusPercent = 10 },
            new SimpleDeliveryLevel { Experience = 500, RewardBonusPercent = 15 },
            new SimpleDeliveryLevel { Experience = 900, RewardBonusPercent = 20 }
        };
    }
}

public sealed class SimpleDeliveryProgress
{
    public long Revision { get; set; }
    public int Experience { get; set; }
}

public sealed class SimpleDeliveryPointData
{
    public Guid DepotId { get; set; }
    public string Name { get; set; }
    public Vector3 Position { get; set; }
    public float Yaw { get; set; }
    public bool IsDepot { get; set; }
    public bool IsBuyer { get; set; }
    public List<SimpleDeliveryCargoItem> BuyPrices { get; set; } = new List<SimpleDeliveryCargoItem>();
    public int RewardOverride { get; set; }
    public int RequiredLevel { get; set; } = 1;
    public int ExperienceReward { get; set; } = 10;
    public int Danger { get; set; }
    public bool Disabled { get; set; }
    public int Outfit { get; set; }
    public int Face { get; set; }
    public string AccessMode { get; set; } = "";
    public string AccessId { get; set; } = "";
    public List<SimpleDeliveryCargoItem> Cargo { get; set; } = new List<SimpleDeliveryCargoItem>();
}

public sealed class SimpleDeliveryCargoItem
{
    public string Name { get; set; }
    public int Quantity { get; set; }
}

public sealed class SimpleDeliveryDroppedCargo : Component
{
    [Sync( SyncFlags.FromHost )] public Guid CargoId { get; set; }
    [Sync( SyncFlags.FromHost )] public long RecoveryOwner { get; set; }
    public long OriginalCourier { get; set; }
    public SimpleDeliveryRun RecoverableRun { get; set; }
    public bool WasPocketed { get; set; }
    [Sync( SyncFlags.FromHost )] public string Destination { get; set; }
    [Sync( SyncFlags.FromHost )] public string CargoJson { get; set; }

    public void CloseRecovery()
    {
        RecoveryOwner = 0;
        RecoverableRun = null;
    }
}

public sealed class SimpleDeliveryLayout
{
    public string Map { get; set; }
    public long Revision { get; set; }
    public List<SimpleDeliveryPointData> Points { get; set; } = new List<SimpleDeliveryPointData>();
}

public sealed class SimpleDeliveryPoint
{
    public SimpleDeliveryPointData Data;
    public GameObject Object;
    public Guid ObjectId;
}

public sealed class SimpleDeliveryRun
{
    public Guid DepotId;
    public Player Player;
    public Guid Connection;
    public SimpleDeliveryPoint Destination;
    public List<SimpleDeliveryCargoItem> Cargo;
    public uint Reward;
    public int ExperienceReward;
}

public sealed class SimpleDeliveryActiveRoute
{
    public Guid DestinationId { get; set; }
    public string Name { get; set; }
    public Vector3 Position { get; set; }
    public List<SimpleDeliveryCargoItem> Cargo { get; set; }
    public uint Reward { get; set; }
    public int ExperienceReward { get; set; }
}

public sealed class SimpleDeliveryRouteState
{
    public List<SimpleDeliveryActiveRoute> Routes { get; set; } = new List<SimpleDeliveryActiveRoute>();
    public int UsedSlots { get; set; }
}

public sealed class SimpleDeliveryPayment
{
    public SimpleDeliveryRun Run;
    public Task<bool> Result;
}

public sealed class SimpleDeliverySale
{
    public Player Seller;
    public SimpleDeliveryDroppedCargo Cargo;
    public Guid CargoId;
    public Guid BuyerId;
    public uint Price;
    public float Expires;
    public Task<bool> Result;
}

public sealed class SimpleDeliveryCommand : ICommand
{
    public const string Name = "delivery";
    public string Command => Name;
    public string Help => SimpleDeliveryText.Get( "help.delivery", "Use o ponto que está à sua frente. /delivery cargo | /delivery status | /delivery cancel [destino]" );
    public bool IsUsableWhileDead => false;
    public float? CooldownOverride => 0.35f;

    public bool ExecuteHost( Player caller, string[] args, string raw )
    {
        var system = SimpleDeliverySystem.FindForCommand( caller );
        if ( system != null ) system.HandleDelivery( caller, args );
        return true;
    }
}

public sealed class SimpleDeliveryAdminCommand : ICommand
{
    public static string GetUsage() => SimpleDeliveryText.Get( "help.admin", "/deliverypoint <depot|destination|destination-at|link|list|reward|remove|remove-depot|buyer|remove-buyer>" );
    public string Command => "deliverypoint";
    public string Help => GetUsage();
    public string[] RequiredPermissionIds => new string[] { SimpleDeliverySystem.ManagePermission };
    public bool IsUsableWhileDead => false;

    public bool ExecuteHost( Player caller, string[] args, string raw )
    {
        var system = SimpleDeliverySystem.FindForCommand( caller );
        if ( system != null ) system.HandleAdmin( caller, args );
        return true;
    }
}

public sealed class SimpleDeliveryEditCommand : ICommand
{
    public const string Name = "deliveryedit";
    public string Command => Name;
    public string Help => SimpleDeliveryText.Get( "help.editor", "Edite pontos próximos pelo painel de entregas [R]." );
    public string[] RequiredPermissionIds => new string[] { SimpleDeliverySystem.ManagePermission };
    public bool IsUsableWhileDead => false;

    public bool ExecuteHost( Player caller, string[] args, string raw )
    {
        var system = SimpleDeliverySystem.FindForCommand( caller );
        if ( system != null ) system.EditFromPanel( caller, args );
        return true;
    }
}

public sealed class SimpleDeliverySystem : BaseSystem, IGameEvents
{
    public const string ManagePermission = "simple-delivery.manage";
    private const string PointTag = "simpledelivery_point";
    private const string DroppedCargoTag = "simpledelivery_dropped";
    private const string CrateModel = "models/citizen_props/crate01.vmdl";
    private const string FallbackModel = "models/dev/box.vmdl";
    private const string RecipientModel = "models/citizen/citizen.vmdl";
    private const string CargoBagPrefab = "simple_delivery/equipment/w_delivery_bag.prefab";
    private const int HudVersion = 2;
    private readonly Guid[] backpackOfferIds = new Guid[]
    {
        new Guid( "7a633fe6-5390-4763-b138-af39c57f3f0d" ),
        new Guid( "38503610-d641-4341-9f61-97ca86af28c9" ),
        new Guid( "a5232922-8e45-4166-ad7e-38e73d8b94c0" )
    };
    private const float UseRange = 115f;
    private const int MaxPoints = 41;
    public const int DefaultReward = 150;
    private const int MaxReward = 100000;
    public const int MaxLevels = 25;
    public const int MaxRouteExperience = 10000;
    private const int MaxExperience = 1000000000;
    private const int ListPageSize = 8;
    private const int MaxCargoTypes = 8;
    private const int MaxCargoQuantity = 99;

    [Sync( SyncFlags.FromHost )] public NetDictionary<long, string> ActiveRoutes { get; set; } = new NetDictionary<long, string>();
    [Sync( SyncFlags.FromHost )] public NetDictionary<long, string> RoutePickerRequests { get; set; } = new NetDictionary<long, string>();
    [Sync( SyncFlags.FromHost )] public NetDictionary<Guid, string> DepotSettings { get; set; } = new NetDictionary<Guid, string>();
    [Sync( SyncFlags.FromHost )] public NetDictionary<Guid, string> PointSettings { get; set; } = new NetDictionary<Guid, string>();
    [Sync( SyncFlags.FromHost )] public int MinimumDistance { get; set; } = 256;
    [Sync( SyncFlags.FromHost )] public int BagCapacity { get; set; } = 5;
    [Sync( SyncFlags.FromHost )] public int Bag1Capacity { get; set; } = 10;
    [Sync( SyncFlags.FromHost )] public int Bag2Capacity { get; set; } = 20;
    [Sync( SyncFlags.FromHost )] public int Bag3Capacity { get; set; } = 30;
    [Sync( SyncFlags.FromHost )] public string ProgressionSettings { get; set; } = "";
    [Sync( SyncFlags.FromHost )] public NetDictionary<long, int> PlayerExperience { get; set; } = new NetDictionary<long, int>();
    [Sync( SyncFlags.FromHost )] public NetDictionary<long, int> BagTiers { get; set; } = new NetDictionary<long, int>();

    private readonly List<SimpleDeliveryPoint> points = new List<SimpleDeliveryPoint>();
    private readonly Dictionary<long, List<SimpleDeliveryRun>> runs = new Dictionary<long, List<SimpleDeliveryRun>>();
    private readonly Dictionary<Guid, SimpleDeliveryDroppedCargo> issuedCargo = new Dictionary<Guid, SimpleDeliveryDroppedCargo>();
    private readonly Dictionary<long, SimpleDeliverySale> sales = new Dictionary<long, SimpleDeliverySale>();
    private readonly Dictionary<long, SimpleDeliverySale> offers = new Dictionary<long, SimpleDeliverySale>();
    private readonly List<Guid> expiredCargo = new List<Guid>();
    private readonly Dictionary<long, SimpleDeliveryProgress> progress = new Dictionary<long, SimpleDeliveryProgress>();
    private readonly HashSet<long> dirtyProgress = new HashSet<long>();
    private readonly List<long> savedProgress = new List<long>();
    private List<SimpleDeliveryLevel> levels = SimpleDeliveryLevel.Defaults();
    private string lastProgressionSettings = "";
    private readonly Dictionary<long, SimpleDeliveryPayment> payments = new Dictionary<long, SimpleDeliveryPayment>();
    private readonly List<long> finished = new List<long>();
    private string lastRouteSnapshot = "";
    private SimpleDeliveryRouteState routeState = new SimpleDeliveryRouteState();
    private SimpleDeliveryOptions options = new SimpleDeliveryOptions();
    private string map = "";
    private long revision;
    private bool ready;
    private float nextMapCheck;
    private float nextProgressSave;
    private float nextDepotRead;
    private readonly List<SimpleDeliveryPointData> visibleDepots = new List<SimpleDeliveryPointData>();
    private GameObject hud;
    private int builtHudVersion;

    private static void PreventBackpackDrop( Player player )
    {
        // DXRP can overwrite the prefab flag when granting equipment. Its manual and death drops use the live flag.
        foreach ( var equipment in player.Equipment )
        {
            if ( equipment != null && equipment.IsValid() && equipment.CanDrop &&
                equipment.Owner == player && IsCargoBagResource( equipment.Resource ) )
                equipment.CanDrop = false;
        }
    }

    public bool HasCargoBag( Player player )
    {
        if ( !IsActivePlayer( player ) ) return false;
        foreach ( var equipment in player.Equipment )
            if ( equipment != null && equipment.IsValid() && equipment.Owner == player && IsCargoBagResource( equipment.Resource ) ) return true;
        return false;
    }

    public bool HasCargoBagEquipped( Player player )
    {
        if ( !IsConfigured || !IsCourier( player ) || player.InVehicle ) return false;
        var equipment = player.CurrentEquipment;
        if ( equipment == null || !equipment.IsValid() || !equipment.IsDeployed ||
            equipment.Owner != player || equipment.Resource == null ) return false;
        return IsCargoBagResource( equipment.Resource );
    }

    public static bool IsCargoBagResource( GameModeEquipmentDto resource )
    {
        if ( resource == null ) return false;
        var prefab = GameModeEquipmentDtoExtensions.PrefabPath( resource );
        if ( string.IsNullOrWhiteSpace( prefab ) ) return false;
        prefab = prefab.Replace( '\\', '/' );
        return string.Equals( prefab, CargoBagPrefab, StringComparison.OrdinalIgnoreCase ) ||
            prefab.EndsWith( "/" + CargoBagPrefab, StringComparison.OrdinalIgnoreCase );
    }

    public static bool ValidLevels( List<SimpleDeliveryLevel> table )
    {
        if ( table == null || table.Count < 1 || table.Count > MaxLevels || table[0] == null || table[0].Experience != 0 ) return false;
        var previous = -1;
        foreach ( var entry in table )
        {
            if ( entry == null || entry.Experience <= previous || entry.Experience > MaxExperience ||
                entry.RewardBonusPercent < 0 || entry.RewardBonusPercent > 1000 ) return false;
            previous = entry.Experience;
        }
        return true;
    }

    private List<SimpleDeliveryLevel> ReadLevels()
    {
        if ( ProgressionSettings != lastProgressionSettings && !string.IsNullOrEmpty( ProgressionSettings ) )
        {
            lastProgressionSettings = ProgressionSettings;
            levels = Json.Deserialize<List<SimpleDeliveryLevel>>( ProgressionSettings );
        }
        return levels;
    }

    public static int LevelFor( List<SimpleDeliveryLevel> table, int experience )
    {
        var level = 1;
        while ( level < table.Count && experience >= table[level].Experience ) level++;
        return level;
    }

    public int ProgressionLevelCount() { return ReadLevels().Count; }

    public int ExperienceFor( long id )
    {
        return PlayerExperience.TryGetValue( id, out var experience ) ? experience : 0;
    }

    public static string LevelRequirement( int level )
    {
        return string.Format( SimpleDeliveryText.Get( "progress.required", "Requer nível {0}" ), level );
    }

    public string ProgressionFieldsError()
    {
        return string.Format( SimpleDeliveryText.Get( "progress.invalid-fields", "Informe um nível de 1 a {0} e XP de 0 a {1}." ), ProgressionLevelCount(), MaxRouteExperience );
    }

    public bool MeetsRequiredLevel( SimpleDeliveryPointData route, int experience )
    {
        return LevelFor( ReadLevels(), experience ) >= route.RequiredLevel;
    }

    public string FormatProgress( int experience )
    {
        var table = ReadLevels();
        var level = LevelFor( table, experience );
        if ( level == table.Count )
            return string.Format( SimpleDeliveryText.Get( "progress.at-max", "Nível {0} · {1} XP · Nível máximo" ), level, experience );
        return string.Format( SimpleDeliveryText.Get( "progress.current", "Nível {0} · {1}/{2} XP" ), level, experience, table[level].Experience );
    }

    public static uint ApplyRewardBonus( uint baseReward, int percent )
    {
        return (uint)((long)baseReward * (100 + percent) / 100);
    }

    public uint RewardWithLevel( SimpleDeliveryPointData route, int experience )
    {
        var table = ReadLevels();
        return ApplyRewardBonus( RewardFor( route ), table[LevelFor( table, experience ) - 1].RewardBonusPercent );
    }

    private static string ProgressPath( long id, long revision )
    {
        return "simple_delivery_progress_" + id + "_" + (revision % 2) + ".json";
    }

    private static SimpleDeliveryProgress ReadProgressSlot( string path )
    {
        try
        {
            var record = Json.Deserialize<SimpleDeliveryProgress>( FileSystem.Data.ReadAllText( path ) );
            if ( record != null && record.Revision > 0 && record.Revision < long.MaxValue && record.Experience >= 0 && record.Experience <= MaxExperience ) return record;
        }
        catch ( Exception ex )
        {
            Log.Warning( "[Simple Delivery] Falha ao ler progresso em " + path + ": " + ex.Message );
        }
        return null;
    }

    private SimpleDeliveryProgress GetHostProgress( long id )
    {
        if ( progress.TryGetValue( id, out var cached ) ) return cached;
        var zero = ProgressPath( id, 0 );
        var one = ProgressPath( id, 1 );
        var hasZero = FileSystem.Data.FileExists( zero );
        var hasOne = FileSystem.Data.FileExists( one );
        var first = hasZero ? ReadProgressSlot( zero ) : null;
        var second = hasOne ? ReadProgressSlot( one ) : null;
        if ( first != null && (second == null || first.Revision >= second.Revision) ) cached = first;
        else if ( second != null ) cached = second;
        else
        {
            cached = new SimpleDeliveryProgress();
            if ( hasZero || hasOne )
            {
                cached.Revision = -1;
                Log.Warning( "[Simple Delivery] Progresso ilegível. Arquivos preservados para " + id );
            }
        }
        progress[id] = cached;
        return cached;
    }

    private int LoadPlayerExperience( long id )
    {
        var record = GetHostProgress( id );
        PlayerExperience[id] = record.Experience;
        return record.Experience;
    }

    private void AwardExperience( long id, SimpleDeliveryRun run )
    {
        var gained = run.ExperienceReward;
        if ( gained <= 0 ) return;
        var record = GetHostProgress( id );
        if ( record.Revision < 0 || record.Experience == MaxExperience ) return;
        var before = record.Experience;
        record.Experience = Math.Min( MaxExperience, record.Experience + gained );
        dirtyProgress.Add( id );
        if ( TrySaveProgress( id, record ) ) dirtyProgress.Remove( id );

        if ( !PlayerExperience.ContainsKey( id ) )
        {
            if ( !dirtyProgress.Contains( id ) ) progress.Remove( id );
            return;
        }
        PlayerExperience[id] = record.Experience;
        var player = run.Player;
        if ( !IsActivePlayer( player ) || player.ConnectionId != run.Connection ) return;
        var table = ReadLevels();
        var level = LevelFor( table, record.Experience );
        if ( level > LevelFor( table, before ) )
            PlayerExtensions.ChatSuccess( player, string.Format( SimpleDeliveryText.Get( "progress.level-up", "Você chegou ao nível {0} de entregador!" ), level ) );
        PlayerExtensions.ChatInfo( player, string.Format( SimpleDeliveryText.Get( "progress.gained", "+{0} XP · {1}" ), record.Experience - before, FormatProgress( record.Experience ) ) );
    }

    private static bool TrySaveProgress( long id, SimpleDeliveryProgress record )
    {
        try
        {
            var next = new SimpleDeliveryProgress { Revision = record.Revision + 1, Experience = record.Experience };
            var path = ProgressPath( id, next.Revision );
            var contents = Json.Serialize( next );
            FileSystem.Data.WriteAllText( path, contents );
            if ( FileSystem.Data.ReadAllText( path ) != contents ) throw new Exception( "Falha ao verificar o progresso salvo." );
            record.Revision = next.Revision;
            return true;
        }
        catch ( Exception ex )
        {
            Log.Warning( "[Simple Delivery] Falha ao salvar progresso de " + id + ": " + ex.Message );
            return false;
        }
    }

    private void FlushProgress()
    {
        if ( dirtyProgress == null || savedProgress == null || progress == null ) return;
        savedProgress.Clear();
        foreach ( var id in dirtyProgress )
            if ( TrySaveProgress( id, progress[id] ) ) savedProgress.Add( id );
        foreach ( var id in savedProgress )
        {
            dirtyProgress.Remove( id );
            if ( PlayerExperience == null || !PlayerExperience.ContainsKey( id ) ) progress.Remove( id );
        }
    }

    public int GetBagTier( long steamId )
    {
        return BagTiers.TryGetValue( steamId, out var tier ) ? tier : 0;
    }

    public int CapacityForTier( int tier )
    {
        if ( tier == 3 ) return Bag3Capacity;
        if ( tier == 2 ) return Bag2Capacity;
        if ( tier == 1 ) return Bag1Capacity;
        return BagCapacity;
    }

    public string BagRequirement( List<SimpleDeliveryCargoItem> cargo )
    {
        var units = CargoUnits( cargo );
        if ( units <= BagCapacity ) return "";
        if ( units > Bag3Capacity ) return SimpleDeliveryText.Get( "cargo.over-max-capacity", "Carga acima da capacidade da maior mochila" );
        var tier = units <= Bag1Capacity ? 1 : units <= Bag2Capacity ? 2 : 3;
        return string.Format( SimpleDeliveryText.Get( "cargo.requires-bag", "Requer Backpack {0}" ), tier );
    }

    private int BackpackOfferTier( GameModeAddonContentDto content )
    {
        if ( content == null ) return 0;
        for ( var i = 0; i < backpackOfferIds.Length; i++ )
            if ( content.AddonContentId == backpackOfferIds[i] ) return i + 1;
        return 0;
    }

    private void UpdateBackpackMarket()
    {
        // DXRP counts these owned entities against the Market item's limit of one.
        var receipts = new Dictionary<long, int>();
        var alive = new Dictionary<long, Player>();
        foreach ( var player in Scene.GetAllComponents<Player>() )
            if ( IsActivePlayer( player ) ) alive[player.SteamId] = player;
        var expired = new List<BaseEntity>();
        foreach ( var entity in Scene.GetAllComponents<BaseEntity>() )
        {
            if ( !entity.IsValid() || entity.Owner <= 0 || entity.EntityId == Guid.Empty ) continue;
            var tier = BackpackOfferTier( entity.Content );
            if ( tier == 0 ) continue;
            var owner = entity.Owner;
            if ( !entity.GameObject.Tags.Has( "fixture" ) || !alive.TryGetValue( owner, out var player ) )
            {
                expired.Add( entity );
                continue;
            }
            receipts.TryGetValue( owner, out var mask );
            receipts[owner] = mask | (1 << tier);
            if ( GetBagTier( owner ) < tier )
            {
                BagTiers[owner] = tier;
                NotifyBackpackPurchase( player, tier );
            }
        }
        foreach ( var receipt in expired )
        {
            if ( !alive.ContainsKey( receipt.Owner ) ) BagTiers.Remove( receipt.Owner );
            receipt.GameObject.Destroy();
        }

        foreach ( var owner in alive.Keys )
        {
            receipts.TryGetValue( owner, out var mask );
            var purchased = GetBagTier( owner );
            for ( var tier = 1; tier <= purchased; tier++ )
                if ( (mask & (1 << tier)) == 0 ) RestoreBackpackReceipt( owner, tier );
        }
    }

    private void NotifyBackpackPurchase( Player player, int tier )
    {
        var bag = GameModeEquipments.FindByPrefabPath( CargoBagPrefab );
        if ( bag != null && !player.HasEquipment( bag ) && !player.HasInSlot( EquipmentSlot.Utility ) )
            player.GiveHost( bag, false, false );
        PlayerExtensions.ChatSuccess( player, string.Format( SimpleDeliveryText.Get( "market.upgraded", "Backpack {0} adquirida. Capacidade: {1} espaços." ), tier, CapacityForTier( tier ) ) );
    }

    private void RestoreBackpackReceipt( long owner, int tier )
    {
        foreach ( var offer in GameModeEntities.All )
        {
            if ( BackpackOfferTier( GameModeEntityDtoExtensions.Content( offer ) ) != tier ) continue;
            var marker = Scene.CreateObject( false );
            try
            {
                marker.Name = "Simple Delivery | Backpack " + tier;
                marker.Tags.Add( "fixture" );
                var entity = marker.Components.Create<BaseEntity>();
                entity.ConfigureGameModeEntityHost( offer );
                entity.Owner = owner;
                SpawnOnNetwork( marker );
            }
            catch ( Exception ex )
            {
                if ( marker.IsValid() ) marker.Destroy();
                Log.Warning( "[Simple Delivery] Falha ao restaurar compra da Backpack de " + owner + ": " + ex.Message );
            }
            return;
        }
    }

    private void ResetBackpackUpgrade( long steamId )
    {
        if ( BagTiers != null ) BagTiers.Remove( steamId );
        if ( Scene == null || !Scene.IsValid() ) return;
        var receipts = new List<BaseEntity>();
        foreach ( var entity in Scene.GetAllComponents<BaseEntity>() )
            if ( entity.IsValid() && entity.Owner == steamId && entity.EntityId != Guid.Empty && BackpackOfferTier( entity.Content ) > 0 ) receipts.Add( entity );
        foreach ( var receipt in receipts )
            if ( receipt.IsValid() ) receipt.GameObject.Destroy();
    }

    public static SimpleDeliverySystem FindForCommand( Player caller )
    {
        if ( !Networking.IsHost || caller == null || !caller.IsValid() ) return null;
        var system = FindConfiguredSystem( caller.Scene );
        if ( system != null ) return system;
        PlayerExtensions.ChatWarn( caller, SimpleDeliveryText.Get( "system.unavailable", "Simple Delivery System indisponível neste modo. Confira se o sistema está habilitado em Content no portal do DXRP." ) );
        return null;
    }

    public static SimpleDeliverySystem FindConfiguredSystem( Scene scene )
    {
        if ( scene != null )
        {
            foreach ( var system in scene.GetAllComponents<SimpleDeliverySystem>() )
            {
                if ( system.IsValid() && system.IsConfigured ) return system;
            }
        }
        return null;
    }

    protected override void OnSystemConfigured()
    {
        options = Context.GetConfig<SimpleDeliveryOptions>() ?? new SimpleDeliveryOptions();
        options.MinimumRouteDistance = Math.Clamp( options.MinimumRouteDistance, 128, 100000 );
        options.BagCapacity = Math.Clamp( options.BagCapacity, 1, MaxCargoTypes * MaxCargoQuantity );
        if ( Networking.IsHost )
        {
            if ( !ValidLevels( options.ProgressionLevels ) )
            {
                Log.Warning( "[Simple Delivery] ProgressionLevels inválido. Usando os níveis padrão." );
                options.ProgressionLevels = SimpleDeliveryLevel.Defaults();
            }
            ProgressionSettings = Json.Serialize( options.ProgressionLevels );
            MinimumDistance = options.MinimumRouteDistance;
            BagCapacity = options.BagCapacity;
            Bag1Capacity = Math.Clamp( options.Bag1Capacity, BagCapacity, MaxCargoTypes * MaxCargoQuantity );
            Bag2Capacity = Math.Clamp( options.Bag2Capacity, Bag1Capacity, MaxCargoTypes * MaxCargoQuantity );
            Bag3Capacity = Math.Clamp( options.Bag3Capacity, Bag2Capacity, MaxCargoTypes * MaxCargoQuantity );
        }
    }

    protected override void OnUpdate()
    {
        if ( !IsConfigured ) return;
        if ( Networking.IsHost )
        {
            foreach ( var connected in Scene.GetAllComponents<Player>() )
            {
                if ( !IsActivePlayer( connected ) ) continue;
                PreventBackpackDrop( connected );
                if ( !PlayerExperience.ContainsKey( connected.SteamId ) ) LoadPlayerExperience( connected.SteamId );
            }
            if ( Time.Now >= nextMapCheck )
            {
                nextMapCheck = Time.Now + 1f;
                RefreshMap();
                UpdateBackpackMarket();
                if ( Time.Now >= nextProgressSave )
                {
                    nextProgressSave = Time.Now + 15f;
                    FlushProgress();
                }
                foreach ( var point in points )
                {
                    if ( point.Object.IsValid() ) continue;
                    PointSettings.Remove( point.ObjectId );
                    if ( point.Data.IsDepot ) DepotSettings.Remove( point.Data.DepotId );
                }
            }
            UpdateRuns();
            CheckPayments();
            CheckSales();
        }

        var player = Player.Local;
        if ( player == null || !player.IsValid() ) return;
        if ( !Networking.IsHost ) PreventBackpackDrop( player );
        if ( builtHudVersion != HudVersion && hud != null && hud.IsValid() ) hud.Destroy();
        if ( builtHudVersion != HudVersion || hud == null || !hud.IsValid() )
        {
            builtHudVersion = HudVersion;
            hud = Scene.CreateObject( true );
            hud.Name = "Simple Delivery | Rota";
            hud.NetworkMode = NetworkMode.Never;
            hud.AddComponent<ScreenPanel>().ZIndex = 70;
            hud.AddComponent<SimpleDeliveryHud>().Source = this;
            var editor = Scene.CreateObject( false );
            editor.Name = "Simple Delivery | Editor de pontos";
            editor.NetworkMode = NetworkMode.Never;
            editor.Parent = hud;
            editor.AddComponent<ScreenPanel>().ZIndex = 80;
            editor.AddComponent<SimpleDeliveryEditor>().Source = this;
            editor.Enabled = true;
        }
        if ( player.InVehicle || player.IsTyping ) return;
        var cursorVisible = Input.MouseCursorVisible;
        var controlsHeld = Input.Down( "Mouse", true );
        if ( !cursorVisible && !controlsHeld && Input.Pressed( "attack1" ) && HasCargoBagEquipped( player ) )
        {
            var screen = hud.Components.Get<SimpleDeliveryHud>();
            if ( screen != null && screen.IsValid() ) screen.ToggleCargoInventory();
        }
        if ( cursorVisible ) return;
        if ( !Input.Pressed( "use" ) ) return;

        var aimed = LookAtDeliveryObject( player );
        if ( aimed == null ) return;
        var crate = aimed.Components.Get<SimpleDeliveryDroppedCargo>();
        if ( crate != null && crate.IsValid() )
        {
            if ( crate.RecoveryOwner != player.SteamId ) return;
        }
        else if ( !aimed.Tags.Has( "simpledelivery_buyer" ) && !IsCourier( player ) ) return;
        foreach ( var chat in Scene.GetAllComponents<Dxura.RP.Game.Chat>() )
        {
            if ( !chat.IsValid() ) continue;
            chat.ExecuteCommandHost( SimpleDeliveryCommand.Name );
            break;
        }
    }

    public void OnMapFitted()
    {
        if ( Networking.IsHost && IsConfigured ) RefreshMap();
    }

    public void OnPlayerKillHost( Player player )
    {
        if ( !Networking.IsHost || player == null || !player.IsValid() ) return;
        ResetDelivery( player.SteamId );
        InvalidateRecovery( player.SteamId );
        ResetBackpackUpgrade( player.SteamId );
    }

    public void OnPlayerSpawnedHost( Player player )
    {
        if ( !Networking.IsHost || !IsConfigured || !IsActivePlayer( player ) ) return;
        PreventBackpackDrop( player );
        ResetBackpackUpgrade( player.SteamId );
    }

    public void OnPlayerJobChangedHost( Player player, GameModeJobDto previous, GameModeJobDto current )
    {
        if ( !Networking.IsHost || player == null || !player.IsValid() ) return;
        PreventBackpackDrop( player );
        ResetDelivery( player.SteamId );
        InvalidateRecovery( player.SteamId );
        if ( previous == null || current == null || previous.Id != current.Id ) ResetBackpackUpgrade( player.SteamId );
    }

    public void OnPlayerDisconnectHost( long steamId )
    {
        if ( !Networking.IsHost ) return;
        ResetDelivery( steamId );
        InvalidateRecovery( steamId );
        if ( PlayerExperience != null ) PlayerExperience.Remove( steamId );
        if ( progress != null && dirtyProgress != null && !dirtyProgress.Contains( steamId ) ) progress.Remove( steamId );
        ResetBackpackUpgrade( steamId );
    }

    private void ResetDelivery( long steamId )
    {
        if ( RoutePickerRequests != null ) RoutePickerRequests.Remove( steamId );
        if ( runs != null ) runs.Remove( steamId );
        if ( ActiveRoutes != null ) ActiveRoutes.Remove( steamId );
    }

    private static bool IsActivePlayer( Player player )
    {
        return player != null && player.IsValid() && player.IsConnected && !player.IsDead && player.SteamId > 0;
    }

    public bool IsCourier( Player player )
    {
        foreach ( var depot in GetDepots() )
            if ( CanUseDepot( player, depot ) ) return true;
        return false;
    }

    public List<SimpleDeliveryPointData> GetDepots()
    {
        if ( !Networking.IsHost && Time.Now < nextDepotRead ) return visibleDepots;
        nextDepotRead = Time.Now + 0.2f;
        visibleDepots.Clear();
        if ( Networking.IsHost )
        {
            foreach ( var point in points )
                if ( point.Data.IsDepot && point.Object.IsValid() ) visibleDepots.Add( point.Data );
        }
        else
        {
            foreach ( var pair in DepotSettings )
            {
                var depot = Json.Deserialize<SimpleDeliveryPointData>( pair.Value );
                if ( depot != null ) visibleDepots.Add( depot );
            }
        }
        return visibleDepots;
    }

    public bool CanUseDepot( Player player, SimpleDeliveryPointData depot )
    {
        if ( !IsActivePlayer( player ) || player.Job == null ) return false;
        if ( depot == null ) return false;
        if ( depot.AccessMode == "emprego" )
        {
            var job = GameModeJobs.FindByReference( depot.AccessId );
            return job != null && player.Job.Id == job.Id;
        }
        if ( depot.AccessMode == "grupo" )
        {
            var group = GameModeJobs.FindGroupByReference( depot.AccessId );
            return group != null && player.Job.GameModeJobGroupId == group.Id;
        }
        return false;
    }

    public bool CanManage( Player player )
    {
        if ( !IsConfigured || !IsActivePlayer( player ) || player.InVehicle ) return false;
        if ( Networking.IsHost ) return RankSystem.HasPermission( player.SteamId, ManagePermission );
        return player == Player.Local && RankSystem.HasLocalPermission( ManagePermission );
    }

    public GameObject LookAtPoint( Player player )
    {
        var obj = LookAtDeliveryObject( player );
        return obj != null && obj.Tags.Has( PointTag ) ? obj : null;
    }

    public GameObject LookAtDeliveryObject( Player player )
    {
        var hit = Scene.Trace.Ray( player.AimRay, UseRange ).IgnoreGameObjectHierarchy( player.GameObject ).UseHitboxes().Run();
        if ( !hit.Hit || hit.GameObject == null || !hit.GameObject.IsValid() ) return null;
        var obj = hit.GameObject;
        if ( obj.Tags.Has( PointTag ) || obj.Tags.Has( DroppedCargoTag ) ) return obj;
        var root = obj.Root;
        return root != null && root.IsValid() && root.Tags.Has( DroppedCargoTag ) ? root : null;
    }

    public void HandleDelivery( Player player, string[] args )
    {
        if ( !Networking.IsHost || !IsActivePlayer( player ) ) return;
        RefreshMap();
        if ( ready && !player.InVehicle && (args == null || args.Length == 0) )
        {
            var aimed = LookAtDeliveryObject( player );
            if ( aimed != null )
            {
                var crate = aimed.Components.Get<SimpleDeliveryDroppedCargo>();
                if ( crate != null && crate.IsValid() )
                {
                    RecoverCargo( player, crate );
                    return;
                }
                var buyer = FindPointById( aimed.Id );
                if ( buyer != null && buyer.Data.IsBuyer )
                {
                    OfferCargoSale( player, buyer );
                    return;
                }
            }
        }
        if ( !IsCourier( player ) )
        {
            PlayerExtensions.ChatWarn( player, SimpleDeliveryText.Get( "delivery.access-denied", "Seu emprego não está autorizado a fazer entregas neste depósito." ) );
            return;
        }

        var id = player.SteamId;
        runs.TryGetValue( id, out var active );
        if ( active != null && (active[0].Player != player || active[0].Connection != player.ConnectionId) )
        {
            ResetDelivery( id );
            active = null;
        }

        var selectingRoute = args != null && args.Length == 4 && args[0] == "take";
        if ( !selectingRoute && args != null && args.Length > 0 )
        {
            if ( args.Length <= 2 && args[0] == "dropcargo" )
            {
                if ( args.Length == 1 ) DropCargo( player, active );
                else if ( Guid.TryParse( args[1], out var destinationId ) && active != null )
                {
                    SimpleDeliveryRun selected = null;
                    foreach ( var run in active )
                        if ( run.Destination.ObjectId == destinationId ) selected = run;
                    if ( selected != null ) DropCargo( player, active, selected );
                }
                return;
            }
            if ( args.Length == 1 && (args[0] == "status" || args[0] == "cargo") )
            {
                if ( payments.ContainsKey( id ) ) PlayerExtensions.ChatInfo( player, SimpleDeliveryText.Get( "delivery.payment-pending", "Pagamento em processamento." ) );
                PlayerExtensions.ChatInfo( player, FormatProgress( LoadPlayerExperience( id ) ) );
                if ( active == null && !payments.ContainsKey( id ) )
                    PlayerExtensions.ChatInfo( player, SimpleDeliveryText.Get( "delivery.pickup", "Retire uma caixa no depósito de entregas." ) );
                if ( active != null )
                    foreach ( var run in active )
                        PlayerExtensions.ChatInfo( player, SimpleDeliveryText.Get( "delivery.destination", "Destino: " ) + run.Destination.Data.Name + " | $" + run.Reward + " | " + CargoSummary( run.Cargo ) );
                return;
            }
            if ( args[0] == "cancel" )
            {
                CancelDelivery( player, active, args );
                return;
            }
            PlayerExtensions.ChatInfo( player, SimpleDeliveryText.Get( "delivery.usage", "Aproxime-se do ponto e use [E]. /delivery cargo | /delivery status | /delivery cancel [destino]" ) );
            return;
        }

        if ( !ready || player.InVehicle )
        {
            PlayerExtensions.ChatWarn( player, SimpleDeliveryText.Get( "delivery.outside-vehicle", "Use um ponto de entrega configurado, fora do veículo." ) );
            return;
        }
        var target = LookAtPoint( player );
        if ( target != null )
        {
            foreach ( var point in points )
            {
                if ( point.Object != target || point.Data.IsBuyer ) continue;
                if ( !HasCargoBagEquipped( player ) )
                {
                    PlayerExtensions.ChatWarn( player, SimpleDeliveryText.Get( "cargo.bag-required", "Equipe a Backpack para coletar ou entregar a carga." ) );
                    return;
                }
                if ( point.Data.IsDepot ) Collect( player, active, point, selectingRoute ? args : null );
                else if ( !selectingRoute ) Deliver( player, active, point );
                else PlayerExtensions.ChatWarn( player, SimpleDeliveryText.Get( "delivery.aim", "Aproxime-se e olhe diretamente para o ponto." ) );
                return;
            }
        }
        PlayerExtensions.ChatWarn( player, SimpleDeliveryText.Get( "delivery.aim", "Aproxime-se e olhe diretamente para o ponto." ) );
    }

    private void CancelDelivery( Player player, List<SimpleDeliveryRun> active, string[] args )
    {
        if ( active == null )
        {
            PlayerExtensions.ChatInfo( player, SimpleDeliveryText.Get( "delivery.no-active-route", "Você não tem rotas ativas." ) );
            return;
        }
        if ( args.Length == 1 && active.Count > 1 )
        {
            PlayerExtensions.ChatInfo( player, SimpleDeliveryText.Get( "delivery.cancel-which", "Use /delivery cancel <destino> para escolher uma rota. Consulte /delivery status." ) );
            return;
        }
        var name = args.Length == 1 ? active[0].Destination.Data.Name : string.Join( " ", args, 1, args.Length - 1 ).Trim();
        foreach ( var run in active )
        {
            if ( !string.Equals( run.Destination.Data.Name, name, StringComparison.OrdinalIgnoreCase ) ) continue;
            RemoveRun( player.SteamId, active, run );
            PlayerExtensions.ChatInfo( player, string.Format( SimpleDeliveryText.Get( "delivery.cancelled", "Entrega para {0} cancelada." ), name ) );
            return;
        }
        PlayerExtensions.ChatWarn( player, SimpleDeliveryText.Get( "delivery.route-not-active", "Nenhuma rota ativa para esse destino." ) );
    }

    private void Collect( Player player, List<SimpleDeliveryRun> active, SimpleDeliveryPoint depot, string[] selection )
    {
        if ( !CanUseDepot( player, depot.Data ) )
        {
            PlayerExtensions.ChatWarn( player, SimpleDeliveryText.Get( "delivery.access-denied", "Seu emprego não está autorizado a fazer entregas neste depósito." ) );
            return;
        }
        var steamId = player.SteamId;
        var depotPrefix = depot.ObjectId.ToString() + "/";
        if ( selection == null )
        {
            RoutePickerRequests[steamId] = depotPrefix + Guid.NewGuid().ToString();
            return;
        }
        if ( !RoutePickerRequests.TryGetValue( steamId, out var request ) || request != selection[1] ||
            !request.StartsWith( depotPrefix, StringComparison.Ordinal ) || !Guid.TryParse( selection[2], out var routeId ) )
        {
            PlayerExtensions.ChatWarn( player, SimpleDeliveryText.Get( "picker.route-changed", "A rota mudou ou ficou indisponível. Abra o seletor novamente." ) );
            return;
        }
        var destination = FindPointById( routeId );
        var capacity = CapacityForTier( GetBagTier( steamId ) );
        if ( destination == null || !MatchesPoint( routeId, selection[3] ) ||
            !CanSelectRoute( destination.Data, depot.Data, MinimumDistance, capacity ) )
        {
            PlayerExtensions.ChatWarn( player, SimpleDeliveryText.Get( "picker.route-changed", "A rota mudou ou ficou indisponível. Abra o seletor novamente." ) );
            return;
        }
        var experience = LoadPlayerExperience( steamId );
        if ( !MeetsRequiredLevel( destination.Data, experience ) )
        {
            PlayerExtensions.ChatWarn( player, LevelRequirement( destination.Data.RequiredLevel ) );
            return;
        }
        if ( IsRouteActive( active, routeId ) )
        {
            PlayerExtensions.ChatWarn( player, SimpleDeliveryText.Get( "delivery.already-active", "Esta rota já está em andamento." ) );
            return;
        }
        if ( CargoUnits( destination.Data.Cargo ) > capacity - CountUsedSlots( active ) )
        {
            PlayerExtensions.ChatWarn( player, SimpleDeliveryText.Get( "cargo.not-enough-slots", "Não há espaço suficiente na bolsa para essa carga." ) );
            return;
        }

        var cargo = BuildRouteCargo( destination.Data );

        var run = new SimpleDeliveryRun
        {
            DepotId = depot.Data.DepotId,
            Player = player,
            Connection = player.ConnectionId,
            Destination = destination,
            Cargo = cargo,
            Reward = RewardWithLevel( destination.Data, experience ),
            ExperienceReward = destination.Data.ExperienceReward
        };
        RoutePickerRequests.Remove( steamId );
        InvalidateRecovery( steamId, destination );
        AddRun( steamId, active, run );
        PlayerExtensions.ChatSuccess( player, string.Format( SimpleDeliveryText.Get( "delivery.collected", "Carga coletada. Entregue em {0} por ${1}." ), destination.Data.Name, run.Reward ) );
        PlayerExtensions.ChatInfo( player, CargoSummary( cargo ) );
        PlayerExtensions.ChatInfo( player, SimpleDeliveryText.Get( "cargo.open-hint", "Equipe a Backpack e clique para ver a carga." ) );
    }

    public static bool CanSelectRoute( SimpleDeliveryPointData route, SimpleDeliveryPointData depot, int minimumDistance, int bagCapacity )
    {
        return route != null && !route.IsDepot && !route.IsBuyer && !route.Disabled && depot.IsDepot && depot.DepotId != Guid.Empty &&
            route.DepotId == depot.DepotId && route.Position.Distance( depot.Position ) >= minimumDistance &&
            CargoUnits( route.Cargo ) <= bagCapacity;
    }

    private static bool IsRouteActive( List<SimpleDeliveryRun> active, Guid destinationId )
    {
        if ( active != null )
            foreach ( var run in active )
                if ( run.Destination.ObjectId == destinationId ) return true;
        return false;
    }

    private void DropCargo( Player player, List<SimpleDeliveryRun> active, SimpleDeliveryRun selected = null )
    {
        if ( !ready || active == null || active.Count == 0 || !HasCargoBagEquipped( player ) )
        {
            PlayerExtensions.ChatWarn( player, SimpleDeliveryText.Get( "cargo.drop-unavailable", "Equipe a Backpack e tenha carga ativa para largar as caixas." ) );
            return;
        }

        var crates = new List<GameObject>();
        try
        {
            var model = Model.Load( CrateModel );
            if ( model == null || model.IsError ) model = Model.Load( FallbackModel );
            if ( model == null || model.IsError ) throw new Exception( "Modelo de caixa indisponível." );
            var rotation = Rotation.FromYaw( player.WorldRotation.Angles().yaw );
            var origin = player.WorldPosition + Vector3.Up * 24f;
            var ahead = Scene.Trace.Ray( origin, origin + rotation.Forward * 44f ).IgnoreGameObjectHierarchy( player.GameObject ).Run();
            var center = ahead.Hit ? ahead.HitPosition - rotation.Forward * 16f : origin + rotation.Forward * 44f;
            var columns = new float[] { 0f, -30f, 30f };
            var droppedRuns = selected == null ? active : new List<SimpleDeliveryRun> { selected };
            for ( var i = 0; i < droppedRuns.Count; i++ )
            {
                var crate = Scene.CreateObject( false );
                crates.Add( crate );
                var run = droppedRuns[i];
                crate.Name = string.Format( SimpleDeliveryText.Get( "cargo.dropped-crate", "Caixa de entrega — {0}" ), run.Destination.Data.Name );
                crate.WorldPosition = center + rotation.Right * columns[i % columns.Length] + Vector3.Up * ((i / columns.Length) * 28f);
                crate.Tags.Add( "entity" );
                crate.Tags.Add( DroppedCargoTag );
                crate.Tags.Add( "pocket_item" );
                crate.Tags.Add( "claimable_entity" );
                crate.Tags.Add( "hands_interact" );
                crate.Tags.Add( "public_hands" );
                crate.Components.Create<BoxCollider>().Scale = new Vector3( 26f, 26f, 26f );
                crate.Components.Create<Rigidbody>();
                crate.Components.Create<BaseEntity>();
                var data = crate.Components.Create<SimpleDeliveryDroppedCargo>();
                data.CargoId = Guid.NewGuid();
                data.OriginalCourier = player.SteamId;
                data.RecoveryOwner = player.SteamId;
                data.RecoverableRun = run;
                data.Destination = run.Destination.Data.Name;
                data.CargoJson = Json.Serialize( run.Cargo );
                AddCrateVisual( crate, model, 26f, Color.White );
            }
            foreach ( var crate in crates ) SpawnOnNetwork( crate );
            foreach ( var crate in crates )
            {
                var cargo = crate.Components.Get<SimpleDeliveryDroppedCargo>();
                issuedCargo.Add( cargo.CargoId, cargo );
            }
        }
        catch ( Exception ex )
        {
            foreach ( var crate in crates )
                if ( crate.IsValid() ) crate.Destroy();
            Log.Warning( "[Simple Delivery] Falha ao largar carga de " + player.SteamId + ": " + ex.Message );
            PlayerExtensions.ChatWarn( player, SimpleDeliveryText.Get( "cargo.drop-failed", "As caixas não puderam ser largadas. A carga continua na sua Backpack." ) );
            return;
        }
        if ( selected == null ) ResetDelivery( player.SteamId );
        else RemoveRun( player.SteamId, active, selected );
        PlayerExtensions.ChatInfo( player, string.Format( SimpleDeliveryText.Get( "cargo.dropped", "Você largou {0} caixa(s). As rotas foram canceladas." ), crates.Count ) );
    }

    private void InvalidateRecovery( long steamId, SimpleDeliveryPoint destination = null )
    {
        if ( issuedCargo == null ) return;
        foreach ( var cargo in issuedCargo.Values )
        {
            if ( cargo == null || !cargo.IsValid() || cargo.RecoveryOwner != steamId ) continue;
            if ( destination != null && (cargo.RecoverableRun == null || cargo.RecoverableRun.Destination != destination) ) continue;
            cargo.CloseRecovery();
        }
    }

    private void UpdateRecoverableDestination( SimpleDeliveryPoint previous, SimpleDeliveryPoint replacement, bool fromEditor )
    {
        foreach ( var cargo in issuedCargo.Values )
        {
            if ( cargo == null || !cargo.IsValid() ) continue;
            var run = cargo.RecoverableRun;
            if ( run == null || run.Destination != previous ) continue;
            if ( fromEditor && replacement != null && !replacement.Data.Disabled && replacement.Data.DepotId == run.DepotId )
                run.Destination = replacement;
            else cargo.CloseRecovery();
        }
    }

    private void AddRun( long steamId, List<SimpleDeliveryRun> active, SimpleDeliveryRun run )
    {
        if ( active == null )
        {
            active = new List<SimpleDeliveryRun>();
            runs[steamId] = active;
        }
        active.Add( run );
        PublishActiveRoutes( steamId );
    }

    private void RecoverCargo( Player player, SimpleDeliveryDroppedCargo cargo )
    {
        var id = player.SteamId;
        if ( cargo.RecoveryOwner != id || !issuedCargo.TryGetValue( cargo.CargoId, out var issued ) || issued != cargo ) return;
        var obj = cargo.GameObject;
        if ( !obj.Enabled || obj.Tags.Has( "pocket" ) ) return;

        var run = cargo.RecoverableRun;
        if ( run == null || run.Player != player || run.Connection != player.ConnectionId ) return;
        var depot = FindDepot( run.DepotId );
        if ( DestinationIssue( run.Destination, depot ) != null || run.Destination.Data.DepotId != run.DepotId ||
            !CanUseDepot( player, depot.Data ) )
        {
            PlayerExtensions.ChatWarn( player, SimpleDeliveryText.Get( "cargo.recovery-unavailable", "A rota desta caixa está indisponível." ) );
            return;
        }
        if ( !HasCargoBagEquipped( player ) )
        {
            PlayerExtensions.ChatWarn( player, SimpleDeliveryText.Get( "cargo.recovery-equip", "Equipe a Backpack para recuperar a caixa." ) );
            return;
        }
        runs.TryGetValue( id, out var active );
        if ( IsRouteActive( active, run.Destination.ObjectId ) )
        {
            PlayerExtensions.ChatWarn( player, SimpleDeliveryText.Get( "delivery.already-active", "Esta rota já está em andamento." ) );
            return;
        }
        if ( CargoUnits( run.Cargo ) > CapacityForTier( GetBagTier( id ) ) - CountUsedSlots( active ) )
        {
            PlayerExtensions.ChatWarn( player, SimpleDeliveryText.Get( "cargo.not-enough-slots", "Não há espaço suficiente na bolsa para essa carga." ) );
            return;
        }
        if ( obj.Network.Owner != null && !obj.Network.DropOwnership() )
        {
            PlayerExtensions.ChatWarn( player, SimpleDeliveryText.Get( "cargo.recovery-failed", "A caixa não pôde ser recuperada. Tente novamente." ) );
            return;
        }

        issuedCargo.Remove( cargo.CargoId );
        obj.Enabled = false;
        AddRun( id, active, run );
        obj.Destroy();
        PlayerExtensions.ChatSuccess( player, string.Format( SimpleDeliveryText.Get( "cargo.recovered", "Caixa recuperada. Retome a entrega para {0}." ), run.Destination.Data.Name ) );
    }

    public static string DangerName( int danger )
    {
        if ( danger == 2 ) return SimpleDeliveryText.Get( "danger.high", "Alto" );
        if ( danger == 1 ) return SimpleDeliveryText.Get( "danger.medium", "Médio" );
        return SimpleDeliveryText.Get( "danger.low", "Baixo" );
    }

    public static uint RewardFor( SimpleDeliveryPointData destination )
    {
        return (uint)(destination.RewardOverride > 0 ? destination.RewardOverride : DefaultReward);
    }

    public static string CargoName( string name )
    {
        return name == "" ? SimpleDeliveryText.Get( "cargo.box", "Caixa de entrega" ) : name;
    }

    public static List<SimpleDeliveryCargoItem> BuildRouteCargo( SimpleDeliveryPointData route )
    {
        var cargo = new List<SimpleDeliveryCargoItem>();
        foreach ( var item in route.Cargo )
            cargo.Add( new SimpleDeliveryCargoItem { Name = item.Name, Quantity = item.Quantity } );
        if ( cargo.Count == 0 ) cargo.Add( new SimpleDeliveryCargoItem { Name = "", Quantity = 1 } );
        return cargo;
    }

    public static string CargoSummary( List<SimpleDeliveryCargoItem> items )
    {
        if ( items.Count == 0 ) return "1 × " + CargoName( "" );
        var lines = new List<string>();
        foreach ( var item in items ) lines.Add( item.Quantity + " × " + CargoName( item.Name ) );
        return string.Join( " · ", lines );
    }

    public static int CargoUnits( List<SimpleDeliveryCargoItem> items )
    {
        // Saved routes with no custom manifest use one default delivery box.
        if ( items.Count == 0 ) return 1;
        var count = 0;
        foreach ( var item in items ) count += item.Quantity;
        return count;
    }

    private static bool ValidCargo( List<SimpleDeliveryCargoItem> items )
    {
        if ( items == null || items.Count > MaxCargoTypes ) return false;
        var names = new HashSet<string>( StringComparer.OrdinalIgnoreCase );
        foreach ( var item in items )
        {
            if ( item == null || string.IsNullOrWhiteSpace( item.Name ) || item.Name.Length > 40 ||
                item.Name.IndexOfAny( new char[] { '\r', '\n', '\t', ':', ';' } ) >= 0 ||
                item.Quantity < 1 || item.Quantity > MaxCargoQuantity || !names.Add( item.Name.Trim() ) ) return false;
        }
        return true;
    }

    public static List<SimpleDeliveryCargoItem> ParseCargo( string text )
    {
        var cargo = new List<SimpleDeliveryCargoItem>();
        if ( string.IsNullOrWhiteSpace( text ) ) return cargo;
        if ( text.Length > 384 ) return null;
        foreach ( var entry in text.Split( ';' ) )
        {
            var pair = entry.Split( ':' );
            int quantity;
            if ( pair.Length != 2 || !int.TryParse( pair[1].Trim(), out quantity ) ) return null;
            cargo.Add( new SimpleDeliveryCargoItem { Name = pair[0].Trim(), Quantity = quantity } );
        }
        return ValidCargo( cargo ) ? cargo : null;
    }

    private const string DefaultBoxPriceKey = "@box";
    private const int BuyPriceLimit = 100000;
    private const int MaxBuyPriceTypes = 24;
    public const int BuyPriceTextLimit = 1200;

    private static bool ValidBuyPrices( List<SimpleDeliveryCargoItem> prices )
    {
        if ( prices == null || prices.Count > MaxBuyPriceTypes ) return false;
        var names = new HashSet<string>( StringComparer.OrdinalIgnoreCase );
        foreach ( var price in prices )
        {
            if ( price == null || string.IsNullOrWhiteSpace( price.Name ) || price.Name.Length > 40 ||
                price.Name.IndexOfAny( new char[] { '\r', '\n', '\t', ':', ';' } ) >= 0 ||
                price.Quantity < 1 || price.Quantity > BuyPriceLimit || !names.Add( price.Name.Trim() ) ) return false;
        }
        return true;
    }

    public static List<SimpleDeliveryCargoItem> ParseBuyPrices( string text )
    {
        var prices = new List<SimpleDeliveryCargoItem>();
        if ( string.IsNullOrWhiteSpace( text ) ) return prices;
        if ( text.Length > BuyPriceTextLimit ) return null;
        foreach ( var entry in text.Split( ';' ) )
        {
            var pair = entry.Split( ':' );
            if ( pair.Length != 2 || !int.TryParse( pair[1].Trim(), out var price ) ) return null;
            prices.Add( new SimpleDeliveryCargoItem { Name = pair[0].Trim(), Quantity = price } );
        }
        return ValidBuyPrices( prices ) ? prices : null;
    }

    public static string FormatBuyPrices( List<SimpleDeliveryCargoItem> prices )
    {
        var rows = new List<string>();
        foreach ( var price in prices ) rows.Add( price.Name + ": " + price.Quantity );
        return string.Join( "; ", rows );
    }

    public static uint PriceCargo( List<SimpleDeliveryCargoItem> cargo, List<SimpleDeliveryCargoItem> prices )
    {
        if ( cargo == null || cargo.Count == 0 ) return 0;
        uint total = 0;
        foreach ( var item in cargo )
        {
            var name = string.IsNullOrWhiteSpace( item.Name ) ? DefaultBoxPriceKey : item.Name.Trim();
            if ( item.Quantity < 1 || item.Quantity > MaxCargoQuantity ) return 0;
            var rate = 0;
            foreach ( var price in prices )
            {
                if ( !string.Equals( name, price.Name.Trim(), StringComparison.OrdinalIgnoreCase ) ) continue;
                rate = price.Quantity;
                break;
            }
            if ( rate == 0 ) return 0;
            total += (uint)(rate * item.Quantity);
        }
        return total;
    }

    private void OfferCargoSale( Player player, SimpleDeliveryPoint buyer )
    {
        var id = player.SteamId;
        if ( buyer.Data.Disabled )
        {
            PlayerExtensions.ChatWarn( player, SimpleDeliveryText.Get( "buyer.inactive", "O comprador está indisponível." ) );
            return;
        }
        if ( sales.ContainsKey( id ) ) return;
        offers.TryGetValue( id, out var previous );
        SimpleDeliveryDroppedCargo chosen = null;
        var range = UseRange;
        foreach ( var pair in issuedCargo )
        {
            var crate = pair.Value;
            if ( crate == null || !crate.IsValid() || !crate.WasPocketed || crate.OriginalCourier == id ) continue;
            var obj = crate.GameObject;
            if ( !obj.Enabled || obj.Tags.Has( "pocket" ) || obj.Network.Owner != player.Connection ) continue;
            var distance = obj.WorldPosition.Distance( buyer.Object.WorldPosition );
            if ( distance >= range || obj.WorldPosition.Distance( player.WorldPosition ) > UseRange ) continue;
            var sight = Scene.Trace.Ray( player.AimRay.Position, obj.WorldPosition )
                .IgnoreGameObjectHierarchy( player.GameObject ).IgnoreGameObjectHierarchy( buyer.Object ).Run();
            if ( sight.Hit && (sight.GameObject == null || sight.GameObject.Root != obj) ) continue;
            if ( previous != null && previous.CargoId == pair.Key && previous.Expires >= Time.Now )
            {
                chosen = crate;
                break;
            }
            chosen = crate;
            range = distance;
        }

        if ( chosen == null )
        {
            offers.Remove( id );
            PlayerExtensions.ChatInfo( player, SimpleDeliveryText.Get( "buyer.bring-crate", "Tire do Pocket uma caixa descartada por outro entregador e coloque-a perto do comprador." ) );
            return;
        }
        var cargo = Json.Deserialize<List<SimpleDeliveryCargoItem>>( chosen.CargoJson );
        var price = PriceCargo( cargo, buyer.Data.BuyPrices );
        if ( price == 0 )
        {
            offers.Remove( id );
            PlayerExtensions.ChatWarn( player, SimpleDeliveryText.Get( "buyer.unpriced", "O comprador não tem preço para todos os itens desta caixa." ) );
            return;
        }
        if ( previous != null && previous.Seller == player && previous.BuyerId == buyer.ObjectId &&
            previous.CargoId == chosen.CargoId && previous.Price == price && previous.Expires >= Time.Now )
        {
            offers.Remove( id );
            BeginCargoSale( player, previous );
            return;
        }
        offers[id] = new SimpleDeliverySale
        {
            Seller = player, BuyerId = buyer.ObjectId, Cargo = chosen, CargoId = chosen.CargoId, Price = price, Expires = Time.Now + 8f
        };
        PlayerExtensions.ChatInfo( player, string.Format( SimpleDeliveryText.Get( "buyer.quote", "{0} · ${1}. Pressione [E] novamente para vender." ), CargoSummary( cargo ), price ) );
    }

    private void BeginCargoSale( Player player, SimpleDeliverySale sale )
    {
        var obj = sale.Cargo.GameObject;
        if ( !obj.Network.DropOwnership() )
        {
            PlayerExtensions.ChatWarn( player, SimpleDeliveryText.Get( "buyer.failed", "Não foi possível confirmar a compra." ) );
            return;
        }
        obj.Enabled = false;
        obj.Network.Refresh();
        try
        {
            sale.Result = player.PayHost( sale.Price, "Simple Delivery | Black Market", false );
            if ( sale.Result == null ) throw new Exception( "Pagamento indisponível." );
            sales.Add( player.SteamId, sale );
        }
        catch ( Exception ex )
        {
            Log.Warning( "[Simple Delivery] Falha na venda de " + sale.CargoId + " | " + ex.Message );
            RestoreSaleCrate( sale );
        }
    }

    private void RestoreSaleCrate( SimpleDeliverySale sale )
    {
        if ( sale.Cargo != null && sale.Cargo.IsValid() )
        {
            var obj = sale.Cargo.GameObject;
            obj.Enabled = true;
            obj.Network.Refresh();
            if ( IsActivePlayer( sale.Seller ) ) obj.Network.AssignOwnership( sale.Seller.Connection );
        }
        if ( IsActivePlayer( sale.Seller ) )
            PlayerExtensions.ChatWarn( sale.Seller, SimpleDeliveryText.Get( "buyer.failed", "Não foi possível confirmar a compra." ) );
    }

    private void CheckSales()
    {
        expiredCargo.Clear();
        foreach ( var pair in issuedCargo )
        {
            var cargo = pair.Value;
            if ( cargo == null || !cargo.IsValid() ) expiredCargo.Add( pair.Key );
            else if ( cargo.GameObject.Tags.Has( "pocket" ) ) cargo.WasPocketed = true;
        }
        foreach ( var id in expiredCargo ) issuedCargo.Remove( id );
        finished.Clear();
        foreach ( var pair in offers )
            if ( pair.Value.Expires < Time.Now || !IsActivePlayer( pair.Value.Seller ) ) finished.Add( pair.Key );
        foreach ( var id in finished ) offers.Remove( id );
        finished.Clear();
        foreach ( var pair in sales )
            if ( pair.Value.Result.IsCompleted ) finished.Add( pair.Key );
        foreach ( var id in finished )
        {
            var sale = sales[id];
            sales.Remove( id );
            _ = ConfirmCargoSale( id, sale );
        }
    }

    private async Task ConfirmCargoSale( long id, SimpleDeliverySale sale )
    {
        var paid = false;
        if ( !sale.Result.IsCanceled && !sale.Result.IsFaulted ) paid = await sale.Result;
        if ( !paid )
        {
            Log.Warning( "[Simple Delivery] Pagamento de revenda falhou | " + sale.CargoId + " | SteamID " + id );
            RestoreSaleCrate( sale );
            return;
        }
        issuedCargo.Remove( sale.CargoId );
        if ( sale.Cargo != null && sale.Cargo.IsValid() ) sale.Cargo.GameObject.Destroy();
        Log.Info( "[Simple Delivery] Revenda concluída | " + sale.CargoId + " | SteamID " + id + " | $" + sale.Price );
        if ( IsActivePlayer( sale.Seller ) )
            PlayerExtensions.ChatSuccess( sale.Seller, string.Format( SimpleDeliveryText.Get( "buyer.paid", "Caixa vendida por ${0}." ), sale.Price ) );
    }

    private string FormatReward( SimpleDeliveryPointData destination )
    {
        var mode = destination.RewardOverride > 0 ? SimpleDeliveryText.Get( "reward.custom", " (personalizada)" ) : SimpleDeliveryText.Get( "reward.default", " (padrão)" );
        return "$" + RewardFor( destination ) + mode;
    }

    private string DestinationIssue( SimpleDeliveryPoint destination, SimpleDeliveryPoint depot )
    {
        if ( destination.Data.Disabled ) return SimpleDeliveryText.Get( "point.npc-inactive", "NPC desativado" );
        if ( !destination.Object.IsValid() ) return SimpleDeliveryText.Get( "point.npc-unavailable", "NPC indisponível" );
        if ( depot == null ) return SimpleDeliveryText.Get( "point.depot-missing", "depósito não cadastrado" );
        if ( !depot.Object.IsValid() ) return SimpleDeliveryText.Get( "point.depot-unavailable", "depósito indisponível no mapa" );
        if ( destination.Data.Position.Distance( depot.Data.Position ) < options.MinimumRouteDistance )
            return SimpleDeliveryText.Get( "point.too-close", "muito perto do depósito" );
        return null;
    }

    private void Deliver( Player player, List<SimpleDeliveryRun> active, SimpleDeliveryPoint point )
    {
        if ( point.Data.Disabled )
        {
            PlayerExtensions.ChatWarn( player, SimpleDeliveryText.Get( "delivery.inactive", "Este recebedor está inativo." ) );
            return;
        }
        SimpleDeliveryRun run = null;
        if ( active != null )
        {
            foreach ( var candidate in active )
            {
                if ( candidate.Destination != point ) continue;
                run = candidate;
                break;
            }
        }
        if ( run == null )
        {
            var message = active == null ? SimpleDeliveryText.Get( "delivery.pickup-first", "Retire uma caixa no depósito primeiro." )
                : SimpleDeliveryText.Get( "delivery.route-not-active", "Nenhuma rota ativa para esse destino." );
            PlayerExtensions.ChatWarn( player, message );
            return;
        }

        var depot = FindDepot( run.DepotId );
        if ( depot == null || !CanUseDepot( player, depot.Data ) || point.Data.DepotId != run.DepotId )
        {
            RemoveRun( player.SteamId, active, run );
            PlayerExtensions.ChatWarn( player, SimpleDeliveryText.Get( "delivery.access-denied", "Seu emprego não está autorizado a fazer entregas neste depósito." ) );
            return;
        }
        var id = player.SteamId;
        if ( payments.ContainsKey( id ) )
        {
            PlayerExtensions.ChatInfo( player, SimpleDeliveryText.Get( "delivery.wait", "Aguarde o pagamento da entrega anterior." ) );
            return;
        }
        // Remove the fulfilled route before starting its payment so repeated use cannot pay it twice.
        RemoveRun( id, active, run );
        try
        {
            var result = player.PayHost( run.Reward, "Simple Delivery", false );
            if ( result == null ) throw new Exception( "O DXRP não retornou uma tarefa de pagamento." );
            payments.Add( id, new SimpleDeliveryPayment { Run = run, Result = result } );
        }
        catch ( Exception ex )
        {
            Log.Warning( "[Simple Delivery] Falha no pagamento de " + id + ": " + ex.Message );
            PlayerExtensions.ChatWarn( player, SimpleDeliveryText.Get( "delivery.payment-unconfirmed", "Não foi possível confirmar o pagamento. Consulte a equipe." ) );
        }
    }

    private void CheckPayments()
    {
        finished.Clear();
        foreach ( var pair in payments )
        {
            if ( pair.Value.Result.IsCompleted ) finished.Add( pair.Key );
        }
        foreach ( var id in finished )
        {
            var payment = payments[id];
            payments.Remove( id );
            _ = ConfirmPayment( id, payment );
        }
    }

    private async Task ConfirmPayment( long id, SimpleDeliveryPayment payment )
    {
        var paid = false;
        var run = payment.Run;
        // The task is complete and its final state cannot change. Breen cannot await inside try/catch.
        if ( payment.Result.IsCanceled || payment.Result.IsFaulted )
        {
            Log.Warning( "[Simple Delivery] Pagamento cancelado ou com erro: " + id + " | $" + run.Reward );
        }
        else
        {
            paid = await payment.Result;
            if ( !paid ) Log.Warning( "[Simple Delivery] Pagamento recusado: " + id + " | $" + run.Reward );
        }

        if ( paid ) AwardExperience( id, run );
        if ( !IsActivePlayer( run.Player ) || run.Player.ConnectionId != run.Connection ) return;
        if ( paid ) PlayerExtensions.ChatSuccess( run.Player, string.Format( SimpleDeliveryText.Get( "delivery.paid", "Entrega concluída. Você recebeu ${0}." ), run.Reward ) );
        else PlayerExtensions.ChatWarn( run.Player, SimpleDeliveryText.Get( "delivery.payment-unconfirmed", "Não foi possível confirmar o pagamento. Consulte a equipe." ) );
    }

    private void UpdateRuns()
    {
        finished.Clear();
        foreach ( var pair in runs )
        {
            var active = pair.Value;
            var previousCount = active.Count;
            for ( var i = active.Count - 1; i >= 0; i-- )
            {
                var run = active[i];
                var depot = FindDepot( run.DepotId );
                if ( DestinationIssue( run.Destination, depot ) != null || !CanUseDepot( run.Player, depot.Data ) ||
                    run.Player.ConnectionId != run.Connection || run.Destination.Data.DepotId != run.DepotId ) active.RemoveAt( i );
            }
            if ( active.Count != previousCount ) finished.Add( pair.Key );
        }
        foreach ( var id in finished ) PublishActiveRoutes( id );
    }

    private void RemoveRun( long id, List<SimpleDeliveryRun> active, SimpleDeliveryRun run )
    {
        active.Remove( run );
        PublishActiveRoutes( id );
    }

    private static int CountUsedSlots( List<SimpleDeliveryRun> active )
    {
        var used = 0;
        if ( active != null )
            foreach ( var run in active ) used += CargoUnits( run.Cargo );
        return used;
    }

    private void PublishActiveRoutes( long id )
    {
        if ( !runs.TryGetValue( id, out var active ) || active.Count == 0 )
        {
            runs.Remove( id );
            ActiveRoutes.Remove( id );
            return;
        }
        var state = new SimpleDeliveryRouteState { UsedSlots = CountUsedSlots( active ) };
        foreach ( var run in active )
        {
            state.Routes.Add( new SimpleDeliveryActiveRoute
            {
                DestinationId = run.Destination.ObjectId,
                Name = run.Destination.Data.Name,
                Position = run.Destination.Data.Position,
                Cargo = run.Cargo, Reward = run.Reward, ExperienceReward = run.ExperienceReward
            } );
        }
        ActiveRoutes[id] = Json.Serialize( state );
    }

    public SimpleDeliveryRouteState ReadActiveRoutes( long steamId )
    {
        var snapshot = ActiveRoutes.TryGetValue( steamId, out var contents ) ? contents : "";
        if ( snapshot != lastRouteSnapshot )
        {
            lastRouteSnapshot = snapshot;
            routeState = snapshot == "" ? new SimpleDeliveryRouteState() : Json.Deserialize<SimpleDeliveryRouteState>( snapshot );
        }
        return routeState;
    }

    private void ClearMap()
    {
        ready = false;
        if ( DepotSettings != null ) DepotSettings.Clear();
        if ( visibleDepots != null ) visibleDepots.Clear();
        // A scene reload or hotload can tear down an instance before its collections bind.
        if ( runs != null ) runs.Clear();
        if ( finished != null ) finished.Clear();
        if ( ActiveRoutes != null ) ActiveRoutes.Clear();
        if ( RoutePickerRequests != null ) RoutePickerRequests.Clear();
        if ( PointSettings != null ) PointSettings.Clear();
        if ( offers != null ) offers.Clear();
        if ( issuedCargo != null ) issuedCargo.Clear();
        if ( points != null )
        {
            foreach ( var point in points )
            {
                if ( point != null && point.Object != null && point.Object.IsValid() )
                    point.Object.Destroy();
            }
            points.Clear();
        }
    }

    private string GetMap()
    {
        foreach ( var fitter in Scene.GetAllComponents<MapFitter>() )
        {
            if ( !fitter.IsValid() ) continue;
            var instance = fitter.MapInstance;
            if ( instance != null && instance.IsValid() && instance.Enabled && instance.IsLoaded &&
                !string.IsNullOrWhiteSpace( instance.MapName ) )
                return instance.MapName.Trim().ToLowerInvariant();
        }
        return "";
    }

    private string StoragePath( int slot )
    {
        // Escape each non-alphanumeric character to keep workshop and local map IDs distinct.
        var encoded = "";
        foreach ( var c in map )
        {
            if ( (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') ) encoded += c;
            else encoded += "_" + ((int)c).ToString( "x4" );
        }
        return "simple_delivery_" + encoded + "_" + slot + ".json";
    }

    private SimpleDeliveryLayout ReadLayout( string path )
    {
        try
        {
            var layout = Json.Deserialize<SimpleDeliveryLayout>( FileSystem.Data.ReadAllText( path ) );
            if ( layout == null || layout.Map != map || layout.Revision < 1 ||
                layout.Points == null || layout.Points.Count > MaxPoints )
                throw new Exception( "Arquivo de pontos inválido." );

            NormalizeLayout( layout );
            return layout;
        }
        catch ( Exception ex )
        {
            Log.Warning( "[Simple Delivery] " + path + ": " + ex.Message );
            return null;
        }
    }

    private static void NormalizeLayout( SimpleDeliveryLayout layout )
    {
        var destinations = new HashSet<string>( StringComparer.OrdinalIgnoreCase );
        var buyers = new HashSet<string>( StringComparer.OrdinalIgnoreCase );
        var depotNames = new HashSet<string>( StringComparer.OrdinalIgnoreCase );
        var depotIds = new HashSet<Guid>();
        var legacyDepotId = Guid.Empty;
        foreach ( var point in layout.Points )
        {
            if ( !ValidPoint( point ) ) throw new Exception( "Ponto inválido." );
            if ( point.IsBuyer )
            {
                if ( !buyers.Add( point.Name ) ) throw new Exception( "Comprador duplicado." );
                continue;
            }
            if ( !point.IsDepot )
            {
                if ( !destinations.Add( point.Name ) ) throw new Exception( "Destino duplicado." );
                continue;
            }
            if ( point.DepotId == Guid.Empty )
            {
                if ( legacyDepotId != Guid.Empty ) throw new Exception( "Mais de um depósito sem identificador." );
                legacyDepotId = Guid.NewGuid();
                point.DepotId = legacyDepotId;
            }
            if ( !depotNames.Add( point.Name ) || !depotIds.Add( point.DepotId ) ) throw new Exception( "Depósito duplicado." );
        }
        foreach ( var point in layout.Points )
        {
            if ( point.IsDepot || point.IsBuyer ) continue;
            if ( point.DepotId == Guid.Empty ) point.DepotId = legacyDepotId;
            if ( point.DepotId != Guid.Empty && !depotIds.Contains( point.DepotId ) )
                throw new Exception( "Destino vinculado a um depósito inexistente." );
        }
    }

    private void RefreshMap()
    {
        var current = GetMap();
        if ( current == map ) return;
        ClearMap();
        map = current;
        revision = 0;
        if ( map == "" ) return;
        try
        {
            var firstPath = StoragePath( 0 );
            var secondPath = StoragePath( 1 );
            var firstExists = FileSystem.Data.FileExists( firstPath );
            var secondExists = FileSystem.Data.FileExists( secondPath );
            var first = firstExists ? ReadLayout( firstPath ) : null;
            var second = secondExists ? ReadLayout( secondPath ) : null;
            var layout = first;
            if ( second != null && (layout == null || second.Revision > layout.Revision) ) layout = second;
            if ( layout == null && (firstExists || secondExists) )
                throw new Exception( "Nenhuma cópia válida da configuração de pontos." );
            if ( layout != null )
            {
                revision = layout.Revision;
                foreach ( var data in layout.Points )
                {
                    var point = SpawnPoint( data );
                    points.Add( point );
                    PublishPoint( point );
                }
            }
            ready = true;
            Log.Info( "[Simple Delivery] " + map + " | " + points.Count + " pontos cadastrados." );
        }
        catch ( Exception ex )
        {
            ClearMap();
            Log.Warning( "[Simple Delivery] Falha ao carregar " + map + ": " + ex.Message );
        }
    }

    private static bool ValidPoint( SimpleDeliveryPointData point )
    {
        return point != null && !string.IsNullOrWhiteSpace( point.Name ) && point.Name.Length <= 40 &&
            point.Name.IndexOfAny( new char[] { '\r', '\n', '\t' } ) < 0 &&
            float.IsFinite( point.Position.x ) && float.IsFinite( point.Position.y ) && float.IsFinite( point.Position.z ) &&
            float.IsFinite( point.Yaw ) && point.RewardOverride >= 0 && point.RewardOverride <= MaxReward &&
            point.Danger >= 0 && point.Danger <= 2 &&
            point.RequiredLevel >= 1 && point.RequiredLevel <= MaxLevels &&
            point.ExperienceReward >= 0 && point.ExperienceReward <= MaxRouteExperience &&
            point.Outfit >= 0 && point.Outfit <= 2 && point.Face >= 0 && point.Face <= 2 &&
            ValidCargo( point.Cargo ) && ValidBuyPrices( point.BuyPrices ) &&
            (point.IsBuyer ? !point.IsDepot && point.DepotId == Guid.Empty && point.Cargo.Count == 0 : point.BuyPrices.Count == 0) &&
            ValidDepotAccess( point ) &&
            (!point.IsDepot || (point.RewardOverride == 0 && point.Danger == 0 && !point.Disabled && point.Outfit == 0 && point.Face == 0 && point.Cargo.Count == 0));
    }

    private static bool ValidDepotAccess( SimpleDeliveryPointData point )
    {
        if ( string.IsNullOrEmpty( point.AccessMode ) ) return string.IsNullOrEmpty( point.AccessId );
        Guid id;
        return point.IsDepot && (point.AccessMode == "emprego" || point.AccessMode == "grupo") &&
            Guid.TryParse( point.AccessId, out id ) && id != Guid.Empty;
    }

    private static bool ApplyDepotAccess( SimpleDeliveryPointData depot, string mode, string reference )
    {
        depot.AccessMode = mode;
        depot.AccessId = reference;
        if ( !ValidDepotAccess( depot ) ) return false;
        if ( mode == "emprego" ) return GameModeJobs.FindByReference( reference ) != null;
        if ( mode == "grupo" ) return GameModeJobs.FindGroupByReference( reference ) != null;
        return true;
    }

    private SimpleDeliveryPoint FindPoint( bool depot, string name, bool buyer = false )
    {
        foreach ( var point in points )
        {
            if ( point.Data.IsDepot == depot && point.Data.IsBuyer == buyer && string.Equals( point.Data.Name, name, StringComparison.OrdinalIgnoreCase ) ) return point;
        }
        return null;
    }

    private SimpleDeliveryPoint FindDepot( Guid depotId )
    {
        if ( depotId == Guid.Empty ) return null;
        foreach ( var point in points )
            if ( point.Data.IsDepot && point.Data.DepotId == depotId && point.Object.IsValid() ) return point;
        return null;
    }

    private SimpleDeliveryPoint FindOnlyDepot()
    {
        SimpleDeliveryPoint found = null;
        foreach ( var point in points )
        {
            if ( !point.Data.IsDepot ) continue;
            if ( found != null ) return null;
            found = point;
        }
        return found;
    }

    private void PublishPoint( SimpleDeliveryPoint point )
    {
        var data = Json.Serialize( point.Data );
        PointSettings[point.ObjectId] = data;
        if ( point.Data.IsDepot ) DepotSettings[point.Data.DepotId] = data;
    }

    private static SimpleDeliveryPointData CopyPoint( SimpleDeliveryPointData data )
    {
        return new SimpleDeliveryPointData
        {
            Name = data.Name, Position = data.Position, Yaw = data.Yaw, IsDepot = data.IsDepot, DepotId = data.DepotId,
            RewardOverride = data.RewardOverride, Danger = data.Danger, Disabled = data.Disabled, Outfit = data.Outfit, Face = data.Face, Cargo = data.Cargo,
            AccessMode = data.AccessMode, AccessId = data.AccessId, IsBuyer = data.IsBuyer, BuyPrices = data.BuyPrices,
            RequiredLevel = data.RequiredLevel, ExperienceReward = data.ExperienceReward
        };
    }

    private SimpleDeliveryPoint FindPointById( Guid id )
    {
        foreach ( var point in points )
            if ( point.ObjectId == id && point.Object.IsValid() ) return point;
        return null;
    }

    public void EditFromPanel( Player player, string[] args )
    {
        if ( !Networking.IsHost || !CanManage( player ) || args == null || args.Length < 4 ) return;
        RefreshMap();
        Guid id;
        if ( !ready || !Guid.TryParse( args[1], out id ) ) return;
        var point = FindPointById( id );
        var lookedAt = LookAtPoint( player );
        if ( point == null || lookedAt != point.Object )
        {
            PlayerExtensions.ChatWarn( player, SimpleDeliveryText.Get( "admin.approach", "Aproxime-se e olhe para o ponto que quer editar." ) );
            return;
        }

        if ( args[0] == "route" && point.Data.IsDepot && args.Length == 14 )
        {
            Guid routeId;
            if ( !Guid.TryParse( args[3], out routeId ) || (args[10] != "0" && args[10] != "1") ||
                !int.TryParse( args[11], out var danger ) || danger < 0 || danger > 2 ) return;
            var destination = FindPointById( routeId );
            if ( destination == null || destination.Data.IsDepot || !CanEditRouteLink( destination.Data, point.Data.DepotId ) ||
                !MatchesPoint( id, args[2] ) || !MatchesPoint( routeId, args[4] ) )
            {
                PlayerExtensions.ChatWarn( player, SimpleDeliveryText.Get( "admin.route-changed", "A rota foi alterada. Abra o painel novamente." ) );
                return;
            }
            if ( !int.TryParse( args[12], out var level ) || level < 1 || level > ProgressionLevelCount() ||
                !int.TryParse( args[13], out var experience ) || experience < 0 || experience > MaxRouteExperience )
            {
                PlayerExtensions.ChatWarn( player, ProgressionFieldsError() );
                return;
            }
            SaveDepotRoute( player, point, destination, args[5], args[6], args[7], args[8], args[9], args[10] == "1", danger, level, experience );
            return;
        }
        if ( args[0] != "point" || args.Length != (point.Data.IsBuyer ? 8 : point.Data.IsDepot ? 6 : 7) ) return;
        if ( !MatchesPoint( id, args[2] ) )
        {
            PlayerExtensions.ChatWarn( player, SimpleDeliveryText.Get( "admin.point-changed", "O ponto foi alterado. Abra o painel novamente." ) );
            return;
        }
        var data = CopyPoint( point.Data );
        data.Name = args[3].Trim();
        if ( data.IsDepot && !ApplyDepotAccess( data, args[4], args[5] ) )
        {
            WarnInvalidAccess( player );
            return;
        }
        if ( !data.IsDepot )
        {
            int outfit;
            int face;
            if ( (args[4] != "0" && args[4] != "1") || !int.TryParse( args[5], out outfit ) || !int.TryParse( args[6], out face ) ) return;
            data.Disabled = args[4] == "0";
            data.Outfit = outfit;
            data.Face = face;
        }
        if ( data.IsBuyer )
        {
            data.BuyPrices = ParseBuyPrices( args[7] );
            if ( data.BuyPrices == null )
            {
                PlayerExtensions.ChatWarn( player, SimpleDeliveryText.Get( "buyer.invalid-prices", "Use Item: preço; Outro item: preço. Até 24 itens, de $1 a $100.000 por unidade." ) );
                return;
            }
        }
        var existing = FindPoint( data.IsDepot, data.Name, data.IsBuyer );
        if ( !ValidPoint( data ) || (existing != null && existing != point) )
        {
            PlayerExtensions.ChatWarn( player, SimpleDeliveryText.Get( "admin.invalid-edit", "Use um nome único de 1 a 40 caracteres e seleções válidas." ) );
            return;
        }
        CommitPoint( player, point, data, true );
    }

    public static bool CanEditRouteLink( SimpleDeliveryPointData route, Guid depotId )
    {
        return depotId != Guid.Empty && route != null && !route.IsDepot && !route.IsBuyer &&
            (route.DepotId == Guid.Empty || route.DepotId == depotId);
    }

    private void SaveDepotRoute( Player player, SimpleDeliveryPoint depot, SimpleDeliveryPoint destination,
        string name, string rewardValue, string cargoValue, string mode, string reference, bool link, int danger, int level, int experience )
    {
        var depotData = CopyPoint( depot.Data );
        depotData.Name = name.Trim();
        var existing = FindPoint( true, depotData.Name );
        if ( existing != null && existing != depot )
        {
            PlayerExtensions.ChatWarn( player, SimpleDeliveryText.Get( "editor.access-invalid-name", "Já existe um depósito com esse nome." ) );
            return;
        }
        if ( !ApplyDepotAccess( depotData, mode, reference ) )
        {
            WarnInvalidAccess( player );
            return;
        }
        if ( !ValidPoint( depotData ) )
        {
            PlayerExtensions.ChatWarn( player, SimpleDeliveryText.Get( "admin.name-length", "Use um nome de 1 a 40 caracteres." ) );
            return;
        }
        int reward;
        if ( !int.TryParse( rewardValue, out reward ) || reward < 0 || reward > MaxReward ) return;
        var cargo = ParseCargo( cargoValue );
        if ( cargo == null )
        {
            PlayerExtensions.ChatWarn( player, SimpleDeliveryText.Get( "cargo.invalid", "Use Item: quantidade; Outro item: quantidade. Até 8 itens distintos, com 1 a 99 unidades cada." ) );
            return;
        }

        var routeData = CopyPoint( destination.Data );
        if ( link && routeData.DepotId == Guid.Empty &&
            routeData.Position.Distance( depotData.Position ) < options.MinimumRouteDistance )
        {
            PlayerExtensions.ChatWarn( player, SimpleDeliveryText.Get( "point.too-close", "muito perto do depósito" ) );
            return;
        }
        routeData.DepotId = link ? depotData.DepotId : Guid.Empty;
        routeData.RewardOverride = reward;
        routeData.Danger = danger;
        routeData.RequiredLevel = level;
        routeData.ExperienceReward = experience;
        routeData.Cargo = cargo;
        SimpleDeliveryPoint updatedDepot = null;
        try
        {
            if ( depotData.Name != depot.Data.Name ) updatedDepot = SpawnPoint( depotData );
            SaveLayout( depot, depotData, destination, routeData );
        }
        catch ( Exception ex )
        {
            if ( updatedDepot != null && updatedDepot.Object.IsValid() ) updatedDepot.Object.Destroy();
            Log.Warning( "[Simple Delivery] Falha ao salvar depósito e rota: " + ex.Message );
            PlayerExtensions.ChatWarn( player, SimpleDeliveryText.Get( "admin.point-save-failed", "Não foi possível salvar o ponto. Consulte o log do servidor." ) );
            return;
        }

        var oldDepotData = depot.Data;
        if ( updatedDepot != null )
        {
            points.Remove( depot );
            PointSettings.Remove( depot.ObjectId );
            if ( depot.Object.IsValid() ) depot.Object.Destroy();
            points.Add( updatedDepot );
            PublishPoint( updatedDepot );
        }
        else
        {
            depot.Data = depotData;
            PublishPoint( depot );
        }
        if ( oldDepotData.Name != depotData.Name || oldDepotData.AccessMode != depotData.AccessMode ||
            oldDepotData.AccessId != depotData.AccessId )
            LogPointChange( player, "ponto editado", oldDepotData, depotData );
        var before = destination.Data;
        destination.Data = routeData;
        PublishPoint( destination );
        LogPointChange( player, "rota editada", before, routeData );
        PlayerExtensions.ChatSuccess( player, SimpleDeliveryText.Get( "admin.point-saved", "Ponto salvo: " ) + PointSummary( routeData ) );
    }

    private static void WarnInvalidAccess( Player player )
    {
        PlayerExtensions.ChatWarn( player, SimpleDeliveryText.Get( "editor.access-invalid", "Escolha um emprego ou grupo existente no modo." ) );
    }

    private bool MatchesPoint( Guid id, string expected )
    {
        return PointSettings.ContainsKey( id ) && PointSettings[id] == expected;
    }

    public void HandleAdmin( Player player, string[] args )
    {
        if ( !Networking.IsHost || !IsActivePlayer( player ) || !RankSystem.HasPermission( player.SteamId, ManagePermission ) ) return;
        RefreshMap();
        if ( !ready )
        {
            PlayerExtensions.ChatWarn( player, SimpleDeliveryText.Get( "admin.map-unavailable", "O mapa de entregas ainda não está disponível. Confira o log do servidor." ) );
            return;
        }

        var action = args != null && args.Length > 0 ? args[0].ToLowerInvariant() : "";
        if ( action == "reward" )
        {
            ConfigureReward( player, args );
            return;
        }
        if ( action == "list" )
        {
            ListPoints( player, args );
            return;
        }

        if ( action == "destination-at" || action == "link" )
        {
            EditDepotDestination( player, args, action == "link" );
            return;
        }
        var buyer = action == "buyer" || action == "remove-buyer";
        var depot = action == "depot" || action == "remove-depot";
        var remove = action == "remove" || action == "remove-depot" || action == "remove-buyer";
        if ( !depot && ((!buyer && action != "destination" && action != "remove") || args.Length < 2) )
        {
            PlayerExtensions.ChatInfo( player, SimpleDeliveryAdminCommand.GetUsage() );
            return;
        }

        var name = args.Length > 1 ? string.Join( " ", args, 1, args.Length - 1 ).Trim() : "Depósito";
        var previous = FindPoint( depot, name, buyer );
        if ( depot && args.Length == 1 && previous == null ) previous = FindOnlyDepot();
        if ( remove )
        {
            if ( previous == null ) PlayerExtensions.ChatWarn( player, SimpleDeliveryText.Get( "admin.point-missing", "Ponto não encontrado." ) );
            else if ( depot && HasLinkedRoutes( previous.Data.DepotId ) )
                PlayerExtensions.ChatWarn( player, SimpleDeliveryText.Get( "admin.depot-has-routes", "Vincule as rotas a outro depósito ou remova os destinos antes de apagar este depósito." ) );
            else CommitPoint( player, previous, null );
            return;
        }
        var linkedDepot = !depot && previous != null ? FindDepot( previous.Data.DepotId ) : null;
        PlacePoint( player, previous, name, depot, linkedDepot, buyer );
    }

    private bool HasLinkedRoutes( Guid depotId )
    {
        foreach ( var point in points )
            if ( !point.Data.IsDepot && point.Data.DepotId == depotId ) return true;
        return false;
    }

    private void EditDepotDestination( Player player, string[] args, bool linkOnly )
    {
        var text = string.Join( " ", args, 1, args.Length - 1 );
        var parts = text.Split( '|' );
        if ( parts.Length != 2 || string.IsNullOrWhiteSpace( parts[0] ) || string.IsNullOrWhiteSpace( parts[1] ) )
        {
            PlayerExtensions.ChatInfo( player, SimpleDeliveryText.Get( "admin.depot-route-usage", "/deliverypoint destination-at <depósito> | <destino> ou /deliverypoint link <depósito> | <destino>" ) );
            return;
        }
        var depot = FindPoint( true, parts[0].Trim() );
        var name = parts[1].Trim();
        var previous = FindPoint( false, name );
        if ( depot == null || !depot.Object.IsValid() || (linkOnly && previous == null) )
        {
            PlayerExtensions.ChatWarn( player, SimpleDeliveryText.Get( "admin.point-missing", "Ponto não encontrado." ) );
            return;
        }
        if ( linkOnly )
        {
            if ( previous.Data.DepotId == depot.Data.DepotId ) return;
            if ( previous.Data.Position.Distance( depot.Data.Position ) < options.MinimumRouteDistance )
            {
                PlayerExtensions.ChatWarn( player, SimpleDeliveryText.Get( "point.too-close", "muito perto do depósito" ) );
                return;
            }
            var data = CopyPoint( previous.Data );
            data.DepotId = depot.Data.DepotId;
            CommitPoint( player, previous, data, true );
            return;
        }
        PlacePoint( player, previous, name, false, depot );
    }

    private void PlacePoint( Player player, SimpleDeliveryPoint previous, string name, bool depot, SimpleDeliveryPoint linkedDepot, bool buyer = false )
    {
        if ( player.InVehicle || (previous == null && points.Count >= MaxPoints) )
        {
            PlayerExtensions.ChatWarn( player, SimpleDeliveryText.Get( "admin.place-limit", "Saia do veículo ou libere espaço na lista de pontos." ) );
            return;
        }
        var hit = Scene.Trace.Ray( player.AimRay, 450f ).IgnoreGameObjectHierarchy( player.GameObject ).UseHitboxes().Run();
        if ( !hit.Hit || hit.Normal.z < 0.7f || (hit.GameObject != null && hit.GameObject.Tags.Has( PointTag )) )
        {
            PlayerExtensions.ChatWarn( player, SimpleDeliveryText.Get( "admin.place-ground", "Mire no chão livre e plano onde quer colocar o ponto." ) );
            return;
        }
        var towardAdmin = player.WorldPosition - hit.HitPosition;
        var yaw = MathF.Atan2( towardAdmin.y, towardAdmin.x ) * (180f / MathF.PI);
        var data = previous == null ? new SimpleDeliveryPointData { Name = name, IsDepot = depot, IsBuyer = buyer } : CopyPoint( previous.Data );
        if ( !depot ) data.DepotId = linkedDepot == null ? Guid.Empty : linkedDepot.Data.DepotId;
        else if ( data.DepotId == Guid.Empty ) data.DepotId = Guid.NewGuid();
        data.Position = hit.HitPosition;
        data.Yaw = yaw;
        if ( !ValidPoint( data ) )
        {
            PlayerExtensions.ChatWarn( player, SimpleDeliveryText.Get( "admin.name-length", "Use um nome de 1 a 40 caracteres." ) );
            return;
        }
        foreach ( var point in points )
        {
            if ( point == previous ) continue;
            var separation = buyer || point.Data.IsBuyer || point.Data.IsDepot == depot ? 64f : 0f;
            if ( data.DepotId != Guid.Empty && point.Data.IsDepot != depot && point.Data.DepotId == data.DepotId )
                separation = options.MinimumRouteDistance;
            if ( point.Data.Position.Distance( data.Position ) >= separation ) continue;
            PlayerExtensions.ChatWarn( player, string.Format( SimpleDeliveryText.Get( "admin.point-too-close", "O ponto está muito perto de {0}." ), point.Data.Name ) );
            return;
        }
        CommitPoint( player, previous, data );
    }

    private void ListPoints( Player player, string[] args )
    {
        var destinations = new List<SimpleDeliveryPoint>();
        var depots = new List<string>();
        var buyers = new List<string>();
        foreach ( var point in points )
        {
            if ( point.Data.IsBuyer ) buyers.Add( point.Data.Name );
            else if ( !point.Data.IsDepot ) destinations.Add( point );
            else depots.Add( point.Data.Name );
        }

        var pages = Math.Max( 1, (destinations.Count + ListPageSize - 1) / ListPageSize );
        var page = 1;
        if ( args.Length > 2 || (args.Length == 2 && (!int.TryParse( args[1], out page ) || page < 1 || page > pages)) )
        {
            PlayerExtensions.ChatInfo( player, string.Format( SimpleDeliveryText.Get( "admin.page-usage", "Use /deliverypoint list [página]. Páginas disponíveis: 1 a {0}." ), pages ) );
            return;
        }

        if ( buyers.Count > 0 )
            PlayerExtensions.ChatInfo( player, SimpleDeliveryText.Get( "buyer.list", "Compradores clandestinos" ) + " · " + string.Join( ", ", buyers ) );
        var depotStatus = depots.Count == 0 ? SimpleDeliveryText.Get( "status.unset", "não cadastrado" ) : string.Join( ", ", depots );
        PlayerExtensions.ChatInfo( player, string.Format( SimpleDeliveryText.Get( "admin.depots-summary", "Depósitos: {0} | Destinos: {1} | Página {2}/{3}" ), depotStatus, destinations.Count, page, pages ) );
        var end = Math.Min( page * ListPageSize, destinations.Count );
        for ( var i = (page - 1) * ListPageSize; i < end; i++ )
        {
            var destination = destinations[i];
            var depot = FindDepot( destination.Data.DepotId );
            var issue = DestinationIssue( destination, depot );
            var requirement = BagRequirement( destination.Data.Cargo );
            if ( issue == null && CargoUnits( destination.Data.Cargo ) > Bag3Capacity ) issue = requirement;
            var status = issue == null ? SimpleDeliveryText.Get( "status.available", "Disponível" ) : SimpleDeliveryText.Get( "status.unavailable", "Indisponível — " ) + issue;
            if ( issue == null && requirement.Length > 0 ) status += " · " + requirement;
            var depotName = depot == null ? SimpleDeliveryText.Get( "status.unset", "não cadastrado" ) : depot.Data.Name;
            PlayerExtensions.ChatInfo( player, destination.Data.Name + " | " + depotName + " | " + FormatReward( destination.Data ) + " | " +
                LevelRequirement( destination.Data.RequiredLevel ) + " | " + destination.Data.ExperienceReward + " XP | " + status );
        }
        if ( page < pages ) PlayerExtensions.ChatInfo( player, SimpleDeliveryText.Get( "admin.next-page", "Próxima página: /deliverypoint list " ) + (page + 1) );
    }

    private void ConfigureReward( Player player, string[] args )
    {
        if ( args.Length < 3 )
        {
            PlayerExtensions.ChatInfo( player, SimpleDeliveryText.Get( "admin.reward-usage", "/deliverypoint reward <valor|default> <nome>" ) );
            return;
        }

        var value = args[1].ToLowerInvariant();
        var reward = 0;
        if ( value != "default" &&
            (!int.TryParse( value, out reward ) || reward < 1 || reward > MaxReward) )
        {
            PlayerExtensions.ChatWarn( player, string.Format( SimpleDeliveryText.Get( "admin.reward-range", "Use um valor inteiro de 1 a {0} ou default." ), MaxReward ) );
            return;
        }

        var name = string.Join( " ", args, 2, args.Length - 2 ).Trim();
        var point = FindPoint( false, name );
        if ( point == null )
        {
            PlayerExtensions.ChatWarn( player, SimpleDeliveryText.Get( "admin.destination-missing", "Destino não encontrado." ) );
            return;
        }

        ApplyReward( player, point, reward );
    }

    private void ApplyReward( Player player, SimpleDeliveryPoint point, int reward )
    {
        var data = CopyPoint( point.Data );
        data.RewardOverride = reward;
        if ( UpdateRouteSettings( player, point, data, "recompensa alterada" ) )
            PlayerExtensions.ChatSuccess( player, string.Format( SimpleDeliveryText.Get( "admin.reward-saved", "{0} paga {1}." ), data.Name, FormatReward( data ) ) );
    }

    private bool UpdateRouteSettings( Player player, SimpleDeliveryPoint point, SimpleDeliveryPointData data, string action )
    {
        try
        {
            SaveLayout( point, data );
        }
        catch ( Exception ex )
        {
            Log.Warning( "[Simple Delivery] Falha ao salvar rota: " + ex.Message );
            PlayerExtensions.ChatWarn( player, SimpleDeliveryText.Get( "admin.point-save-failed", "Não foi possível salvar o ponto. Consulte o log do servidor." ) );
            return false;
        }
        var before = point.Data;
        point.Data = data;
        PublishPoint( point );
        LogPointChange( player, action, before, data );
        return true;
    }

    private void SaveLayout( SimpleDeliveryPoint previous, SimpleDeliveryPointData data,
        SimpleDeliveryPoint second = null, SimpleDeliveryPointData secondData = null )
    {
        if ( revision == long.MaxValue ) throw new Exception( "Limite de versões do arquivo de pontos atingido." );
        var layout = new SimpleDeliveryLayout { Map = map, Revision = revision + 1 };
        foreach ( var point in points )
        {
            var entry = point == previous ? data : point == second ? secondData : point.Data;
            if ( entry != null ) layout.Points.Add( entry );
        }
        if ( previous == null && data != null ) layout.Points.Add( data );

        // Retain the previous verified layout while writing the alternate slot.
        var path = StoragePath( (int)(layout.Revision % 2) );
        var contents = Json.Serialize( layout );
        FileSystem.Data.WriteAllText( path, contents );
        if ( FileSystem.Data.ReadAllText( path ) != contents ) throw new Exception( "Falha ao verificar o arquivo salvo." );
        revision = layout.Revision;
    }

    private void CommitPoint( Player player, SimpleDeliveryPoint previous, SimpleDeliveryPointData data, bool fromEditor = false )
    {
        SimpleDeliveryPoint replacement = null;
        try
        {
            if ( data != null ) replacement = SpawnPoint( data );
            SaveLayout( previous, data );
        }
        catch ( Exception ex )
        {
            if ( replacement != null && replacement.Object.IsValid() ) replacement.Object.Destroy();
            Log.Warning( "[Simple Delivery] Falha ao salvar ponto: " + ex.Message );
            PlayerExtensions.ChatWarn( player, SimpleDeliveryText.Get( "admin.point-save-failed", "Não foi possível salvar o ponto. Consulte o log do servidor." ) );
            return;
        }
        if ( previous != null )
        {
            points.Remove( previous );
            if ( previous.Data.IsDepot && replacement == null ) DepotSettings.Remove( previous.Data.DepotId );
            PointSettings.Remove( previous.ObjectId );
            if ( previous.Object.IsValid() ) previous.Object.Destroy();
            finished.Clear();
            foreach ( var pair in runs )
            {
                var active = pair.Value;
                var changed = false;
                for ( var i = active.Count - 1; i >= 0; i-- )
                {
                    var run = active[i];
                    if ( run.Destination != previous ) continue;
                    changed = true;
                    if ( fromEditor && replacement != null && !data.Disabled && data.DepotId == run.DepotId )
                    {
                        run.Destination = replacement;
                        continue;
                    }
                    if ( IsActivePlayer( run.Player ) )
                        PlayerExtensions.ChatInfo( run.Player, string.Format( SimpleDeliveryText.Get( "delivery.changed", "A rota para {0} foi alterada e cancelada." ), previous.Data.Name ) );
                    active.RemoveAt( i );
                }
                if ( changed ) finished.Add( pair.Key );
            }
            foreach ( var id in finished ) PublishActiveRoutes( id );
        }
        if ( replacement != null )
        {
            points.Add( replacement );
            PublishPoint( replacement );
        }
        if ( previous != null && !previous.Data.IsBuyer && !previous.Data.IsDepot )
            UpdateRecoverableDestination( previous, replacement, fromEditor );
        var before = previous == null ? null : previous.Data;
        var action = fromEditor ? "ponto editado" : data == null ? "ponto removido" : before == null ? "ponto criado" : "ponto movido";
        LogPointChange( player, action, before, data );
        PlayerExtensions.ChatSuccess( player, data == null ? SimpleDeliveryText.Get( "admin.point-removed", "Ponto removido: " ) + before.Name : SimpleDeliveryText.Get( "admin.point-saved", "Ponto salvo: " ) + PointSummary( data ) );
    }

    private string PointSummary( SimpleDeliveryPointData data )
    {
        var location = data.Name + " @ " + data.Position;
        if ( data.IsDepot ) return location;
        if ( data.IsBuyer ) return location + " | " + FormatBuyPrices( data.BuyPrices ) + (data.Disabled ? " | inativo" : " | ativo") + " | roupa " + data.Outfit + " | rosto " + data.Face;
        var depot = FindDepot( data.DepotId );
        var depotName = depot == null ? SimpleDeliveryText.Get( "status.unset", "não cadastrado" ) : depot.Data.Name;
        return location + " | " + SimpleDeliveryText.Get( "hud.depot", "Depósito" ) + ": " + depotName +
            " | " + FormatReward( data ) + " | " + LevelRequirement( data.RequiredLevel ) + " | " + data.ExperienceReward + " XP" + " | " + SimpleDeliveryText.Get( "danger.label", "Perigo" ) + ": " + DangerName( data.Danger ) + " | " + CargoSummary( data.Cargo ) +
            (data.Disabled ? " | inativo" : " | ativo") + " | roupa " + data.Outfit + " | rosto " + data.Face;
    }

    private void LogPointChange( Player player, string action, SimpleDeliveryPointData before, SimpleDeliveryPointData after )
    {
        var details = before == null ? "" : " | Antes: " + PointSummary( before );
        if ( after != null ) details += " | Depois: " + PointSummary( after );
        Log.Info( "[Simple Delivery] " + action + " | Mapa: " + map + " | SteamID: " + player.SteamId + details );
    }

    private SimpleDeliveryPoint SpawnPoint( SimpleDeliveryPointData data )
    {
        var point = data.IsDepot
            ? SpawnDepot( data.Name == "Depósito" ? SimpleDeliveryText.Get( "hud.depot", "Depósito" ) : data.Name, data.Position )
            : SpawnRecipient( data );
        if ( point == null ) throw new Exception( "Não foi possível criar o ponto " + data.Name );
        return new SimpleDeliveryPoint { Data = data, Object = point, ObjectId = point.Id };
    }

    private GameObject SpawnRecipient( SimpleDeliveryPointData data )
    {
        var npc = Scene.CreateObject( false );
        try
        {
            if ( data.IsBuyer ) npc.Tags.Add( "simpledelivery_buyer" );
            npc.Name = (data.IsBuyer ? "Mercado clandestino | " : "Recebedor | ") + data.Name;
            npc.WorldPosition = data.Position + Vector3.Up;
            npc.WorldRotation = Rotation.FromYaw( data.Yaw );
            BuildCitizen( Scene, npc, data.Outfit, data.Face );
            var caption = data.Disabled ? data.Name + SimpleDeliveryText.Get( "point.inactive-suffix", " (inativo)" ) : data.Name;
            AddPointInteraction( npc, caption, Vector3.Up * 35f, new Vector3( 28f, 28f, 70f ), 83f,
                data.IsBuyer ? new Color( 0.79f, 0.66f, 1f ) : new Color( 0.49f, 0.78f, 1f ) );
            SpawnOnNetwork( npc );
            return npc;
        }
        catch
        {
            if ( npc.IsValid() ) npc.Destroy();
            throw;
        }
    }

    public static void BuildCitizen( Scene scene, GameObject citizen, int outfit, int face )
    {
        var model = Model.Load( RecipientModel );
        if ( model == null || model.IsError ) throw new Exception( "Modelo de NPC indisponível: " + RecipientModel );
        var body = citizen.Components.Create<SkinnedModelRenderer>();
        body.Model = model;
        body.UseAnimGraph = true;
        var shirt = outfit == 1 ? "football_tshirt" : "tshirt";
        var trousers = outfit == 2 ? "jeans_black" : "jeans";
        var shoes = outfit == 2 ? "blue_sneakers" : "sneakers";
        AddGarment( scene, body, "Chest", "models/citizen_clothes/shirt/tshirt/models/" + shirt + ".vmdl" );
        AddGarment( scene, body, "Legs", "models/citizen_clothes/trousers/jeans/models/" + trousers + ".vmdl" );
        AddGarment( scene, body, "Feet", "models/citizen_clothes/shoes/sneakers/models/" + shoes + ".vmdl" );
        if ( face != 0 ) citizen.Components.Create<SimpleDeliveryFace>().Preset = face;
    }

    private static void AddGarment( Scene scene, SkinnedModelRenderer body, string bodyGroup, string path )
    {
        GameObject garment = null;
        try
        {
            var model = Model.Load( path );
            if ( model == null || model.IsError ) throw new Exception( "Modelo de roupa não encontrado." );
            garment = scene.CreateObject( false );
            garment.Name = bodyGroup;
            garment.Parent = body.GameObject;
            garment.LocalPosition = Vector3.Zero;
            garment.LocalRotation = Rotation.Identity;
            var renderer = garment.Components.Create<SkinnedModelRenderer>();
            renderer.Model = model;
            renderer.BoneMergeTarget = body;
            body.SetBodyGroup( bodyGroup, 1 );
            garment.Enabled = true;
        }
        catch ( Exception ex )
        {
            if ( garment != null && garment.IsValid() ) garment.Destroy();
            Log.Warning( "[Simple Delivery] Roupa do NPC indisponível: " + path + " | " + ex.Message );
        }
    }

    private void AddPointInteraction( GameObject point, string name, Vector3 center, Vector3 size, float signHeight, Color tint )
    {
        point.Tags.Add( PointTag );
        var collider = point.Components.Create<BoxCollider>();
        collider.Center = center;
        collider.Scale = size;
        collider.Static = true;
        var sign = Scene.CreateObject( false );
        sign.Parent = point;
        sign.LocalPosition = Vector3.Up * signHeight;
        var label = sign.Components.Create<TextRenderer>();
        label.Text = name;
        label.FontSize = 32f;
        label.Scale = 0.14f;
        label.Billboard = TextRenderer.BillboardMode.Always;
        label.Color = tint;
        sign.Enabled = true;
    }

    private static void SpawnOnNetwork( GameObject obj )
    {
        obj.Enabled = true;
        if ( !obj.NetworkSpawn( new NetworkSpawnOptions { OwnerTransfer = OwnerTransfer.Fixed } ) )
            throw new Exception( "Falha de replicação de " + obj.Name );
    }

    private GameObject SpawnDepot( string name, Vector3 position )
    {
        const float width = 36f;
        var tint = new Color( 0.45f, 0.82f, 0.63f );
        GameObject box = null;
        try
        {
            var model = Model.Load( CrateModel );
            if ( model == null || model.IsError ) model = Model.Load( FallbackModel );
            if ( model == null || model.IsError ) throw new Exception( "Modelo de caixa indisponível." );
            box = Scene.CreateObject( false );
            box.Name = name;
            box.WorldPosition = position + Vector3.Up * 19f;
            AddCrateVisual( box, model, width, tint );

            AddPointInteraction( box, name, Vector3.Zero, new Vector3( width, width, width ), 30f, tint );
            SpawnOnNetwork( box );
            return box;
        }
        catch ( Exception ex )
        {
            if ( box != null && box.IsValid() ) box.Destroy();
            Log.Warning( "[Simple Delivery] " + ex.Message );
            return null;
        }
    }

    private void AddCrateVisual( GameObject box, Model model, float width, Color tint )
    {
        var bounds = model.Bounds;
        var size = bounds.Size;
        var max = MathF.Max( size.x, MathF.Max( size.y, size.z ) );
        if ( max <= 0f ) throw new Exception( "Modelo sem dimensões válidas." );
        var scale = width / max;
        var visual = Scene.CreateObject( false );
        visual.Parent = box;
        visual.LocalScale = Vector3.One * scale;
        visual.LocalPosition = -bounds.Center * scale;
        var renderer = visual.Components.Create<ModelRenderer>();
        renderer.Model = model;
        renderer.Tint = tint;
        visual.Enabled = true;
    }

    protected override void OnDestroy()
    {
        if ( Networking.IsHost )
        {
            FlushProgress();
            ClearMap();
        }
        if ( payments != null ) payments.Clear();
        var localHud = hud;
        hud = null;
        if ( localHud != null && localHud.IsValid() ) localHud.Destroy();
    }
}

public sealed class SimpleDeliveryCompassCard
{
    public Panel Container;
    public Label Title;
    public Label Direction;
}

public sealed class SimpleDeliveryHud : PanelComponent
{
    private const float MetersPerUnit = 0.0254f;
    private const float MinimumHeightHintMeters = 2.5f;
    public SimpleDeliverySystem Source { get; set; }
    private Panel compass;
    private Panel interactionHint;
    private const string BackpackIconData = "data:image/png;base64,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";
    private Texture backpackIcon;
    private float nextBackpackIconCheck;
    private bool backpackIconFailed;
    private Dxura.RP.Game.UI.InputHint interactionKey;
    private Label interactionText;
    private readonly List<SimpleDeliveryCompassCard> compassCards = new List<SimpleDeliveryCompassCard>();
    private readonly List<SimpleDeliveryPointData> nearbyDepots = new List<SimpleDeliveryPointData>();
    private readonly List<TextRenderer> markers = new List<TextRenderer>();
    private readonly Dictionary<Guid, int> routesPerDestination = new Dictionary<Guid, int>();
    private SimpleDeliveryCargoInventory inventory, compactInventory;
    private ScreenPanel inventoryScreen;
    private SimpleDeliveryRoutePicker routePicker;
    private readonly string[] arrows = new string[] { "↑", "↗", "→", "↘", "↓", "↙", "←", "↖" };

    public void ToggleCargoInventory()
    {
        if ( inventoryScreen == null || !inventoryScreen.IsValid() )
        {
            var overlay = Scene.CreateObject( true );
            overlay.Name = "Simple Delivery | Backpack";
            overlay.Parent = GameObject;
            overlay.NetworkMode = NetworkMode.Never;
            inventoryScreen = overlay.AddComponent<ScreenPanel>();
            inventoryScreen.ZIndex = 70;
        }
        var root = inventoryScreen.GetPanel();
        if ( root == null || !root.IsValid() ) return;
        if ( inventory == null || !inventory.IsValid() ) inventory = root.AddChild<SimpleDeliveryCargoInventory>();
        inventory.Source = Source;
        inventory.Screen = inventoryScreen;
        inventory.Toggle();
        if ( compactInventory != null ) compactInventory.Suppress = inventory.IsOpen;
    }

    protected override void OnTreeFirstBuilt()
    {
        // Workshop clients already receive this script, so the HUD can style itself from it.
        compass = Panel.AddChild<Panel>();
        compass.Style.Set( "position", "absolute" );
        compass.Style.Set( "top", "14%" );
        compass.Style.Set( "left", "0px" );
        compass.Style.Set( "right", "0px" );
        compass.Style.Set( "justify-content", "center" );
        compass.Style.Set( "flex-wrap", "wrap" );
        compass.Style.Set( "gap", "5px" );
        compass.Style.Set( "pointer-events", "none" );

        interactionHint = Panel.AddChild<Panel>();
        interactionHint.Style.Set( "position", "absolute" );
        interactionHint.Style.Set( "top", "54%" );
        interactionHint.Style.Set( "left", "0px" );
        interactionHint.Style.Set( "right", "0px" );
        interactionHint.Style.Set( "justify-content", "center" );
        interactionHint.Style.Set( "pointer-events", "none" );
        interactionHint.Style.Set( "display", "none" );
        var badge = interactionHint.AddChild<Panel>();
        badge.Style.Set( "align-items", "center" );
        badge.Style.Set( "gap", "6px" );
        badge.Style.Set( "padding", "3px 8px" );
        badge.Style.Set( "border-radius", "4px" );
        badge.Style.Set( "background-color", "#0a0b0eaa" );
        interactionKey = badge.AddChild<Dxura.RP.Game.UI.InputHint>();
        interactionKey.KeyboardKey = "E";
        interactionKey.Animate = false;
        interactionKey.Style.Set( "width", "20px" );
        interactionKey.Style.Set( "height", "20px" );
        interactionText = badge.AddChild<Label>();
        interactionText.Style.Set( "color", "#f5fbfa" );
        interactionText.Style.Set( "font-size", "14px" );
        compactInventory = Panel.AddChild<SimpleDeliveryCargoInventory>();
        compactInventory.Compact = true;
        compactInventory.Style.Set( "display", "none" );
        routePicker = Panel.AddChild<SimpleDeliveryRoutePicker>();
        routePicker.Close();
    }

    private SimpleDeliveryCompassCard AddCompassCard()
    {
        var card = compass.AddChild<Panel>();
        card.Style.Set( "flex-direction", "column" );
        card.Style.Set( "align-items", "center" );
        card.Style.Set( "gap", "4px" );
        card.Style.Set( "padding", "10px 18px" );
        card.Style.Set( "border-radius", "6px" );
        card.Style.Set( "background-color", "#122827ee" );
        card.Style.Set( "pointer-events", "none" );
        card.Style.Set( "font-family", "Inter" );
        card.Style.Set( "font-weight", "700" );

        var title = card.AddChild<Label>();
        title.Style.Set( "color", "#f5fbfa" );
        title.Style.Set( "font-size", "17px" );
        var direction = card.AddChild<Label>();
        direction.Style.Set( "font-family", "Inter" );
        direction.Style.Set( "font-weight", "700" );
        direction.Style.Set( "font-size", "14px" );
        direction.Style.Set( "color", "#88e8c6" );
        return new SimpleDeliveryCompassCard { Container = card, Title = title, Direction = direction };
    }

    private void ShowCompassCard( int index, string title, string direction )
    {
        if ( index == compassCards.Count ) compassCards.Add( AddCompassCard() );
        var card = compassCards[index];
        card.Title.Text = title;
        card.Direction.Text = direction;
        card.Container.Style.Set( "display", "flex" );
    }

    private void HideCompassCardsFrom( int index )
    {
        for ( var i = index; i < compassCards.Count; i++ ) compassCards[i].Container.Style.Set( "display", "none" );
    }

    private void HideMarkersFrom( int index )
    {
        for ( var i = index; i < markers.Count; i++ )
            if ( markers[i] != null && markers[i].IsValid() ) markers[i].GameObject.Enabled = false;
    }

    private void ShowMarker( int index, Vector3 destination, float distance )
    {
        if ( index == markers.Count ) markers.Add( null );
        var markerText = markers[index];
        if ( markerText == null || !markerText.IsValid() )
        {
            var marker = Scene.CreateObject( false );
            marker.Name = "Simple Delivery | Marcador do destino";
            marker.Parent = GameObject;
            marker.NetworkMode = NetworkMode.Never;
            markerText = marker.Components.Create<TextRenderer>();
            markerText.Text = SimpleDeliveryText.Get( "hud.marker", "▼ Entrega" );
            markerText.FontSize = 36f;
            markerText.Billboard = TextRenderer.BillboardMode.Always;
            markerText.Color = new Color( 1f, 0.81f, 0.37f );
            markers[index] = markerText;
        }
        markerText.GameObject.WorldPosition = destination + Vector3.Up * 112f;
        markerText.Scale = Math.Clamp( distance / 1400f, 0.18f, 2f );
        markerText.GameObject.Enabled = true;
    }

    protected override void OnUpdate()
    {
        if ( compass == null ) return;
        routePicker.Source = Source;
        compactInventory.Source = Source;
        compactInventory.Suppress = inventory != null && inventory.IsOpen;
        var player = Player.Local;
        if ( Source == null || !Source.IsValid() || !Source.IsConfigured || player == null || !player.IsValid() || !player.IsConnected || player.IsDead )
        {
            interactionHint.Style.Set( "display", "none" );
            HideCompassCardsFrom( 0 );
            HideMarkersFrom( 0 );
            return;
        }

        TryRefreshEquipmentIcon( player );
        var state = Source.ReadActiveRoutes( player.SteamId );
        interactionHint.Style.Set( "display", UpdateInteractionHint( player, state.Routes ) ? "flex" : "none" );
        if ( !Source.IsCourier( player ) )
        {
            HideCompassCardsFrom( 0 );
            HideMarkersFrom( 0 );
            return;
        }
        var camera = Scene.Camera;
        var forward = camera != null && camera.IsValid() ? camera.WorldRotation.Forward : player.AimRay.Forward;
        if ( state.Routes.Count == 0 )
        {
            HideMarkersFrom( 0 );
            UpdateDepotCards( player, forward );
            return;
        }
        UpdateRouteCards( state.Routes, player.WorldPosition, forward );
    }

    private void UpdateRouteCards( List<SimpleDeliveryActiveRoute> routes, Vector3 position, Vector3 forward )
    {
        routesPerDestination.Clear();
        foreach ( var route in routes )
        {
            routesPerDestination.TryGetValue( route.DestinationId, out var count );
            routesPerDestination[route.DestinationId] = count + 1;
        }
        var index = 0;
        foreach ( var route in routes )
        {
            if ( !routesPerDestination.TryGetValue( route.DestinationId, out var count ) ) continue;
            routesPerDestination.Remove( route.DestinationId );
            var delta = route.Position - position;
            var title = count > 1 ? route.Name + " ×" + count : route.Name;
            ShowCompassCard( index, title, FormatDirection( delta, forward ) );
            ShowMarker( index, route.Position, delta.Length );
            index++;
        }
        HideCompassCardsFrom( index );
        HideMarkersFrom( index );
    }

    private void TryRefreshEquipmentIcon( Player player )
    {
        if ( backpackIconFailed ) return;
        try
        {
            RefreshEquipmentIcon( player );
        }
        catch ( Exception ex )
        {
            backpackIconFailed = true;
            Log.Warning( "[Simple Delivery] Falha ao aplicar o ícone da Backpack: " + ex.Message );
        }
    }

    private void RefreshEquipmentIcon( Player player )
    {
        if ( Time.Now < nextBackpackIconCheck ) return;
        nextBackpackIconCheck = Time.Now + 0.25f;
        if ( !Source.HasCargoBag( player ) ) return;
        foreach ( var nativeHud in Scene.GetAllComponents<Dxura.RP.Game.UI.HUD>() )
        {
            if ( !nativeHud.IsValid() || nativeHud.Panel == null || !nativeHud.Panel.IsValid() ) continue;
            EquipmentRow backpackRow = null;
            foreach ( var panel in nativeHud.Panel.Descendants )
            {
                var row = panel as EquipmentRow;
                if ( row == null || !row.IsValid() ) continue;
                var equipment = row.Equipment;
                if ( equipment == null || !equipment.IsValid() || equipment.Owner != player ||
                    !SimpleDeliverySystem.IsCargoBagResource( equipment.Resource ) ) continue;
                backpackRow = row;
                break;
            }
            if ( backpackRow != null ) ApplyEquipmentIcon( backpackRow );
        }
    }

    private static Panel FindIconChild( Panel parent, string cssClass )
    {
        foreach ( var child in parent.Children )
            if ( child.IsValid() && child.HasClass( cssClass ) ) return child;
        return null;
    }

    private void ApplyEquipmentIcon( EquipmentRow row )
    {
        var column = FindIconChild( row, "column" );
        if ( column == null )
        {
            column = FindIconChild( row, "row" );
            if ( column == null ) return;
            column.RemoveClass( "row" );
            column.AddClass( "column" );
        }
        if ( backpackIcon == null ) backpackIcon = Texture.Load( BackpackIconData );
        if ( backpackIcon == null || backpackIcon.IsError ) return;

        var icon = FindIconChild( column, "icon" );
        if ( icon == null )
        {
            icon = column.AddChild<Panel>();
            icon.AddClass( "icon" );
            column.SetChildIndex( icon, 0 );
        }
        var image = FindIconChild( icon, "image" );
        if ( image == null )
        {
            image = icon.AddChild<Panel>();
            image.AddClass( "image" );
        }
        if ( image.Style.BackgroundImage != backpackIcon ) image.Style.SetBackgroundImage( backpackIcon );
    }

    private bool UpdateInteractionHint( Player player, List<SimpleDeliveryActiveRoute> active )
    {
        if ( player.InVehicle || player.IsTyping || Input.MouseCursorVisible || (routePicker != null && routePicker.IsOpen) ) return false;
        var aimed = Source.LookAtDeliveryObject( player );
        if ( aimed == null ) return false;
        var crate = aimed.Components.Get<SimpleDeliveryDroppedCargo>();
        if ( crate != null && crate.IsValid() && crate.RecoveryOwner == player.SteamId )
        {
            var ready = Source.HasCargoBagEquipped( player );
            interactionKey.Style.Set( "display", ready ? "flex" : "none" );
            interactionText.Text = ready ? SimpleDeliveryText.Get( "cargo.recover", "Recuperar caixa" )
                : SimpleDeliveryText.Get( "cargo.recovery-equip", "Equipe a Backpack para recuperar a caixa." );
            return true;
        }
        if ( !Source.PointSettings.TryGetValue( aimed.Id, out var snapshot ) ) return false;
        var point = Json.Deserialize<SimpleDeliveryPointData>( snapshot );
        if ( point == null || point.Disabled ) return false;
        if ( point.IsBuyer )
        {
            interactionKey.Style.Set( "display", "flex" );
            interactionText.Text = SimpleDeliveryText.Get( "buyer.interact", "Negociar mercadorias" );
            return true;
        }
        if ( point.IsDepot )
        {
            if ( !Source.CanUseDepot( player, point ) )
            {
                interactionKey.Style.Set( "display", "none" );
                interactionText.Text = DepotAccessHint( point );
                return true;
            }
        }
        else
        {
            var isDestination = false;
            foreach ( var route in active )
            {
                if ( route.DestinationId != aimed.Id ) continue;
                isDestination = true;
                break;
            }
            if ( !isDestination ) return false;
        }

        var equipped = Source.HasCargoBagEquipped( player );
        interactionKey.Style.Set( "display", equipped ? "flex" : "none" );
        interactionText.Text = !equipped
            ? SimpleDeliveryText.Get( "hud.equip-bag", "Equipe a Backpack" )
            : point.IsDepot
                ? SimpleDeliveryText.Get( "hud.choose-route", "Escolher rota" )
                : SimpleDeliveryText.Get( "hud.deliver-cargo", "Entregar carga" );
        return true;
    }

    private static string DepotAccessHint( SimpleDeliveryPointData depot )
    {
        if ( depot.AccessMode == "emprego" )
        {
            var job = GameModeJobs.FindByReference( depot.AccessId );
            if ( job != null ) return string.Format( SimpleDeliveryText.Get( "hud.depot-requires-job", "Vire {0} para obter a carga" ), LabelResolver.ResolveText( job.Name ) );
        }
        if ( depot.AccessMode == "grupo" )
        {
            var group = GameModeJobs.FindGroupByReference( depot.AccessId );
            if ( group != null ) return string.Format( SimpleDeliveryText.Get( "hud.depot-requires-group", "Entre no grupo {0} para obter a carga" ), LabelResolver.ResolveText( group.Name ) );
        }
        return SimpleDeliveryText.Get( "hud.depot-restricted", "Este depósito está indisponível" );
    }

    private string FormatDirection( Vector3 delta, Vector3 forward )
    {
        var bearing = MathF.Atan2( forward.y, forward.x ) - MathF.Atan2( delta.y, delta.x );
        var index = ((int)MathF.Round( bearing * 4f / MathF.PI ) + 8) % 8;
        var meters = (int)MathF.Round( delta.Length * MetersPerUnit );
        var directionText = arrows[index] + "  " + meters + " m";
        var heightMeters = delta.z * MetersPerUnit;
        if ( MathF.Abs( heightMeters ) < MinimumHeightHintMeters ) return directionText;

        var height = (int)MathF.Round( MathF.Abs( heightMeters ), MidpointRounding.AwayFromZero );
        var hint = heightMeters > 0f
            ? SimpleDeliveryText.Get( "hud.above", "↑ {0} m acima" )
            : SimpleDeliveryText.Get( "hud.below", "↓ {0} m abaixo" );
        return directionText + "  ·  " + string.Format( hint, height );
    }

    private void UpdateDepotCards( Player player, Vector3 forward )
    {
        nearbyDepots.Clear();
        var position = player.WorldPosition;
        foreach ( var depot in Source.GetDepots() )
        {
            if ( !Source.CanUseDepot( player, depot ) ) continue;
            var distance = depot.Position.Distance( position );
            var index = nearbyDepots.Count;
            while ( index > 0 && nearbyDepots[index - 1].Position.Distance( position ) > distance ) index--;
            nearbyDepots.Insert( index, depot );
        }
        for ( var i = 0; i < nearbyDepots.Count; i++ )
        {
            var depot = nearbyDepots[i];
            var name = depot.Name == "Depósito" ? SimpleDeliveryText.Get( "hud.depot", "Depósito" ) : depot.Name;
            ShowCompassCard( i, name, FormatDirection( depot.Position - position, forward ) );
        }
        HideCompassCardsFrom( nearbyDepots.Count );
    }
}

public sealed class SimpleDeliveryRouteChoice
{
    public Guid Id;
    public string Snapshot;
    public SimpleDeliveryPointData Data;
    public float Distance;
    public bool InProgress;
    public bool LockedByLevel;
    public uint Reward;
    public int ExperienceReward;
}

public sealed class SimpleDeliveryRoutePicker : Panel
{
    private const int PageSize = 5;
    public SimpleDeliverySystem Source { get; set; }
    public bool IsOpen => open;
    private bool open;
    private readonly List<SimpleDeliveryRouteChoice> choices = new List<SimpleDeliveryRouteChoice>();
    private string lastRequest;
    private Guid depotObjectId;
    private string activeDepotSnapshot;
    private Vector3 activeDepotPosition;
    private int page;
    private int usedSlots, bagCapacity, experience;
    private string shownProgressionSettings;
    private SimpleDeliveryRouteState openedWith;
    private Panel rows, pagination, preview, previewSlots;
    private Label heading, progressLabel, pageLabel, feedback;
    private Label previewName, previewDetails, previewCapacity;
    private SimpleDeliveryRouteChoice selected;

    public override void Tick()
    {
        base.Tick();
        var player = Player.Local;
        if ( Source == null || !Source.IsValid() || player == null || !player.IsValid() ||
            !Source.RoutePickerRequests.TryGetValue( player.SteamId, out var request ) )
        {
            if ( IsOpen ) Close();
            return;
        }

        var requested = request != lastRequest;
        if ( requested )
        {
            lastRequest = request;
            var parts = request.Split( '/' );
            if ( parts.Length != 2 || !Guid.TryParse( parts[0], out depotObjectId ) ) return;
        }
        if ( !requested && !IsOpen ) return;
        if ( !Source.HasCargoBagEquipped( player ) ||
            !Source.PointSettings.TryGetValue( depotObjectId, out var snapshot ) )
        {
            Close();
            return;
        }
        var state = Source.ReadActiveRoutes( player.SteamId );
        if ( requested )
        {
            Close();
            Open( snapshot, player, state );
        }
        else if ( snapshot != activeDepotSnapshot || player.WorldPosition.Distance( activeDepotPosition ) > 145f ) Close();
        else if ( Input.EscapePressed )
        {
            if ( selected == null ) Close();
            else BackToRoutes();
        }
        else if ( state != openedWith || bagCapacity != Source.CapacityForTier( Source.GetBagTier( player.SteamId ) ) ||
            experience != Source.ExperienceFor( player.SteamId ) || shownProgressionSettings != Source.ProgressionSettings ) Open( snapshot, player, state );
    }

    private void Build()
    {
        Style.Set( "position", "absolute" );
        Style.Set( "width", "100%" );
        Style.Set( "height", "100%" );
        Style.Set( "top", "0px" );
        Style.Set( "left", "0px" );
        Style.Set( "background-color", "#09080eae" );
        Style.Set( "justify-content", "center" );
        Style.Set( "align-items", "center" );
        Style.Set( "pointer-events", "all" );
        Style.Set( "font-family", "Poppins" );
        Style.Set( "color", "#eae9f2" );

        var card = SimpleDeliveryEditor.AddColumn( this, "#191919" );
        card.Style.Set( "width", "560px" );
        card.Style.Set( "max-width", "94%" );
        card.Style.Set( "padding", "20px" );
        card.Style.Set( "gap", "10px" );
        var header = card.AddChild<Panel>();
        header.Style.Set( "justify-content", "space-between" );
        header.Style.Set( "align-items", "center" );
        SimpleDeliveryEditor.AddLabel( header, SimpleDeliveryText.Get( "picker.title", "Escolher rota" ), 24 );
        SimpleDeliveryEditor.AddButton( header, "×", Close );
        heading = SimpleDeliveryEditor.AddLabel( card, "", 14 );
        progressLabel = SimpleDeliveryEditor.AddLabel( card, "", 13 );
        progressLabel.Style.Set( "color", "#b9a9ef" );
        rows = card.AddChild<Panel>();
        rows.Style.Set( "flex-direction", "column" );
        rows.Style.Set( "gap", "6px" );
        pagination = card.AddChild<Panel>();
        pagination.Style.Set( "justify-content", "center" );
        pagination.Style.Set( "align-items", "center" );
        pagination.Style.Set( "gap", "8px" );
        SimpleDeliveryEditor.AddButton( pagination, "‹", PreviousPage );
        pageLabel = SimpleDeliveryEditor.AddLabel( pagination, "", 13 );
        SimpleDeliveryEditor.AddButton( pagination, "›", NextPage );
        preview = SimpleDeliveryEditor.AddColumn( card, "#111111" );
        previewName = SimpleDeliveryEditor.AddLabel( preview, "", 18 );
        previewDetails = SimpleDeliveryEditor.AddLabel( preview, "", 13 );
        previewDetails.Style.Set( "color", "#b9a9ef" );
        var cargoHeader = preview.AddChild<Panel>();
        cargoHeader.Style.Set( "justify-content", "space-between" );
        SimpleDeliveryEditor.AddLabel( cargoHeader, SimpleDeliveryText.Get( "cargo.title", "Carga de entrega" ), 14 );
        previewCapacity = SimpleDeliveryEditor.AddLabel( cargoHeader, "", 13 );
        previewSlots = SimpleDeliveryCargoSlots.AddGrid( preview );
        var actions = preview.AddChild<Panel>();
        actions.Style.Set( "justify-content", "space-between" );
        actions.Style.Set( "gap", "8px" );
        SimpleDeliveryEditor.AddButton( actions, SimpleDeliveryText.Get( "picker.back", "Voltar às rotas" ), BackToRoutes );
        SimpleDeliveryEditor.AddButton( actions, SimpleDeliveryText.Get( "picker.select", "Coletar" ), ConfirmSelection ).Style.Set( "background-color", "#8070bd" );
        feedback = SimpleDeliveryEditor.AddLabel( card, "", 13 );
        feedback.Style.Set( "color", "#f0b7a2" );
    }

    private void Open( string snapshot, Player player, SimpleDeliveryRouteState state )
    {
        var depot = Json.Deserialize<SimpleDeliveryPointData>( snapshot );
        if ( depot == null || !depot.IsDepot || !Source.CanUseDepot( player, depot ) ||
            player.WorldPosition.Distance( depot.Position ) > 145f )
        {
            Close();
            return;
        }
        activeDepotSnapshot = snapshot;
        activeDepotPosition = depot.Position;
        openedWith = state;
        usedSlots = state.UsedSlots;
        bagCapacity = Source.CapacityForTier( Source.GetBagTier( player.SteamId ) );
        if ( rows == null ) Build();
        var depotName = depot.Name == "Depósito" ? SimpleDeliveryText.Get( "hud.depot", "Depósito" ) : depot.Name;
        heading.Text = depotName + "  ·  " + string.Format( SimpleDeliveryText.Get( "picker.free-slots", "{0} espaço(s) livre(s) na bolsa" ), Math.Max( 0, bagCapacity - usedSlots ) );
        experience = Source.ExperienceFor( player.SteamId );
        shownProgressionSettings = Source.ProgressionSettings;
        progressLabel.Text = Source.FormatProgress( experience );
        feedback.Text = "";
        page = 0;
        choices.Clear();
        var activeDestinations = new Dictionary<Guid, SimpleDeliveryActiveRoute>();
        foreach ( var route in state.Routes ) activeDestinations[route.DestinationId] = route;
        foreach ( var pair in Source.PointSettings )
        {
            var route = Json.Deserialize<SimpleDeliveryPointData>( pair.Value );
            if ( route == null || route.IsDepot || route.IsBuyer || route.DepotId != depot.DepotId ) continue;
            var inProgress = activeDestinations.TryGetValue( pair.Key, out var active );
            var locked = !inProgress && !Source.MeetsRequiredLevel( route, experience );
            var capacity = locked ? int.MaxValue : bagCapacity - usedSlots;
            if ( !inProgress && !SimpleDeliverySystem.CanSelectRoute( route, depot, Source.MinimumDistance, capacity ) ) continue;
            var distance = route.Position.Distance( depot.Position );
            var index = choices.Count;
            while ( index > 0 && choices[index - 1].Distance > distance ) index--;
            choices.Insert( index, new SimpleDeliveryRouteChoice
            {
                Id = pair.Key, Snapshot = pair.Value, Data = route, Distance = distance,
                InProgress = inProgress, LockedByLevel = locked,
                Reward = inProgress ? active.Reward : Source.RewardWithLevel( route, experience ),
                ExperienceReward = inProgress ? active.ExperienceReward : route.ExperienceReward
            } );
        }
        BackToRoutes();
        Style.Set( "display", "flex" );
        open = true;
    }

    private void PreviousPage()
    {
        if ( page == 0 ) return;
        page--;
        RefreshPage();
    }

    private void NextPage()
    {
        if ( (page + 1) * PageSize >= choices.Count ) return;
        page++;
        RefreshPage();
    }

    private void RefreshPage()
    {
        rows.DeleteChildren( true );
        var pages = (choices.Count + PageSize - 1) / PageSize;
        pagination.Style.Set( "display", pages > 1 ? "flex" : "none" );
        pageLabel.Text = (page + 1) + " / " + pages;
        if ( choices.Count == 0 )
            SimpleDeliveryEditor.AddLabel( rows, SimpleDeliveryText.Get( "picker.no-routes", "Nenhuma rota disponível para sua bolsa neste depósito." ), 14 );
        var end = Math.Min( (page + 1) * PageSize, choices.Count );
        for ( var i = page * PageSize; i < end; i++ ) AddRouteRow( choices[i] );
    }

    private void AddRouteRow( SimpleDeliveryRouteChoice choice )
    {
        var route = choice.Data;
        var row = rows.AddChild<Panel>();
        row.Style.Set( "background-color", choice.InProgress || choice.LockedByLevel ? "#29292c" : "#25242a" );
        row.Style.Set( "border-radius", "6px" );
        row.Style.Set( "padding", "6px 8px" );
        row.Style.Set( "justify-content", "space-between" );
        row.Style.Set( "align-items", "center" );
        row.Style.Set( "gap", "8px" );
        var identity = row.AddChild<Panel>();
        identity.Style.Set( "align-items", "center" );
        identity.Style.Set( "gap", "8px" );
        identity.Style.Set( "flex-shrink", "1" );
        var portrait = identity.AddChild<SimpleDeliveryTurntable>();
        portrait.Style.Set( "width", "44px" );
        portrait.Style.Set( "height", "44px" );
        portrait.Style.Set( "flex-shrink", "0" );
        portrait.Style.Set( "background-color", "#16151a" );
        portrait.Style.Set( "border-radius", "6px" );
        portrait.Style.Set( "overflow", "hidden" );
        portrait.Style.Set( "pointer-events", "none" );
        portrait.ShowPortrait( route.Outfit, route.Face );
        var details = identity.AddChild<Panel>();
        details.Style.Set( "flex-direction", "column" );
        details.Style.Set( "flex-shrink", "1" );
        SimpleDeliveryEditor.AddLabel( details, route.Name, 16 );
        SimpleDeliveryEditor.AddLabel( details, RouteDetails( choice ), 13 ).Style.Set( "color", choice.InProgress ? "#a4a4a8" : "#b9a9ef" );
        if ( !choice.LockedByLevel && route.RequiredLevel > 1 )
            SimpleDeliveryEditor.AddLabel( details, SimpleDeliverySystem.LevelRequirement( route.RequiredLevel ), 12 );
        if ( choice.InProgress )
        {
            identity.Style.Set( "opacity", "0.65" );
            SimpleDeliveryEditor.AddLabel( row, SimpleDeliveryText.Get( "picker.in-progress", "Em andamento" ), 12 ).Style.Set( "color", "#c6c6cc" );
        }
        else if ( choice.LockedByLevel )
        {
            identity.Style.Set( "opacity", "0.65" );
            SimpleDeliveryEditor.AddLabel( row, SimpleDeliverySystem.LevelRequirement( route.RequiredLevel ), 12 ).Style.Set( "color", "#e6be8a" );
        }
        else SimpleDeliveryEditor.AddButton( row, SimpleDeliveryText.Get( "picker.view-cargo", "Ver carga" ), () => PreviewCargo( choice ) );
    }

    private static string RouteDetails( SimpleDeliveryRouteChoice choice )
    {
        var distance = (int)MathF.Round( choice.Distance * 0.0254f );
        return string.Format( SimpleDeliveryText.Get( "picker.route-details", "{0} m em linha reta · ${1} · Perigo: {2}" ),
            distance, choice.Reward, SimpleDeliverySystem.DangerName( choice.Data.Danger ) ) +
            " · " + choice.ExperienceReward + " XP";
    }

    private void PreviewCargo( SimpleDeliveryRouteChoice choice )
    {
        if ( choice.InProgress || choice.LockedByLevel ) return;
        selected = choice;
        previewName.Text = choice.Data.Name;
        previewDetails.Text = RouteDetails( choice );
        var cargo = SimpleDeliverySystem.BuildRouteCargo( choice.Data );
        previewCapacity.Text = string.Format( SimpleDeliveryText.Get( "picker.capacity-after", "Após coletar: {0}/{1}" ), usedSlots + SimpleDeliverySystem.CargoUnits( cargo ), bagCapacity );
        SimpleDeliveryCargoSlots.Render( previewSlots, cargo );
        feedback.Text = "";
        rows.DeleteChildren( true );
        rows.Style.Set( "display", "none" );
        pagination.Style.Set( "display", "none" );
        preview.Style.Set( "display", "flex" );
    }

    private void BackToRoutes()
    {
        selected = null;
        feedback.Text = "";
        preview.Style.Set( "display", "none" );
        rows.Style.Set( "display", "flex" );
        RefreshPage();
    }

    private void ConfirmSelection()
    {
        if ( !IsOpen || selected == null ) return;
        foreach ( var chat in Source.Scene.GetAllComponents<Dxura.RP.Game.Chat>() )
        {
            if ( !chat.IsValid() ) continue;
            chat.ExecuteCommandHost( SimpleDeliveryCommand.Name, new string[] { "take", lastRequest, selected.Id.ToString(), selected.Snapshot } );
            Close();
            return;
        }
        feedback.Text = SimpleDeliveryText.Get( "editor.chat-unavailable", "Chat do DXRP indisponível." );
    }

    public void Close()
    {
        open = false;
        selected = null;
        openedWith = null;
        DeleteChildren( true );
        rows = null;
        Style.Set( "display", "none" );
    }
}

public sealed class SimpleDeliveryFace : Component
{
    [Property] public int Preset { get; set; }

    protected override void OnStart()
    {
        var body = Components.Get<SkinnedModelRenderer>();
        if ( body == null || !body.IsValid() ) return;
        try
        {
            if ( Preset == 1 )
            {
                body.Morphs.Set( "lipcornerpullerL", 0.65f );
                body.Morphs.Set( "lipcornerpullerR", 0.65f );
            }
            if ( Preset == 2 )
            {
                body.Morphs.Set( "browlowererL", 0.55f );
                body.Morphs.Set( "browlowererR", 0.55f );
            }
        }
        catch ( Exception ex )
        {
            Log.Warning( "[Simple Delivery] Expressão do NPC indisponível: " + ex.Message );
        }
    }
}

public sealed class SimpleDeliveryEditor : PanelComponent
{
    public SimpleDeliverySystem Source { get; set; }
    private Panel hint, overlay, details, appearance, previewHost, routes, depotAccess;
    private Label heading, routeLabel, routeDetails, feedback;
    private Label jobLabel, groupLabel;
    private Button detailsTab, accessTab, routesTab, appearanceTab, activeButton, outfitButton, faceButton, routeLinkButton, dangerButton;
    private SimpleDeliveryTurntable preview;
    private TextEntry nameInput, rewardInput, cargoInput, buyPricesInput, requiredLevelInput, experienceInput;
    private Panel progressionFields;
    private Panel buyerPrices;
    private GameObject target;
    private SimpleDeliveryPointData data;
    private string snapshot, routeSnapshot;
    private string defaultCargoText, initialCargoText, initialRewardText;
    private bool active;
    private bool savingRoute;
    private bool routeLinked;
    private float saveStarted;
    private int outfit, face, routeIndex, danger;
    private int jobIndex, groupIndex;
    private readonly List<Guid> routeIds = new List<Guid>();
    private readonly List<string> jobNames = new List<string>();
    private readonly List<string> jobIds = new List<string>();
    private readonly List<string> groupNames = new List<string>();
    private readonly List<string> groupIds = new List<string>();
    private readonly string[] outfitNames = new string[] { SimpleDeliveryText.Get( "outfit.casual", "Casual" ), SimpleDeliveryText.Get( "outfit.sports", "Esportivo" ), SimpleDeliveryText.Get( "outfit.urban", "Urbano" ) };
    private readonly string[] faceNames = new string[] { SimpleDeliveryText.Get( "face.neutral", "Neutro" ), SimpleDeliveryText.Get( "face.smile", "Sorriso" ), SimpleDeliveryText.Get( "face.serious", "Sério" ) };

    protected override void OnTreeFirstBuilt()
    {
        Panel.Style.Set( "font-family", "Poppins" );
        Panel.Style.Set( "color", "#eae9f2" );
        Panel.Style.Set( "pointer-events", "none" );
        hint = Panel.AddChild<Panel>();
        hint.Style.Set( "position", "absolute" );
        hint.Style.Set( "bottom", "57%" );
        hint.Style.Set( "left", "0px" );
        hint.Style.Set( "right", "0px" );
        hint.Style.Set( "justify-content", "center" );
        hint.Style.Set( "display", "none" );
        var hintBadge = hint.AddChild<Panel>();
        hintBadge.Style.Set( "align-items", "center" );
        hintBadge.Style.Set( "gap", "6px" );
        hintBadge.Style.Set( "background-color", "#0a0b0eaa" );
        hintBadge.Style.Set( "padding", "3px 8px" );
        var key = hintBadge.AddChild<Dxura.RP.Game.UI.InputHint>();
        key.KeyboardKey = "R";
        key.Animate = false;
        key.Style.Set( "width", "20px" );
        key.Style.Set( "height", "20px" );
        AddLabel( hintBadge, SimpleDeliveryText.Get( "editor.manage", "Configurar ponto" ), 12 );

        overlay = Panel.AddChild<Panel>();
        overlay.Style.Set( "position", "absolute" );
        overlay.Style.Set( "width", "100%" );
        overlay.Style.Set( "height", "100%" );
        overlay.Style.Set( "background-color", "#09080eae" );
        overlay.Style.Set( "justify-content", "center" );
        overlay.Style.Set( "align-items", "center" );
        overlay.Style.Set( "pointer-events", "all" );
        overlay.Style.Set( "display", "none" );

        var card = AddColumn( overlay, "#191919" );
        card.Style.Set( "width", "610px" );
        card.Style.Set( "max-width", "94%" );
        card.Style.Set( "padding", "22px" );
        card.Style.Set( "gap", "14px" );
        var header = card.AddChild<Panel>();
        header.Style.Set( "justify-content", "space-between" );
        header.Style.Set( "align-items", "center" );
        heading = AddLabel( header, "", 24 );
        AddButton( header, "×", Close );
        var tabs = card.AddChild<Panel>();
        tabs.Style.Set( "gap", "8px" );
        detailsTab = AddButton( tabs, SimpleDeliveryText.Get( "editor.tab-details", "Detalhes" ), ShowDetails );
        accessTab = AddButton( tabs, SimpleDeliveryText.Get( "editor.tab-access", "Acesso" ), ShowAccess );
        routesTab = AddButton( tabs, SimpleDeliveryText.Get( "editor.tab-routes", "Rotas" ), ShowRoutes );
        appearanceTab = AddButton( tabs, SimpleDeliveryText.Get( "editor.tab-appearance", "Aparência" ), ShowAppearance );

        details = AddColumn( card, "#111111" );
        var nameTile = details;
        AddLabel( nameTile, SimpleDeliveryText.Get( "editor.name", "Nome" ), 13 );
        nameInput = AddEntry( nameTile, 40, SimpleDeliveryText.Get( "editor.name-placeholder", "Nome do ponto" ) );
        activeButton = AddButton( details, "", ToggleActive );
        buyerPrices = AddColumn( details, "#191919" );
        AddLabel( buyerPrices, SimpleDeliveryText.Get( "buyer.prices", "Recompensa por unidade" ), 14 );
        buyPricesInput = AddEntry( buyerPrices, SimpleDeliverySystem.BuyPriceTextLimit,
            SimpleDeliveryText.Get( "buyer.prices-placeholder", "Ex.: Suprimentos: 40; Maleta: 120; @box: 20" ) );
        AddLabel( buyerPrices, SimpleDeliveryText.Get( "buyer.default-box", "Use @box para precificar a caixa de rota padrão." ), 12 );
        depotAccess = AddColumn( card, "#111111" );
        AddLabel( depotAccess, SimpleDeliveryText.Get( "editor.access-title", "Quem pode fazer entregas" ), 15 );
        var access = depotAccess.AddChild<Panel>();
        access.Style.Set( "gap", "8px" );
        jobLabel = AddAccessSelector( access, SimpleDeliveryText.Get( "editor.access-job", "Emprego" ), PreviousJob, NextJob );
        groupLabel = AddAccessSelector( access, SimpleDeliveryText.Get( "editor.access-group", "Grupo de empregos" ), PreviousGroup, NextGroup );

        appearance = AddColumn( card, "#111111" );
        previewHost = appearance.AddChild<Panel>();
        previewHost.Style.Set( "height", "255px" );
        previewHost.Style.Set( "background-color", "#222129" );
        previewHost.Style.Set( "border-radius", "6px" );
        previewHost.Style.Set( "overflow", "hidden" );
        var choices = appearance.AddChild<Panel>();
        choices.Style.Set( "gap", "8px" );
        choices.Style.Set( "flex-wrap", "wrap" );
        outfitButton = AddButton( choices, "", NextOutfit );
        faceButton = AddButton( choices, "", NextFace );
        var rotation = appearance.AddChild<Panel>();
        rotation.Style.Set( "gap", "8px" );
        rotation.Style.Set( "align-items", "center" );
        AddButton( rotation, "‹", RotateLeft );
        AddLabel( rotation, SimpleDeliveryText.Get( "editor.rotate-preview", "Arraste para girar" ), 13 );
        AddButton( rotation, "›", RotateRight );

        routes = AddColumn( card, "#111111" );
        AddLabel( routes, SimpleDeliveryText.Get( "editor.routes", "Rotas do depósito" ), 15 );
        var selector = routes.AddChild<Panel>();
        selector.Style.Set( "justify-content", "space-between" );
        selector.Style.Set( "align-items", "center" );
        AddButton( selector, "‹", PreviousRoute );
        routeLabel = AddLabel( selector, "", 16 );
        AddButton( selector, "›", NextRoute );
        routeDetails = AddLabel( routes, "", 13 );
        routeLinkButton = AddButton( routes, "", ToggleRouteLink );
        AddLabel( routes, SimpleDeliveryText.Get( "editor.reward-label", "Recompensa ($)" ), 13 );
        rewardInput = AddEntry( routes, 6, SimpleDeliveryText.Get( "editor.reward-placeholder", "Valor da rota. Vazio usa o padrão." ) );
        dangerButton = AddButton( routes, "", NextDanger );
        progressionFields = routes.AddChild<Panel>();
        progressionFields.Style.Set( "gap", "8px" );
        var levelField = AddColumn( progressionFields, "#191919" );
        levelField.Style.Set( "flex-grow", "1" );
        AddLabel( levelField, SimpleDeliveryText.Get( "progress.level-field", "Nível mínimo" ), 13 );
        requiredLevelInput = AddEntry( levelField, 2, "" );
        var experienceField = AddColumn( progressionFields, "#191919" );
        experienceField.Style.Set( "flex-grow", "1" );
        AddLabel( experienceField, SimpleDeliveryText.Get( "progress.xp-field", "XP da entrega" ), 13 );
        experienceInput = AddEntry( experienceField, 5, "" );
        AddLabel( routes, SimpleDeliveryText.Get( "cargo.title", "Carga de entrega" ), 13 );
        cargoInput = AddEntry( routes, 384, SimpleDeliveryText.Get( "cargo.placeholder", "Ex.: Suprimentos: 2; Maleta: 1" ) );

        feedback = AddLabel( card, "", 13 );
        feedback.Style.Set( "color", "#f0b7a2" );
        var footer = card.AddChild<Panel>();
        footer.Style.Set( "gap", "8px" );
        footer.Style.Set( "justify-content", "flex-end" );
        AddButton( footer, SimpleDeliveryText.Get( "editor.cancel", "Cancelar" ), Close );
        AddButton( footer, SimpleDeliveryText.Get( "editor.save-point", "Salvar alterações" ), SavePoint ).Style.Set( "background-color", "#8070bd" );
    }

    public static Panel AddColumn( Panel parent, string background )
    {
        var column = parent.AddChild<Panel>();
        column.Style.Set( "flex-direction", "column" );
        column.Style.Set( "background-color", background );
        column.Style.Set( "border-radius", "8px" );
        column.Style.Set( "padding", "12px" );
        column.Style.Set( "gap", "8px" );
        return column;
    }

    public static Label AddLabel( Panel parent, string text, int size )
    {
        var label = parent.AddChild<Label>();
        label.Text = text;
        label.Style.Set( "font-size", size + "px" );
        label.Style.Set( "white-space", "normal" );
        return label;
    }

    private static TextEntry AddEntry( Panel parent, int length, string placeholder )
    {
        var entry = parent.AddChild<TextEntry>();
        entry.MaxLength = length;
        entry.Placeholder = placeholder;
        entry.Style.Set( "padding", "8px 10px" );
        entry.Style.Set( "border-radius", "6px" );
        entry.Style.Set( "background-color", "#25242a" );
        entry.Style.Set( "pointer-events", "all" );
        return entry;
    }

    public static Button AddButton( Panel parent, string text, Action click )
    {
        var button = parent.AddChild<Button>();
        button.Text = text;
        button.Style.Set( "padding", "8px 12px" );
        button.Style.Set( "border-radius", "6px" );
        button.Style.Set( "background-color", "#303034" );
        button.Style.Set( "pointer-events", "all" );
        button.Style.Set( "cursor", "pointer" );
        button.AddEventListener( "onclick", click );
        return button;
    }

    protected override void OnUpdate()
    {
        if ( overlay == null ) return;
        var player = Player.Local;
        var allowed = Source != null && Source.IsValid() && Source.CanManage( player );
        if ( data != null )
        {
            if ( !allowed || target == null || !target.IsValid() || Input.EscapePressed ||
                player.WorldPosition.Distance( target.WorldPosition ) > 145f )
            {
                Close();
                return;
            }
            if ( savingRoute )
            {
                var id = routeIds[routeIndex];
                if ( (Source.PointSettings.ContainsKey( id ) && Source.PointSettings[id] != routeSnapshot) ||
                    (Source.PointSettings.ContainsKey( target.Id ) && Source.PointSettings[target.Id] != snapshot) ) Close();
                else if ( Time.Now - saveStarted >= 4f )
                {
                    savingRoute = false;
                    feedback.Text = SimpleDeliveryText.Get( "editor.save-unconfirmed", "Salvamento não confirmado. Confira o aviso no chat." );
                }
            }
            return;
        }
        var aimed = allowed && !Input.MouseCursorVisible && !player.IsTyping ? Source.LookAtPoint( player ) : null;
        var available = aimed != null && Source.PointSettings.ContainsKey( aimed.Id );
        hint.Style.Set( "display", available ? "flex" : "none" );
        if ( available && Input.Keyboard.Pressed( "R" ) ) Open( aimed );
    }

    private void Open( GameObject aimed )
    {
        snapshot = Source.PointSettings[aimed.Id];
        data = Json.Deserialize<SimpleDeliveryPointData>( snapshot );
        if ( data == null ) return;
        target = aimed;
        nameInput.Text = data.Name;
        buyPricesInput.Text = SimpleDeliverySystem.FormatBuyPrices( data.BuyPrices );
        buyerPrices.Style.Set( "display", data.IsBuyer ? "flex" : "none" );
        heading.Text = data.IsBuyer ? SimpleDeliveryText.Get( "buyer.editor", "Configurar comprador clandestino" ) : data.IsDepot ? SimpleDeliveryText.Get( "editor.depot", "Configurar depósito" ) : SimpleDeliveryText.Get( "editor.manage-recipient", "Configurar recebedor" );
        accessTab.Style.Set( "display", data.IsDepot ? "flex" : "none" );
        routesTab.Style.Set( "display", data.IsDepot ? "flex" : "none" );
        appearanceTab.Style.Set( "display", data.IsDepot ? "none" : "flex" );
        activeButton.Style.Set( "display", data.IsDepot ? "none" : "flex" );
        ShowDetails();
        feedback.Text = "";
        if ( data.IsDepot )
        {
            LoadDepotAccess();
            routeIds.Clear();
            foreach ( var pair in Source.PointSettings )
            {
                var point = Json.Deserialize<SimpleDeliveryPointData>( pair.Value );
                if ( SimpleDeliverySystem.CanEditRouteLink( point, data.DepotId ) ) routeIds.Add( pair.Key );
            }
            routeIndex = 0;
            RefreshRoute();
        }
        else
        {
            active = !data.Disabled;
            outfit = data.Outfit;
            face = data.Face;
            RefreshAppearance();
        }
        hint.Style.Set( "display", "none" );
        Panel.Style.Set( "pointer-events", "all" );
        overlay.Style.Set( "display", "flex" );
    }

    private void ToggleActive() { active = !active; RefreshAppearance(); }
    private void NextOutfit() { outfit = (outfit + 1) % outfitNames.Length; RefreshAppearance(); }
    private void NextFace() { face = (face + 1) % faceNames.Length; RefreshAppearance(); }

    private static Label AddAccessSelector( Panel parent, string title, Action previous, Action next )
    {
        var tile = AddColumn( parent, "#111111" );
        tile.Style.Set( "flex-grow", "1" );
        tile.Style.Set( "flex-basis", "0px" );
        AddLabel( tile, title, 13 );
        var row = tile.AddChild<Panel>();
        row.Style.Set( "justify-content", "space-between" );
        row.Style.Set( "align-items", "center" );
        AddButton( row, "‹", previous );
        var label = AddLabel( row, "", 13 );
        label.Style.Set( "flex-shrink", "1" );
        label.Style.Set( "text-align", "center" );
        AddButton( row, "›", next );
        return label;
    }

    private void LoadDepotAccess()
    {
        jobNames.Clear();
        jobIds.Clear();
        groupNames.Clear();
        groupIds.Clear();
        var none = SimpleDeliveryText.Get( "editor.access-none", "Nenhum" );
        jobNames.Add( none );
        groupNames.Add( none );
        jobIds.Add( "" );
        groupIds.Add( "" );
        foreach ( var job in GameModeJobs.All )
        {
            if ( job == null ) continue;
            jobIds.Add( job.Id.ToString() );
            jobNames.Add( LabelResolver.ResolveText( job.Name ) );
        }
        foreach ( var group in GameModeJobs.AllGroups )
        {
            if ( group == null ) continue;
            groupIds.Add( group.Id.ToString() );
            groupNames.Add( LabelResolver.ResolveText( group.Name ) );
        }
        jobIndex = data.AccessMode == "emprego" ? FindAccessIndex( jobIds, jobNames, data.AccessId ) : 0;
        groupIndex = data.AccessMode == "grupo" ? FindAccessIndex( groupIds, groupNames, data.AccessId ) : 0;
        RefreshAccessLabels();
    }

    private static int FindAccessIndex( List<string> ids, List<string> names, string reference )
    {
        var index = ids.IndexOf( reference );
        if ( index >= 0 ) return index;
        ids.Add( reference );
        names.Add( SimpleDeliveryText.Get( "editor.access-missing", "Seleção indisponível" ) );
        return ids.Count - 1;
    }

    private void PreviousJob() { StepJob( -1 ); }
    private void NextJob() { StepJob( 1 ); }
    private void PreviousGroup() { StepGroup( -1 ); }
    private void NextGroup() { StepGroup( 1 ); }

    private void StepJob( int step )
    {
        if ( savingRoute || jobIds.Count <= 1 ) return;
        jobIndex = (jobIndex + jobIds.Count + step) % jobIds.Count;
        if ( jobIndex > 0 ) groupIndex = 0;
        RefreshAccessLabels();
    }

    private void StepGroup( int step )
    {
        if ( savingRoute || groupIds.Count <= 1 ) return;
        groupIndex = (groupIndex + groupIds.Count + step) % groupIds.Count;
        if ( groupIndex > 0 ) jobIndex = 0;
        RefreshAccessLabels();
    }

    private void RefreshAccessLabels()
    {
        var none = SimpleDeliveryText.Get( "editor.access-none", "Nenhum" );
        jobLabel.Text = groupIndex > 0 ? none : jobNames[jobIndex];
        groupLabel.Text = jobIndex > 0 ? none : groupNames[groupIndex];
    }

    private void RefreshAppearance()
    {
        activeButton.Text = active ? SimpleDeliveryText.Get( "editor.active", "Ativo" ) : SimpleDeliveryText.Get( "editor.inactive", "Inativo" );
        activeButton.Style.Set( "color", active ? "#84c99b" : "#f0b7a2" );
        outfitButton.Text = SimpleDeliveryText.Get( "editor.outfit", "Roupa: " ) + outfitNames[outfit];
        faceButton.Text = SimpleDeliveryText.Get( "editor.face", "Rosto: " ) + faceNames[face];
        if ( preview != null ) preview.Select( outfit, face );
    }

    private void ShowTab( Panel section )
    {
        if ( section != appearance ) DropPreview();
        nameInput.Blur();
        buyPricesInput.Blur();
        requiredLevelInput.Blur();
        experienceInput.Blur();
        rewardInput.Blur();
        cargoInput.Blur();
        details.Style.Set( "display", section == details ? "flex" : "none" );
        depotAccess.Style.Set( "display", section == depotAccess ? "flex" : "none" );
        routes.Style.Set( "display", section == routes ? "flex" : "none" );
        appearance.Style.Set( "display", section == appearance ? "flex" : "none" );
        detailsTab.Style.Set( "background-color", section == details ? "#8070bd" : "#303034" );
        accessTab.Style.Set( "background-color", section == depotAccess ? "#8070bd" : "#303034" );
        routesTab.Style.Set( "background-color", section == routes ? "#8070bd" : "#303034" );
        appearanceTab.Style.Set( "background-color", section == appearance ? "#8070bd" : "#303034" );
    }

    private void ShowDetails() { ShowTab( details ); }
    private void ShowAccess() { ShowTab( depotAccess ); }
    private void ShowRoutes() { ShowTab( routes ); }

    private void ShowAppearance()
    {
        if ( data == null || data.IsDepot || preview != null ) return;
        ShowTab( appearance );
        preview = previewHost.AddChild<SimpleDeliveryTurntable>();
        preview.Style.Set( "width", "100%" );
        preview.Style.Set( "height", "100%" );
        preview.Style.Set( "pointer-events", "all" );
        preview.Style.Set( "cursor", "grab" );
        preview.Select( outfit, face );
    }

    private void RotateLeft() { if ( preview != null ) preview.Rotate( -30f ); }
    private void RotateRight() { if ( preview != null ) preview.Rotate( 30f ); }

    private void DropPreview()
    {
        if ( preview == null ) return;
        preview.Delete( true );
        preview = null;
    }

    private void PreviousRoute()
    {
        if ( savingRoute || routeIds.Count == 0 ) return;
        routeIndex = (routeIndex + routeIds.Count - 1) % routeIds.Count;
        RefreshRoute();
    }

    private void NextRoute()
    {
        if ( savingRoute || routeIds.Count == 0 ) return;
        routeIndex = (routeIndex + 1) % routeIds.Count;
        RefreshRoute();
    }

    private void RefreshRoute()
    {
        routeSnapshot = null;
        defaultCargoText = null;
        if ( routeIds.Count == 0 || !Source.PointSettings.ContainsKey( routeIds[routeIndex] ) )
        {
            routeLabel.Text = SimpleDeliveryText.Get( "editor.no-routes", "Nenhuma rota neste ponto" );
            routeDetails.Text = "";
            routeLinkButton.Style.Set( "display", "none" );
            dangerButton.Style.Set( "display", "none" );
            progressionFields.Style.Set( "display", "none" );
            rewardInput.Text = "";
            cargoInput.Text = "";
            return;
        }
        routeSnapshot = Source.PointSettings[routeIds[routeIndex]];
        var route = Json.Deserialize<SimpleDeliveryPointData>( routeSnapshot );
        routeLinked = route.DepotId == data.DepotId;
        routeLinkButton.Style.Set( "display", "flex" );
        danger = route.Danger;
        dangerButton.Style.Set( "display", "flex" );
        progressionFields.Style.Set( "display", "flex" );
        requiredLevelInput.Text = route.RequiredLevel.ToString();
        experienceInput.Text = route.ExperienceReward.ToString();
        RefreshDanger();
        RefreshRouteLink();
        routeLabel.Text = route.Name + "  " + (routeIndex + 1) + "/" + routeIds.Count;
        var status = SimpleDeliveryText.Get( "status.available", "Disponível" );
        if ( route.Disabled ) status = SimpleDeliveryText.Get( "editor.npc-inactive", "NPC inativo" );
        else if ( route.Position.Distance( data.Position ) < Source.MinimumDistance ) status = SimpleDeliveryText.Get( "editor.too-close", "Muito perto do depósito" );
        else
        {
            var requirement = Source.BagRequirement( route.Cargo );
            if ( requirement.Length > 0 ) status = requirement;
        }
        routeDetails.Text = status;
        initialRewardText = (route.RewardOverride > 0 ? route.RewardOverride : SimpleDeliverySystem.DefaultReward).ToString();
        rewardInput.Text = initialRewardText;
        var entries = new List<string>();
        foreach ( var item in route.Cargo ) entries.Add( item.Name + ": " + item.Quantity );
        if ( entries.Count == 0 ) defaultCargoText = SimpleDeliverySystem.CargoName( "" ) + ": 1";
        initialCargoText = defaultCargoText ?? string.Join( "; ", entries );
        cargoInput.Text = initialCargoText;
    }

    private void ToggleRouteLink()
    {
        if ( savingRoute || routeSnapshot == null ) return;
        routeLinked = !routeLinked;
        RefreshRouteLink();
    }

    private void NextDanger()
    {
        if ( savingRoute || routeSnapshot == null ) return;
        danger = (danger + 1) % 3;
        RefreshDanger();
    }

    private void RefreshDanger()
    {
        dangerButton.Text = SimpleDeliveryText.Get( "danger.label", "Perigo" ) + ": " + SimpleDeliverySystem.DangerName( danger );
    }

    private void RefreshRouteLink()
    {
        routeLinkButton.Text = routeLinked
            ? SimpleDeliveryText.Get( "editor.route-linked", "Vinculada · Desvincular" )
            : SimpleDeliveryText.Get( "editor.route-unlinked", "Sem vínculo · Vincular" );
        routeLinkButton.Style.Set( "color", routeLinked ? "#84c99b" : "#eae9f2" );
    }

    private void SavePoint()
    {
        if ( savingRoute || data == null || target == null || !target.IsValid() ) return;
        var name = nameInput.Text.Trim();
        if ( name.Length == 0 )
        {
            ShowDetails();
            feedback.Text = SimpleDeliveryText.Get( "editor.name-required", "Informe o nome." );
            return;
        }
        var id = target.Id.ToString();
        if ( data.IsDepot )
        {
            var mode = jobIndex > 0 ? "emprego" : groupIndex > 0 ? "grupo" : "";
            var reference = jobIndex > 0 ? jobIds[jobIndex] : groupIds[groupIndex];
            if ( routeSnapshot != null ) SaveRoute( id, name, mode, reference );
            else Send( new string[] { "point", id, snapshot, name, mode, reference } );
        }
        else if ( data.IsBuyer )
        {
            var prices = buyPricesInput.Text.Trim();
            if ( SimpleDeliverySystem.ParseBuyPrices( prices ) == null )
            {
                ShowDetails();
                feedback.Text = SimpleDeliveryText.Get( "buyer.invalid-prices", "Use Item: preço; Outro item: preço. Até 24 itens, de $1 a $100.000 por unidade." );
                return;
            }
            Send( new string[] { "point", id, snapshot, name, active ? "1" : "0", outfit.ToString(), face.ToString(), prices } );
        }
        else Send( new string[] { "point", id, snapshot, name, active ? "1" : "0", outfit.ToString(), face.ToString() } );
    }

    private void SaveRoute( string id, string name, string mode, string reference )
    {
        var value = rewardInput.Text.Trim();
        var text = cargoInput.Text.Trim();
        var originalRoute = Json.Deserialize<SimpleDeliveryPointData>( routeSnapshot );
        var sameLink = routeLinked == (originalRoute.DepotId == data.DepotId);
        var depotUnchanged = name == data.Name && mode == data.AccessMode && reference == data.AccessId;
        var sameProgression = requiredLevelInput.Text.Trim() == originalRoute.RequiredLevel.ToString() &&
            experienceInput.Text.Trim() == originalRoute.ExperienceReward.ToString();
        if ( depotUnchanged && sameLink && danger == originalRoute.Danger && value == initialRewardText && text == initialCargoText && sameProgression )
        {
            Close();
            return;
        }
        if ( !int.TryParse( requiredLevelInput.Text.Trim(), out var level ) || level < 1 || level > Source.ProgressionLevelCount() ||
            !int.TryParse( experienceInput.Text.Trim(), out var experience ) || experience < 0 || experience > SimpleDeliverySystem.MaxRouteExperience )
        {
            ShowRoutes();
            feedback.Text = Source.ProgressionFieldsError();
            return;
        }
        var reward = 0;
        if ( value != "" && (!int.TryParse( value, out reward ) || reward < 1 || reward > 100000) )
        {
            ShowRoutes();
            feedback.Text = SimpleDeliveryText.Get( "editor.reward-range", "Informe um valor de 1 a 100000 ou deixe vazio para usar o padrão." );
            return;
        }
        if ( originalRoute.RewardOverride == 0 && value == initialRewardText ) reward = 0;
        if ( text == defaultCargoText ) text = "";
        var cargo = SimpleDeliverySystem.ParseCargo( text );
        if ( cargo == null )
        {
            ShowRoutes();
            feedback.Text = SimpleDeliveryText.Get( "cargo.invalid", "Use Item: quantidade; Outro item: quantidade. Até 8 itens distintos, com 1 a 99 unidades cada." );
            return;
        }
        if ( depotUnchanged && sameLink && danger == originalRoute.Danger && reward == originalRoute.RewardOverride &&
            level == originalRoute.RequiredLevel && experience == originalRoute.ExperienceReward &&
            Json.Serialize( cargo ) == Json.Serialize( originalRoute.Cargo ) )
        {
            Close();
            return;
        }
        Send( new string[] { "route", id, snapshot, routeIds[routeIndex].ToString(), routeSnapshot, name, reward.ToString(), text, mode, reference, routeLinked ? "1" : "0", danger.ToString(), level.ToString(), experience.ToString() }, true );
    }

    private void Send( string[] args, bool waitForRoute = false )
    {
        foreach ( var chat in Scene.GetAllComponents<Dxura.RP.Game.Chat>() )
        {
            if ( !chat.IsValid() ) continue;
            if ( waitForRoute )
            {
                savingRoute = true;
                saveStarted = Time.Now;
                feedback.Text = SimpleDeliveryText.Get( "editor.saving", "Salvando alterações…" );
            }
            chat.ExecuteCommandHost( SimpleDeliveryEditCommand.Name, args );
            if ( !waitForRoute ) Close();
            return;
        }
        feedback.Text = SimpleDeliveryText.Get( "editor.chat-unavailable", "Chat do DXRP indisponível." );
    }

    private void Close()
    {
        savingRoute = false;
        DropPreview();
        data = null;
        target = null;
        nameInput.Blur();
        buyPricesInput.Blur();
        requiredLevelInput.Blur();
        experienceInput.Blur();
        rewardInput.Blur();
        cargoInput.Blur();
        overlay.Style.Set( "display", "none" );
        Panel.Style.Set( "pointer-events", "none" );
    }
}

public static class SimpleDeliveryCargoSlots
{
    public const int SlotWidth = 84;
    public const int SlotGap = 6;

    public static Panel AddGrid( Panel parent )
    {
        var grid = parent.AddChild<Panel>();
        grid.Style.Set( "flex-wrap", "wrap" );
        grid.Style.Set( "gap", SlotGap + "px" );
        return grid;
    }

    public static void Render( Panel grid, List<SimpleDeliveryCargoItem> cargo )
    {
        grid.DeleteChildren( true );
        foreach ( var item in cargo )
        {
            var slot = grid.AddChild<Panel>();
            slot.Style.Set( "width", SlotWidth + "px" );
            slot.Style.Set( "min-height", "67px" );
            slot.Style.Set( "flex-direction", "column" );
            slot.Style.Set( "padding", "5px 6px" );
            slot.Style.Set( "border-radius", "6px" );
            slot.Style.Set( "background-color", "#25242a" );

            var top = slot.AddChild<Panel>();
            top.Style.Set( "align-items", "center" );
            top.Style.Set( "justify-content", "space-between" );
            var icon = top.AddChild<Label>();
            icon.Text = IconFor( item.Name );
            icon.Style.Set( "font-family", "Material Icons" );
            icon.Style.Set( "font-size", "24px" );
            icon.Style.Set( "color", "#b9a9ef" );
            var amount = SimpleDeliveryEditor.AddLabel( top, "×" + item.Quantity, 12 );
            amount.Style.Set( "color", "#eae9f2" );
            SimpleDeliveryEditor.AddLabel( slot, SimpleDeliverySystem.CargoName( item.Name ), 11 );
        }
    }

    private static string IconFor( string name )
    {
        var item = (name ?? "").Trim().ToLowerInvariant();
        switch ( item )
        {
            case "documento": case "documentos": case "document": case "documents":
                return "description";
            case "maleta": case "briefcase":
                return "work";
            case "medicamento": case "medicamentos": case "medicine": case "medical supplies":
                return "local_hospital";
            case "comida": case "alimentos": case "food":
                return "restaurant";
            default:
                return "archive";
        }
    }
}

public sealed class SimpleDeliveryCargoInventory : Panel
{
    public SimpleDeliverySystem Source { get; set; }
    public ScreenPanel Screen { get; set; }
    public bool Compact { get; set; }
    public bool Suppress { get; set; }
    public bool IsOpen => open;
    private Panel groups;
    private Label bagTitle, capacityLabel, emptyLabel;
    private Panel controlsHint;
    private Button dropButton;
    private SimpleDeliveryRouteState shown;
    private int shownCapacity;
    private int shownTier;
    private bool open;
    private bool confirmDrop;
    private Guid confirmDestination;
    private Button confirmButton;
    private bool interactive;
    private readonly List<SimpleDeliveryRouteDrop> routeActions = new List<SimpleDeliveryRouteDrop>();

    public void Toggle()
    {
        if ( open )
        {
            Close();
            return;
        }
        open = true;
        Style.Set( "display", "flex" );
    }

    private void Close()
    {
        open = false;
        ClearConfirmation();
        UpdateInteraction( false );
        if ( dropButton != null ) RefreshDropButton();
        Style.Set( "display", "none" );
    }

    private void RefreshDropButton()
    {
        dropButton.Text = confirmDrop && confirmDestination == Guid.Empty
            ? SimpleDeliveryText.Get( "cargo.confirm-drop", "Confirmar e cancelar as rotas" )
            : SimpleDeliveryText.Get( "cargo.drop-all", "Largar todas as caixas" );
    }

    private void ClearConfirmation()
    {
        confirmDrop = false;
        confirmDestination = Guid.Empty;
        if ( confirmButton != null && confirmButton.IsValid() )
            confirmButton.Text = SimpleDeliveryText.Get( "cargo.drop-one", "Largar caixa" );
        confirmButton = null;
        if ( dropButton != null ) RefreshDropButton();
    }

    private void DropAll() { DropCargo( Guid.Empty, null ); }

    public void DropCargo( Guid destination, Button button )
    {
        if ( !open || !interactive || Source == null || !Source.IsValid() || shown == null || shown.Routes.Count == 0 ) return;
        if ( !confirmDrop || confirmDestination != destination )
        {
            ClearConfirmation();
            confirmDrop = true;
            confirmDestination = destination;
            confirmButton = button;
            if ( button != null ) button.Text = SimpleDeliveryText.Get( "cargo.confirm-one", "Confirmar descarte" );
            RefreshDropButton();
            return;
        }
        foreach ( var chat in Source.Scene.GetAllComponents<Dxura.RP.Game.Chat>() )
        {
            if ( !chat.IsValid() ) continue;
            var args = destination == Guid.Empty ? new string[] { "dropcargo" } : new string[] { "dropcargo", destination.ToString() };
            chat.ExecuteCommandHost( SimpleDeliveryCommand.Name, args );
            ClearConfirmation();
            return;
        }
    }

    private void UpdateInteraction( bool enabled )
    {
        if ( interactive == enabled ) return;
        interactive = enabled;
        Style.Set( "pointer-events", enabled ? "all" : "none" );
        if ( dropButton != null ) dropButton.Style.Set( "pointer-events", enabled ? "all" : "none" );
        foreach ( var action in routeActions ) action.SetInteraction( enabled );
        if ( Screen != null && Screen.IsValid() ) Screen.ZIndex = enabled ? AboveDxrpHud() : 70;
        if ( !enabled ) ClearConfirmation();
    }

    private int AboveDxrpHud()
    {
        var layer = 80;
        foreach ( var nativeHud in Source.Scene.GetAllComponents<Dxura.RP.Game.UI.HUD>() )
        {
            if ( !nativeHud.IsValid() ) continue;
            for ( var obj = nativeHud.GameObject; obj != null && obj.IsValid(); obj = obj.Parent )
            {
                var screen = obj.Components.Get<ScreenPanel>();
                if ( screen != null && screen.IsValid() ) layer = Math.Max( layer, screen.ZIndex );
            }
        }
        return layer + 1;
    }

    public override void Tick()
    {
        base.Tick();
        var player = Player.Local;
        if ( Compact )
        {
            var visible = !Suppress && Source != null && Source.IsValid() && Source.HasCargoBag( player );
            Style.Set( "display", visible ? "flex" : "none" );
            if ( !visible ) return;
        }
        else if ( !open ) return;
        else if ( Input.EscapePressed || Source == null || !Source.IsValid() || !Source.HasCargoBagEquipped( player ) )
        {
            Close();
            return;
        }
        if ( groups == null )
        {
            Style.Set( "position", "absolute" );
            Style.Set( "right", "3%" );
            Style.Set( "bottom", "20%" );
            Style.Set( "width", Compact ? "296px" : "480px" );
            Style.Set( "max-height", Compact ? "45%" : "68%" );
            Style.Set( "max-width", "90%" );
            Style.Set( "pointer-events", "none" );
            var card = AddChild<Panel>();
            card.Style.Set( "width", "100%" );
            card.Style.Set( "background-color", "#191919ed" );
            card.Style.Set( "border-radius", "8px" );
            card.Style.Set( "color", "#eae9f2" );
            card.Style.Set( "font-family", "Poppins" );
            card.Style.Set( "padding", "12px" );
            card.Style.Set( "gap", "8px" );
            card.Style.Set( "flex-direction", "column" );
            var header = card.AddChild<Panel>();
            header.Style.Set( "justify-content", "space-between" );
            header.Style.Set( "align-items", "center" );
            header.Style.Set( "gap", "6px" );
            bagTitle = header.AddChild<Label>();
            bagTitle.Style.Set( "font-size", "16px" );
            capacityLabel = header.AddChild<Label>();
            capacityLabel.Style.Set( "font-size", "12px" );
            capacityLabel.Style.Set( "color", "#b9a9ef" );
            emptyLabel = SimpleDeliveryEditor.AddLabel( card, SimpleDeliveryText.Get( "cargo.empty", "Você está sem carga de entrega." ), 13 );
            groups = SimpleDeliveryCargoSlots.AddGrid( card );
            groups.Style.Set( "overflow-y", Compact ? "hidden" : "scroll" );
            groups.Style.Set( "flex-shrink", "1" );
            if ( !Compact )
            {
                groups.Style.Set( "flex-direction", "column" );
                groups.Style.Set( "flex-wrap", "nowrap" );
                groups.Style.Set( "max-height", "45vh" );
                dropButton = SimpleDeliveryEditor.AddButton( card, "", DropAll );
                dropButton.Style.Set( "background-color", "#652f3b" );
                dropButton.Style.Set( "pointer-events", "none" );
                RefreshDropButton();
                controlsHint = card.AddChild<Panel>();
                controlsHint.Style.Set( "gap", "6px" );
                controlsHint.Style.Set( "align-items", "center" );
                var key = controlsHint.AddChild<Dxura.RP.Game.UI.InputHint>();
                key.Action = "Mouse";
                key.Animate = false;
                key.Style.Set( "width", "20px" );
                key.Style.Set( "height", "20px" );
                SimpleDeliveryEditor.AddLabel( controlsHint, SimpleDeliveryText.Get( "cargo.interact-hint", "Segure para interagir" ), 12 );
            }
        }
        if ( !Compact ) UpdateInteraction( Input.Down( "Mouse", true ) );
        var state = Source.ReadActiveRoutes( player.SteamId );
        var tier = Source.GetBagTier( player.SteamId );
        var capacity = Source.CapacityForTier( tier );
        if ( state == shown && shownCapacity == capacity && shownTier == tier ) return;
        shown = state;
        shownCapacity = capacity;
        shownTier = tier;
        bagTitle.Text = tier == 0 ? SimpleDeliveryText.Get( "bag.name", "Backpack" )
            : string.Format( SimpleDeliveryText.Get( "market.tier", "Backpack {0}" ), tier );
        capacityLabel.Text = string.Format( SimpleDeliveryText.Get( "cargo.capacity", "{0}/{1} unidades" ), state.UsedSlots, shownCapacity );
        emptyLabel.Style.Set( "display", state.Routes.Count == 0 ? "flex" : "none" );
        if ( !Compact )
        {
            dropButton.Style.Set( "display", state.Routes.Count > 0 ? "flex" : "none" );
            controlsHint.Style.Set( "display", state.Routes.Count > 0 ? "flex" : "none" );
            ClearConfirmation();
        }
        routeActions.Clear();
        groups.DeleteChildren( true );
        if ( Compact )
        {
            var cargo = new List<SimpleDeliveryCargoItem>();
            foreach ( var route in state.Routes )
            {
                foreach ( var item in route.Cargo )
                {
                    SimpleDeliveryCargoItem total = null;
                    foreach ( var entry in cargo )
                        if ( string.Equals( entry.Name, item.Name, StringComparison.OrdinalIgnoreCase ) ) total = entry;
                    if ( total == null ) cargo.Add( new SimpleDeliveryCargoItem { Name = item.Name, Quantity = item.Quantity } );
                    else total.Quantity += item.Quantity;
                }
            }
            SimpleDeliveryCargoSlots.Render( groups, cargo );
            return;
        }
        foreach ( var route in state.Routes )
        {
            var group = groups.AddChild<Panel>();
            group.Style.Set( "flex-direction", "column" );
            group.Style.Set( "gap", "4px" );
            group.Style.Set( "width", "100%" );
            group.Style.Set( "background-color", "#111111" );
            group.Style.Set( "padding", "8px" );
            group.Style.Set( "border-radius", "5px" );
            group.Style.Set( "flex-shrink", "0" );
            var row = group.AddChild<Panel>();
            row.Style.Set( "justify-content", "space-between" );
            row.Style.Set( "align-items", "center" );
            SimpleDeliveryEditor.AddLabel( row, route.Name, 14 );
            var action = row.AddChild<SimpleDeliveryRouteDrop>();
            action.Inventory = this;
            action.Destination = route.DestinationId;
            action.Build();
            action.SetInteraction( interactive );
            routeActions.Add( action );
            SimpleDeliveryCargoSlots.Render( SimpleDeliveryCargoSlots.AddGrid( group ), route.Cargo );
        }
    }
}

public sealed class SimpleDeliveryRouteDrop : Panel
{
    public SimpleDeliveryCargoInventory Inventory { get; set; }
    public Guid Destination { get; set; }
    private Button button;

    public void Build()
    {
        button = SimpleDeliveryEditor.AddButton( this, SimpleDeliveryText.Get( "cargo.drop-one", "Largar caixa" ), Drop );
        button.Style.Set( "background-color", "#652f3b" );
    }

    public void SetInteraction( bool enabled )
    {
        button.Style.Set( "pointer-events", enabled ? "all" : "none" );
    }

    private void Drop() { Inventory.DropCargo( Destination, button ); }
}

public sealed class SimpleDeliveryTurntable : Panel
{
    private Panel surface;
    private GameObject stage, body;
    private int outfit, face;
    private bool dirty = true;
    private bool dragging, failed;
    private bool portrait;
    private float yaw = -20f;
    private float lastX;

    public void Select( int nextOutfit, int nextFace )
    {
        if ( outfit == nextOutfit && face == nextFace ) return;
        outfit = nextOutfit;
        face = nextFace;
        dirty = true;
    }

    public void ShowPortrait( int nextOutfit, int nextFace )
    {
        portrait = true;
        yaw = -12f;
        Select( nextOutfit, nextFace );
    }

    public void Rotate( float degrees )
    {
        yaw = (yaw + degrees) % 360f;
        if ( body != null && body.IsValid() ) body.LocalRotation = Rotation.FromYaw( yaw );
    }

    public override void Tick()
    {
        base.Tick();
        if ( failed || !dirty ) return;
        try
        {
            RenderSelection();
        }
        catch ( Exception ex )
        {
            failed = true;
            EndDrag();
            ReleaseStage();
            if ( surface != null ) surface.Delete( true );
            Style.Set( "cursor", "default" );
            var message = AddChild<Label>();
            if ( portrait )
            {
                message.Text = "person";
                message.Style.Set( "font-family", "Material Icons" );
                message.Style.Set( "font-size", "24px" );
                message.Style.Set( "margin", "auto" );
            }
            else
            {
                message.Style.Set( "padding", "12px" );
                message.Text = SimpleDeliveryText.Get( "editor.preview-unavailable", "Prévia 3D indisponível neste cliente." );
                Log.Warning( "[Simple Delivery] Prévia 3D indisponível: " + ex.Message );
            }
        }
    }

    private void RenderSelection()
    {
        // Resolve ScenePanel only when the appearance tab requests a preview.
        if ( surface == null )
        {
            surface = AddChild<ScenePanel>();
            surface.Style.Set( "width", "100%" );
            surface.Style.Set( "height", "100%" );
            surface.Style.Set( "pointer-events", "none" );
        }
        var scene = ((ScenePanel)surface).RenderScene;
        if ( scene == null || !scene.IsValid() ) return;

        if ( stage == null || !stage.IsValid() ) CreateStage( scene );
        if ( body != null && body.IsValid() )
        {
            body.Enabled = false;
            body.Destroy();
        }
        body = scene.CreateObject( false );
        body.Parent = stage;
        body.LocalPosition = Vector3.Zero;
        body.LocalRotation = Rotation.FromYaw( yaw );
        SimpleDeliverySystem.BuildCitizen( scene, body, outfit, face );
        body.Enabled = true;
        dirty = false;
    }

    private void CreateStage( Scene scene )
    {
        stage = scene.CreateObject( true );
        var cameraObject = scene.CreateObject( false );
        cameraObject.Parent = stage;
        cameraObject.LocalPosition = portrait ? new Vector3( 42f, 0f, 68f ) : new Vector3( 200f, 0f, 48f );
        cameraObject.LocalRotation = Rotation.LookAt( portrait ? new Vector3( -42f, 0f, -1f ) : new Vector3( -200f, 0f, -10f ), Vector3.Up );
        var camera = cameraObject.Components.Create<CameraComponent>();
        camera.IsMainCamera = true;
        camera.FieldOfView = portrait ? 33f : 55f;
        camera.BackgroundColor = Color.Transparent;
        cameraObject.Enabled = true;

        var fill = scene.CreateObject( false );
        fill.Parent = stage;
        fill.Components.Create<AmbientLight>().Color = new Color( 0.46f, 0.46f, 0.52f );
        fill.Enabled = true;
        var key = scene.CreateObject( false );
        key.Parent = stage;
        key.LocalRotation = Rotation.LookAt( new Vector3( -1f, 0.6f, -1f ), Vector3.Up );
        var light = key.Components.Create<DirectionalLight>();
        light.LightColor = new Color( 0.95f, 0.91f, 0.86f );
        light.Shadows = false;
        key.Enabled = true;
    }

    protected override void OnMouseDown( MousePanelEvent e )
    {
        if ( portrait || failed || e.MouseButton != MouseButtons.Left ) return;
        lastX = e.LocalPosition.x;
        dragging = true;
        SetMouseCapture( true );
        e.StopPropagation();
    }

    protected override void OnMouseMove( MousePanelEvent e )
    {
        if ( !dragging ) return;
        var x = e.LocalPosition.x;
        Rotate( (x - lastX) * 0.6f );
        lastX = x;
        e.StopPropagation();
    }

    protected override void OnMouseUp( MousePanelEvent e )
    {
        if ( !dragging ) return;
        EndDrag();
        e.StopPropagation();
    }

    private void EndDrag()
    {
        if ( !dragging ) return;
        dragging = false;
        SetMouseCapture( false );
    }

    private void ReleaseStage()
    {
        if ( stage != null && stage.IsValid() ) stage.Destroy();
        stage = null;
        body = null;
    }

    public override void OnDeleted()
    {
        EndDrag();
        ReleaseStage();
        base.OnDeleted();
    }
}
