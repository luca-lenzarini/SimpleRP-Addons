using System;
using System.Collections.Generic;
using System.Linq;
using Sandbox;
using Sandbox.UI;
using Dxura.RP.Game;
using Dxura.RP.Shared;

Log.Info( "[Simple Doors] v0.2.7 | " + LabelResolver.ResolveText( "#simple.doors.log.script-loaded" ) );

// Cada registro representa uma única porta e pode substituir o preço do mapa.
public sealed class SimpleDoorsSetting
{
    public string Key = "";
    public string Mode = "livre";
    public string Access = "";
    public bool Tradeable;
    public uint? Price;
    public string Wire() => Mode + "|" + Access + "|" + (Tradeable ? "1" : "0") +
        (Price.HasValue ? "|" + Price.Value.ToString() : "");
    public string Line() => Key + "|" + Wire();

    public static bool Valid( string mode, string access, bool trade )
    {
        if ( mode == "livre" ) return access == "";
        if ( mode != "cargo" && mode != "grupo" ) return false;
        return !trade && Guid.TryParse( access, out Guid id ) && id != Guid.Empty;
    }

    public static bool TryPrice( string text, out uint price )
    {
        price = 0;
        if ( string.IsNullOrEmpty( text ) || text.Length > 10 ) return false;
        foreach ( char c in text ) if ( c < '0' || c > '9' ) return false;
        return uint.TryParse( text, out price );
    }

    public static SimpleDoorsSetting DecodeWire( string[] fields, int offset )
    {
        int count = fields.Length - offset;
        if ( count != 3 && count != 4 ) return null;
        string mode = fields[offset];
        string access = fields[offset + 1];
        string trade = fields[offset + 2];
        if ( (trade != "0" && trade != "1") || !Valid( mode, access, trade == "1" ) ) return null;

        var entry = new SimpleDoorsSetting();
        entry.Mode = mode; entry.Access = access; entry.Tradeable = trade == "1";
        if ( count == 4 )
        {
            if ( !TryPrice( fields[offset + 3], out uint price ) ) return null;
            entry.Price = price;
        }
        return entry;
    }

    public static string FileName( string id )
    {
        string file = "simple_doors_";
        foreach ( char c in id )
            file += (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') ? c.ToString() : "_" + ((int)c).ToString("x4");
        if ( file.Length > 190 ) throw new Exception( LabelResolver.ResolveText( "#simple.doors.error.map-id-too-long" ) );
        return file + ".txt";
    }

    public static List<SimpleDoorsSetting> Decode( string data, string map )
    {
        var lines = data.Replace( "\r", "" ).TrimEnd( '\n' ).Split( '\n' );
        var result = new List<SimpleDoorsSetting>();
        var used = new HashSet<string>();
        if ( lines.Length < 2 || lines[0] != "SRP2|" + map )
            throw new Exception( LabelResolver.ResolveText( "#simple.doors.error.storage-map-or-version" ) );
        for ( int i = 1; i < lines.Length - 1; i++ )
        {
            var f = lines[i].Split( '|' );
            var entry = DecodeWire( f, 1 );
            if ( entry == null || !ValidKey( f[0] ) || !used.Add( f[0] ) )
                throw new Exception( LabelResolver.ResolveText( "#simple.doors.error.storage-invalid-line" ) + " " + (i+1) );
            entry.Key = f[0];
            result.Add( entry );
        }
        string footer = lines[lines.Length-1];
        if ( footer != "FIM|" + result.Count && footer != "END|" + result.Count )
            throw new Exception( LabelResolver.ResolveText( "#simple.doors.error.storage-incomplete" ) );
        return result;
    }

    private static bool ValidKey( string key )
    {
        var parts = key.Split( ',' );
        if ( parts.Length != 4 ) return false;
        foreach ( var part in parts ) if ( !int.TryParse( part, out int unused ) ) return false;
        return true;
    }
}

public sealed class SimpleDoorsOriginal
{
    private bool trade;
    private string job, group;
    private uint? price;
    public void Save( Door door )
    {
        trade = door.Tradeable; job = door.OwnerJobIdentifier; group = door.OwnerGroupIdentifier;
    }
    public void RememberPrice( Door door )
    {
        if ( !price.HasValue ) price = door.Price;
    }
    public void Restore( Door door )
    {
        door.Tradeable = trade; door.OwnerJobIdentifier = job; door.OwnerGroupIdentifier = group;
        if ( price.HasValue ) door.Price = price.Value;
    }
}

// Transporte nativo do DXRP. O RPC de Chat identifica o jogador que chamou o comando.
public sealed class SimpleDoorsCommand : ICommand
{
    public string Command => "simpledoors";
    public string Help => LabelResolver.ResolveText( "#simple.doors.command-help" );
    public bool IsUsableWhileDead => false;
    public string[] RequiredPermissionIds => new string[] { SimpleDoorSystem.ManagePermission };
    public bool ExecuteHost( Player caller, string[] args, string raw )
    {
        if ( !Networking.IsHost || !caller.IsValid() || caller.IsDead || caller.SteamId <= 0 ) return false;
        var sys = SimpleDoorSystem.FindCurrent();
        if ( sys == null || !sys.IsValid() ) { PlayerExtensions.ChatWarn( caller, "#simple.doors.chat.editor-unavailable" ); return true; }
        try { sys.ConfigureDoor( caller, args ); }
        catch ( Exception ex )
        {
            Log.Warning( "[Simple Doors] " + ex.Message );
            PlayerExtensions.ChatWarn( caller, "#simple.doors.chat.save-failed" );
        }
        return true;
    }
}

public sealed class SimpleDoorSystem : BaseSystem, IGameEvents
{
    private const string Prefix = "[Simple Doors] ";
    public const string ManagePermission = "simple-doors.manage";
    [Sync( SyncFlags.FromHost )] public NetDictionary<Guid,string> StateByDoor { get; set; } = new NetDictionary<Guid,string>();
    [Sync( SyncFlags.FromHost )] public NetDictionary<Guid,long> OwnerByDoor { get; set; } = new NetDictionary<Guid,long>();
    private List<SimpleDoorsSetting> settings = new List<SimpleDoorsSetting>();
    private Dictionary<string,Door> doors = new Dictionary<string,Door>();
    private Dictionary<Guid,Door> bound = new Dictionary<Guid,Door>();
    private Dictionary<Guid,Door> ownerDoors = new Dictionary<Guid,Door>();
    private Dictionary<Guid,SimpleDoorsOriginal> originals = new Dictionary<Guid,SimpleDoorsOriginal>();
    private Dictionary<Guid,string> last = new Dictionary<Guid,string>();
    private string map = "", saved = "", storagePath = "";
    private bool ready, warnedNoMap;
    private int tick;
    private GameObject hud;

    public static SimpleDoorSystem FindCurrent()
    {
        var scene = Sandbox.Game.ActiveScene;
        if ( scene == null ) return null;
        foreach ( var system in scene.GetAllComponents<SimpleDoorSystem>() )
            if ( system.IsValid() && system.IsConfigured ) return system;
        return null;
    }

    protected override void OnSystemConfigured()
    {
        if ( Networking.IsHost ) Log.Info( Prefix + "v0.2.7 | " + LabelResolver.ResolveText( "#simple.doors.log.system-ready" ) + " | R" );
    }

    public string PermissionId => ManagePermission;

    public bool CanManage( Player p )
    {
        if ( !IsConfigured || p == null || !p.IsValid() || p.IsDead || p.SteamId <= 0 ) return false;
        if ( Networking.IsHost ) return RankSystem.HasPermission( p.SteamId, PermissionId );
        return p == Player.Local && RankSystem.HasLocalPermission( PermissionId );
    }

    public static Door FromHit( GameObject go )
    {
        if ( go == null || !go.IsValid() ) return null;
        var part = go.GetComponentInParent<DoorPart>();
        if ( part != null && part.IsValid() && part.ParentDoor != null && part.ParentDoor.IsValid() ) return part.ParentDoor;
        return go.GetComponentInParent<Door>();
    }

    public static bool Usable( Door d )
    {
        // O Breen pode rejeitar a chamada de um método de extensão sobre null.
        if ( d == null || !d.IsValid() || d.PartOnly || d.GameObject == null || !d.GameObject.IsValid() ) return false;
        var entity = d.GameObject.GetComponentInParent<BaseEntity>();
        return entity == null || !entity.IsValid();
    }

    public static bool InReach( Player p, Door d )
    {
        return p != null && p.IsValid() && d != null && Usable( d ) && p.WorldPosition.Distance( d.ReachPosition ) <= Config.Current.Game.ReachDistance;
    }

    public static bool CanAssignOwner( Door door )
    {
        return Usable( door ) && door.Tradeable &&
            string.IsNullOrEmpty( door.OwnerJobIdentifier ) && string.IsNullOrEmpty( door.OwnerGroupIdentifier );
    }

    private static string Key( Door d )
    {
        var v = d.WorldPosition;
        return (int)MathF.Round(v.x * 4) + "," + (int)MathF.Round(v.y * 4) + "," + (int)MathF.Round(v.z * 4) + "," + (int)d.Type;
    }

    private string MapId()
    {
        foreach ( var fitter in Scene.GetAllComponents<MapFitter>() )
        {
            if ( !fitter.IsValid() ) continue;
            var m = fitter.MapInstance;
            if ( m.IsValid() && m.Enabled && !string.IsNullOrWhiteSpace( m.MapName ) )
            {
                if ( !m.IsLoaded ) return "";
                // Preserva a identificação e os arquivos dos mapas já configurados.
                return m.MapName.Trim().ToLowerInvariant() + ":";
            }
        }
        return "";
    }

    private void Scan()
    {
        doors.Clear();
        foreach ( var d in Scene.GetAllComponents<Door>() )
        {
            if ( !Usable( d ) ) continue;
            string key = Key( d );
            if ( doors.ContainsKey( key ) ) doors[key] = null;
            else doors.Add( key, d );
        }
    }

    private Door Resolve( string key )
    {
        if ( !doors.ContainsKey( key ) ) return null;
        var d = doors[key];
        return Usable( d ) && Key( d ) == key ? d : null;
    }

    private string Encode( List<SimpleDoorsSetting> list )
    {
        string data = "SRP2|" + map + "\n";
        foreach ( var entry in list ) data += entry.Line() + "\n";
        return data + "FIM|" + list.Count;
    }

    private void LoadMap( string id )
    {
        ClearBindings(); StateByDoor.Clear(); doors.Clear(); settings.Clear();
        ownerDoors.Clear(); OwnerByDoor.Clear();
        map = id; saved = ""; storagePath = ""; ready = false;
        if ( id == "" ) return;
        try
        {
            string path = SimpleDoorsSetting.FileName( id );
            // Keep existing door configurations compatible with the former addon name.
            string legacyPath = "simplerp_doors_" + path.Substring( "simple_doors_".Length );
            if ( !FileSystem.Data.FileExists( path ) && FileSystem.Data.FileExists( legacyPath ) )
            {
                path = legacyPath;
                Log.Info( Prefix + LabelResolver.ResolveText( "#simple.doors.log.legacy-storage" ) + " | " + path );
            }
            storagePath = path;
            if ( FileSystem.Data.FileExists( path ) )
            {
                saved = FileSystem.Data.ReadAllText( path );
                settings = SimpleDoorsSetting.Decode( saved, id );
            }
            Scan(); ready = true;
            Log.Info( Prefix + map + " | " + settings.Count + " " + LabelResolver.ResolveText( "#simple.doors.log.doors-configured" ) + " | data/" + path );
        }
        catch ( Exception ex )
        {
            Log.Warning( Prefix + LabelResolver.ResolveText( "#simple.doors.log.storage-blocked" ) + " " + (storagePath == "" ? id : storagePath) + ". " + ex.Message );
        }
    }

    private void Commit( List<SimpleDoorsSetting> next )
    {
        if ( string.IsNullOrWhiteSpace( storagePath ) ) throw new Exception( LabelResolver.ResolveText( "#simple.doors.error.storage-not-ready" ) );
        string path = storagePath;
        string data = Encode( next );
        var verified = SimpleDoorsSetting.Decode( data, map );
        var disk = FileSystem.Data.FileExists( path ) ? FileSystem.Data.ReadAllText( path ) : "";
        if ( disk != saved ) throw new Exception( LabelResolver.ResolveText( "#simple.doors.error.storage-changed" ) );
        if ( saved != "" )
        {
            FileSystem.Data.WriteAllText( path + ".bak.txt", saved );
            if ( FileSystem.Data.ReadAllText( path + ".bak.txt" ) != saved )
                throw new Exception( LabelResolver.ResolveText( "#simple.doors.error.backup-verification" ) );
        }
        FileSystem.Data.WriteAllText( path, data );
        if ( FileSystem.Data.ReadAllText( path ) != data ) throw new Exception( LabelResolver.ResolveText( "#simple.doors.error.write-verification" ) );
        saved = data; settings = verified;
    }

    private void Remember( Door d, SimpleDoorsSetting entry )
    {
        if ( !originals.ContainsKey( d.Id ) )
        {
            var old = new SimpleDoorsOriginal(); old.Save( d );
            originals.Add( d.Id, old ); bound.Add( d.Id, d );
        }
        if ( entry.Price.HasValue ) originals[d.Id].RememberPrice( d );
    }

    private void Forget( Guid id )
    {
        if ( bound[id].IsValid() ) originals[id].Restore( bound[id] );
        bound.Remove( id ); originals.Remove( id ); last.Remove( id );
        if ( Networking.IsHost ) StateByDoor.Remove( id );
    }

    private void ClearBindings()
    {
        foreach ( var id in bound.Keys.ToArray() ) Forget( id );
    }

    private static bool AccessExists( SimpleDoorsSetting s )
    {
        if ( s.Mode == "livre" ) return true;
        if ( !Config.Current.Game.JobsEnabled ) return false;
        if ( s.Mode == "cargo" ) return GameModeJobs.FindByReference( s.Access ) != null;
        return GameModeJobs.FindGroupByReference( s.Access ) != null;
    }

    private static bool Matches( Door d, SimpleDoorsSetting s )
    {
        return (d.OwnerJobIdentifier ?? "") == (s.Mode == "cargo" ? s.Access : "") &&
               (d.OwnerGroupIdentifier ?? "") == (s.Mode == "grupo" ? s.Access : "") &&
               d.Tradeable == s.Tradeable &&
               (!s.Price.HasValue || d.Price == s.Price.Value);
    }

    private static void Apply( Door d, SimpleDoorsSetting s )
    {
        d.OwnerJobIdentifier = s.Mode == "cargo" ? s.Access : "";
        d.OwnerGroupIdentifier = s.Mode == "grupo" ? s.Access : "";
        if ( s.Price.HasValue ) d.Price = s.Price.Value;
        d.Tradeable = s.Tradeable;
    }

    private void Reconcile()
    {
        if ( !Networking.IsHost || !ready ) return;
        var keep = new HashSet<Guid>();
        foreach ( var s in settings )
        {
            var d = Resolve( s.Key );
            if ( !d.IsValid() || !AccessExists( s ) ) continue;
            Remember( d, s ); keep.Add( d.Id );
            if ( !Matches( d, s ) ) Apply( d, s );
            string wire = s.Wire();
            if ( !last.ContainsKey( d.Id ) || last[d.Id] != wire )
            {
                StateByDoor[d.Id] = wire; last[d.Id] = wire;
            }
        }
        foreach ( var id in bound.Keys.ToArray() ) if ( !keep.Contains( id ) ) Forget( id );
    }

    private void Receive()
    {
        foreach ( var id in bound.Keys.ToArray() )
            if ( !StateByDoor.ContainsKey( id ) || !bound[id].IsValid() ) Forget( id );
        Dictionary<Guid,Door> available = null;
        foreach ( var pair in StateByDoor )
        {
            if ( last.ContainsKey( pair.Key ) && last[pair.Key] == pair.Value ) continue;
            if ( available == null )
            {
                available = new Dictionary<Guid,Door>();
                foreach ( var candidate in Scene.GetAllComponents<Door>() )
                {
                    if ( !Usable( candidate ) ) continue;
                    available[candidate.Id] = candidate;
                }
            }
            if ( !available.ContainsKey( pair.Key ) ) continue;
            var d = available[pair.Key];
            if ( !Usable( d ) ) continue;
            var entry = SimpleDoorsSetting.DecodeWire( pair.Value.Split( '|' ), 0 );
            if ( entry == null ) continue;
            Remember( d, entry ); Apply( d, entry ); last[pair.Key] = pair.Value;
        }
    }

    private void UpdateOwners()
    {
        if ( Networking.IsHost )
        {
            // After an assignment, continue mirroring native DXRP purchases, sales and disconnects.
            foreach ( var id in ownerDoors.Keys.ToArray() )
            {
                var door = ownerDoors[id];
                if ( !Usable( door ) )
                {
                    ownerDoors.Remove( id );
                    OwnerByDoor.Remove( id );
                    continue;
                }
                if ( OwnerByDoor[id] != door.Owner ) OwnerByDoor[id] = door.Owner;
            }
        }
        else if ( OwnerByDoor.Count > 0 )
        {
            foreach ( var door in Scene.GetAllComponents<Door>() )
            {
                if ( !Usable( door ) || !OwnerByDoor.ContainsKey( door.Id ) ) continue;
                long owner = OwnerByDoor[door.Id];
                if ( door.Owner != owner ) door.Owner = owner;
            }
        }
    }

    public void OnSecondlyUpdate()
    {
        if ( !IsConfigured || Scene != Sandbox.Game.ActiveScene ) return;
        tick++;
        if ( Networking.IsHost )
        {
            string current = MapId();
            if ( current == "" && !warnedNoMap )
            {
                warnedNoMap = true;
                Log.Info( Prefix + LabelResolver.ResolveText( "#simple.doors.log.waiting-for-map" ) );
            }
            if ( current != "" ) warnedNoMap = false;
            if ( current != map ) LoadMap( current );
            if ( ready && settings.Count > 0 )
            {
                if ( tick % 10 == 0 || tick < 6 ) Scan();
                Reconcile();
            }
        }
        else Receive();
        UpdateOwners();
        // Em servidor dedicado não existe Player.Local. Evita o tipo Application, indisponível no CSX.
        if ( Player.Local != null && Player.Local.IsValid() && (hud == null || !hud.IsValid()) )
        {
            hud = new GameObject( true, "Simple Doors | Door Manager" );
            hud.NetworkMode = NetworkMode.Never;
            hud.AddComponent<ScreenPanel>().ZIndex = 80;
            hud.AddComponent<SimpleDoorsHud>().SourceSystem = this;
            Log.Info( Prefix + LabelResolver.ResolveText( "#simple.doors.log.hud-created" ) );
        }
    }

    public void OnMapFitted() { if ( Networking.IsHost && IsConfigured ) { Scan(); tick = 0; } }

    protected override void OnDestroy()
    {
        ready = false;
        if ( hud.IsValid() ) hud.Destroy();
        ClearBindings();
        base.OnDestroy();
    }

    public void ConfigureDoor( Player caller, string[] args )
    {
        if ( !Networking.IsHost || !CanManage( caller ) )
        {
            if ( caller.IsValid() ) PlayerExtensions.ChatWarn( caller, "#simple.doors.chat.permission-denied" );
            return;
        }
        if ( (args.Length != 4 && args.Length != 5 && args.Length != 7) || !Guid.TryParse( args[0], out Guid id ) )
        { PlayerExtensions.ChatWarn( caller, "#simple.doors.chat.invalid-request" ); return; }
        if ( map == "" || map != MapId() )
        { PlayerExtensions.ChatWarn( caller, "#simple.doors.chat.wait-for-map" ); return; }
        if ( !ready )
        { PlayerExtensions.ChatWarn( caller, "#simple.doors.chat.storage-unavailable" ); return; }

        // O alvo enviado pelo cliente é apenas uma referência; a mira é recalculada no servidor.
        var tr = Scene.Trace.Ray( caller.AimRay, Config.Current.Game.ReachDistance )
            .IgnoreGameObjectHierarchy( caller.GameObject ).UseHitboxes().Run();
        var door = tr.Hit ? FromHit( tr.GameObject ) : null;
        if ( !InReach( caller, door ) || door.Id != id )
        { PlayerExtensions.ChatWarn( caller, "#simple.doors.chat.aim-at-door" ); return; }
        if ( args[1] == "owner" )
        {
            if ( args.Length != 4 )
            { PlayerExtensions.ChatWarn( caller, "#simple.doors.chat.invalid-owner" ); return; }
            if ( ValidateOwnerChange( caller, door, CanAssignOwner( door ), args[2], args[3], out long owner ) && owner != door.Owner )
            {
                ApplyOwnerChange( caller, door, owner );
                PlayerExtensions.ChatSuccess( caller, "#simple.doors.chat.owner-updated" );
            }
            return;
        }
        if ( args[3] != "0" && args[3] != "1" )
        { PlayerExtensions.ChatWarn( caller, "#simple.doors.chat.invalid-request" ); return; }
        string mode = args[1];
        string access = args[2] == "-" ? "" : args[2];
        bool trade = args[3] == "1";
        if ( !SimpleDoorsSetting.Valid( mode, access, trade ) )
        { PlayerExtensions.ChatWarn( caller, "#simple.doors.chat.invalid-access" ); return; }
        var entry = new SimpleDoorsSetting();
        Scan(); entry.Key = Key( door ); entry.Mode = mode; entry.Access = access; entry.Tradeable = trade;
        if ( Resolve( entry.Key ) != door || !AccessExists( entry ) )
        { PlayerExtensions.ChatWarn( caller, "#simple.doors.chat.invalid-door-or-access" ); return; }

        bool changeOwner = args.Length == 7;
        if ( args.Length == 5 || (changeOwner && args[4] != "-") )
        {
            if ( !SimpleDoorsSetting.TryPrice( args[4], out uint price ) )
            { PlayerExtensions.ChatWarn( caller, "#simple.doors.status-invalid-price" ); return; }
            entry.Price = price;
        }

        long nextOwner = door.Owner;
        if ( changeOwner && !ValidateOwnerChange( caller, door, mode == "livre" && trade, args[5], args[6], out nextOwner ) ) return;

        var next = SimpleDoorsSetting.Decode( Encode( settings ), map );
        for ( int i = next.Count-1; i >= 0; i-- )
        {
            if ( next[i].Key != entry.Key ) continue;
            if ( !entry.Price.HasValue ) entry.Price = next[i].Price;
            next.RemoveAt( i );
        }
        next.Add( entry );
        Commit( next );
        Reconcile();
        if ( changeOwner && nextOwner != door.Owner ) ApplyOwnerChange( caller, door, nextOwner );
        Log.Info( Prefix + caller.SteamId + " | " + map + " | " + entry.Line() );
        PlayerExtensions.ChatSuccess( caller, changeOwner ? "#simple.doors.chat.settings-and-owner-saved" : "#simple.doors.chat.settings-saved" );
    }

    private bool ValidateOwnerChange( Player caller, Door door, bool eligible, string previous, string selected, out long owner )
    {
        owner = 0;
        if ( !long.TryParse( previous, out long expected ) || !long.TryParse( selected, out owner ) || owner < 0 )
        { PlayerExtensions.ChatWarn( caller, "#simple.doors.chat.invalid-owner" ); return false; }
        if ( !eligible )
        { PlayerExtensions.ChatWarn( caller, "#simple.doors.owner-unavailable" ); return false; }
        if ( door.Owner != expected )
        { PlayerExtensions.ChatWarn( caller, "#simple.doors.chat.owner-changed" ); return false; }
        if ( owner == expected || owner == 0 ) return true;

        var player = GameUtils.GetPlayerById( owner );
        if ( player == null || !player.IsValid() )
        { PlayerExtensions.ChatWarn( caller, "#simple.doors.chat.owner-offline" ); return false; }
        uint owned = 0;
        foreach ( var candidate in Scene.GetAllComponents<Door>() )
            if ( candidate.IsValid() && candidate.Tradeable && candidate.Owner == owner ) owned++;
        if ( owned >= Config.Current.Game.DoorLimit )
        { PlayerExtensions.ChatWarn( caller, "#simple.doors.chat.door-limit" ); return false; }
        return true;
    }

    private void ApplyOwnerChange( Player caller, Door door, long owner )
    {
        long previous = door.Owner;
        if ( owner != 0 ) door.Owner = owner;
        else door.ForceSell();

        OwnerByDoor[door.Id] = door.Owner;
        ownerDoors[door.Id] = door;
        Log.Info( Prefix + caller.SteamId + " | " + map + " | " + Key( door ) + " | " + LabelResolver.ResolveText( "#simple.doors.owner" ) + " " + previous + " -> " + owner );
    }
}

public sealed class SimpleDoorsHud : PanelComponent
{
    public SimpleDoorSystem SourceSystem { get; set; }
    private Panel hint, overlay, ownerMenu;
    private Label groupLabel, jobLabel, purchaseIcon, purchaseState, statusInfo;
    private Button ownerPicker;
    private TextEntry priceInput;
    private Button groupPrevious, groupNext, jobPrevious, jobNext, purchaseButton, saveButton;
    private List<string> groupNames = new List<string>();
    private List<string> groupValues = new List<string>();
    private List<string> jobNames = new List<string>();
    private List<string> jobValues = new List<string>();
    private int groupIndex, jobIndex;
    private uint initialPrice;
    private long displayedOwner, selectedOwner;
    private Door target;
    private bool opened, trade, sendFailed, ownerMenuOpen;
    private bool checkedPermission, lastPermission;

    protected override void OnTreeFirstBuilt()
    {
        Panel.StyleSheet.Load( "/scripts/ui/simple_doors.csx.scss" );
        Panel.AddClass( "simple-doors" );
        hint = Panel.AddChild<Panel>( "sd-hint" );

        var key = hint.AddChild<Dxura.RP.Game.UI.InputHint>( "sd-key" );
        key.KeyboardKey = "R";
        key.Animate = false;
        hint.AddChild<Label>( "sd-hint-text" ).Text = "#simple.doors.configure";
        hint.SetClass( "hidden", true );

        overlay = Panel.AddChild<Panel>( "sd-overlay" );
        overlay.SetClass( "hidden", true );
        var card = overlay.AddChild<Panel>( "sd-card" );
        var header = card.AddChild<Panel>( "sd-header" );
        header.AddChild<Label>( "sd-title" ).Text = "#simple.doors.configure";
        AddButton( header, "sd-close", "×", Close );

        var summary = card.AddChild<Panel>( "sd-summary" );
        var ownerCard = AddSummaryCard( summary, "sd-owner", "person", "#simple.doors.owner" );
        ownerPicker = AddButton( ownerCard, "sd-owner-picker", "#simple.doors.no-owner", ToggleOwnerMenu );
        ownerMenu = card.AddChild<Panel>( "sd-owner-menu" );
        SetOwnerMenuOpen( false );
        var priceCard = AddSummaryCard( summary, "sd-price", "attach_money", "#simple.doors.price" );
        priceInput = priceCard.AddChild<TextEntry>( "sd-price-input" );

        card.AddChild<Label>( "sd-section" ).Text = "#simple.doors.access";
        var accessCards = card.AddChild<Panel>( "sd-access-cards" );

        var groupCard = AddAccessCard( accessCards, "group", "#simple.doors.group-title" );
        var groupSelector = groupCard.AddChild<Panel>( "sd-select" );
        groupPrevious = AddButton( groupSelector, "sd-arrow", "‹", PreviousGroup );
        groupLabel = groupSelector.AddChild<Label>( "sd-selection-label" );
        groupNext = AddButton( groupSelector, "sd-arrow", "›", NextGroup );

        var jobCard = AddAccessCard( accessCards, "work", "#simple.doors.job-title" );
        var jobSelector = jobCard.AddChild<Panel>( "sd-select" );
        jobPrevious = AddButton( jobSelector, "sd-arrow", "‹", PreviousJob );
        jobLabel = jobSelector.AddChild<Label>( "sd-selection-label" );
        jobNext = AddButton( jobSelector, "sd-arrow", "›", NextJob );

        var purchase = card.AddChild<Panel>( "sd-purchase" );
        var purchaseText = purchase.AddChild<Panel>( "sd-purchase-text" );
        purchaseText.AddChild<Label>( "sd-purchase-title" ).Text = "#simple.doors.tradeable";
        purchaseState = purchaseText.AddChild<Label>( "sd-purchase-state" );
        purchaseButton = purchase.AddChild<Button>( "sd-lock" );
        purchaseButton.AddEventListener( "onclick", TogglePurchase );
        purchaseIcon = purchaseButton.AddChild<Label>( "sd-lock-icon" );
        purchaseIcon.Text = "lock";

        statusInfo = card.AddChild<Label>( "sd-status" );
        var footer = card.AddChild<Panel>( "sd-footer" );
        AddButton( footer, "sd-secondary", "#simple.doors.cancel", Close );
        saveButton = AddButton( footer, "sd-primary", "#simple.doors.save", Save );
        Log.Info( "[Simple Doors] " + LabelResolver.ResolveText( "#simple.doors.log.hud-initialized" ) );
    }

    private Panel AddSummaryCard( Panel parent, string cls, string icon, string caption )
    {
        var tile = parent.AddChild<Panel>( "sd-tile" );
        tile.AddClass( cls );
        AddIcon( tile, icon );
        var content = tile.AddChild<Panel>( "sd-tile-content" );
        content.AddChild<Label>( "sd-tile-caption" ).Text = caption;
        return content;
    }

    private Panel AddAccessCard( Panel parent, string icon, string caption )
    {
        var tile = parent.AddChild<Panel>( "sd-access-card" );
        var heading = tile.AddChild<Panel>( "sd-access-heading" );
        AddIcon( heading, icon );
        heading.AddChild<Label>( "sd-access-title" ).Text = caption;
        return tile;
    }

    private void AddIcon( Panel parent, string icon )
    {
        var badge = parent.AddChild<Panel>( "sd-icon-badge" );
        badge.AddChild<Label>( "sd-icon" ).Text = icon;
    }

    private Button AddButton( Panel parent, string cls, string text, Action action )
    {
        var button = parent.AddChild<Button>( cls );
        button.Text = text;
        button.AddEventListener( "onclick", action );
        return button;
    }

    private void Open( Door door )
    {
        if ( overlay == null || door == null || !door.IsValid() ) return;
        target = door;

        groupNames.Clear(); groupValues.Clear();
        jobNames.Clear(); jobValues.Clear();
        groupNames.Add( "#simple.doors.no-group" ); groupValues.Add( "" );
        jobNames.Add( "#simple.doors.no-job" ); jobValues.Add( "" );

        if ( Config.Current.Game.JobsEnabled )
        {
            if ( GameModeJobs.AllGroups != null )
            {
                foreach ( var group in GameModeJobs.AllGroups )
                {
                    if ( group == null ) continue;
                    groupNames.Add( group.Name );
                    groupValues.Add( group.Id.ToString() );
                }
            }
            if ( GameModeJobs.All != null )
            {
                foreach ( var job in GameModeJobs.All )
                {
                    if ( job == null ) continue;
                    jobNames.Add( job.Name );
                    jobValues.Add( job.Id.ToString() );
                }
            }
        }

        string groupId = "";
        string jobId = "";
        if ( Config.Current.Game.JobsEnabled && door.OwnerGroup != null )
            groupId = door.OwnerGroup.Id.ToString();
        else if ( !string.IsNullOrWhiteSpace( door.OwnerGroupIdentifier ) )
            groupId = "invalido";

        if ( Config.Current.Game.JobsEnabled && door.OwnerJob != null )
            jobId = door.OwnerJob.Id.ToString();
        else if ( !string.IsNullOrWhiteSpace( door.OwnerJobIdentifier ) )
            jobId = "invalido";

        groupIndex = FindSelection( groupNames, groupValues, groupId );
        jobIndex = FindSelection( jobNames, jobValues, jobId );

        trade = door.Tradeable;
        initialPrice = door.Price;
        priceInput.Text = initialPrice.ToString();
        saveButton.Text = "#simple.doors.save";
        ResetOwnerPicker( door.Owner );
        sendFailed = false;
        opened = true;
        Panel.SetClass( "editor-open", true );
        overlay.SetClass( "hidden", false );
        hint.SetClass( "hidden", true );
        RefreshSelection();
        SetNativeHintsVisible( false );
        Log.Info( "[Simple Doors] " + LabelResolver.ResolveText( "#simple.doors.log.editor-opened" ) + " | " + door.Id );
    }

    private int FindSelection( List<string> names, List<string> values, string value )
    {
        for ( int i = 0; i < values.Count; i++ )
            if ( values[i] == value ) return i;

        // Preserve a missing reference until an administrator explicitly changes it.
        names.Add( "#simple.doors.reference-unavailable" );
        values.Add( "invalido" );
        return values.Count - 1;
    }

    private void SetNativeHintsVisible( bool visible )
    {
        foreach ( var hud in Scene.GetAllComponents<Dxura.RP.Game.UI.HUD>() )
        {
            if ( hud.Panel == null ) continue;
            foreach ( var child in hud.Panel.Descendants )
            {
                if ( child is Dxura.RP.Game.UI.PressHint || child is Dxura.RP.Game.UI.Crosshair )
                    child.Style.Set( "opacity", visible ? "1" : "0" );
            }
        }
    }

    private void ResetOwnerPicker( long owner )
    {
        displayedOwner = owner;
        selectedOwner = owner;
        ownerPicker.Text = OwnerLabel( owner );
        SetOwnerMenuOpen( false );
    }

    private string OwnerLabel( long id )
    {
        if ( id == 0 ) return "#simple.doors.no-owner";
        var player = GameUtils.GetPlayerById( id );
        return player != null && player.IsValid() ? player.DisplayName + " (" + id + ")" : id.ToString();
    }

    private void SetOwnerMenuOpen( bool visible )
    {
        ownerMenuOpen = visible;
        ownerMenu.SetClass( "open", visible );
        ownerPicker.Icon = visible ? "expand_less" : "expand_more";
    }

    private void ToggleOwnerMenu()
    {
        if ( !opened ) return;
        if ( ownerMenuOpen ) { SetOwnerMenuOpen( false ); return; }
        ShowOwnerMenu();
    }

    private bool CanPickOwner() => trade && !Restricted() && SelectionValid();

    private void ShowOwnerMenu()
    {
        ownerMenu.DeleteChildren( true );
        if ( !CanPickOwner() )
        {
            ownerMenu.AddChild<Label>( "sd-owner-unavailable" ).Text = "#simple.doors.owner-unavailable";
            SetOwnerMenuOpen( true );
            return;
        }
        AddOwnerChoice( 0, "#simple.doors.no-owner" );
        var added = new HashSet<long>();
        foreach ( var player in Scene.GetAllComponents<Player>() )
        {
            if ( !player.IsValid() || player.SteamId <= 0 || !added.Add( player.SteamId ) ) continue;
            AddOwnerChoice( player.SteamId, player.DisplayName + " (" + player.SteamId + ")" );
        }
        if ( displayedOwner > 0 && !added.Contains( displayedOwner ) ) AddOwnerChoice( displayedOwner, OwnerLabel( displayedOwner ) );
        SetOwnerMenuOpen( true );
        Log.Info( "[Simple Doors] " + LabelResolver.ResolveText( "#simple.doors.log.owner-picker-opened" ) +
            " | " + added.Count + " " + LabelResolver.ResolveText( "#simple.doors.log.online-players" ) );
    }

    private void AddOwnerChoice( long owner, string label )
    {
        Action select = () => SelectOwner( owner, label );
        var choice = AddButton( ownerMenu, "sd-owner-choice", label, select );
        choice.SetClass( "selected", owner == selectedOwner );
    }

    private void SelectOwner( long owner, string label )
    {
        if ( !CanPickOwner() ) return;
        selectedOwner = owner;
        ownerPicker.Text = label;
        sendFailed = false;
        SetOwnerMenuOpen( false );
        RefreshControls();
    }

    private bool CanEdit()
    {
        return opened && target != null && target.IsValid();
    }

    private bool SelectionValid()
    {
        if ( groupIndex < 0 || groupIndex >= groupValues.Count || jobIndex < 0 || jobIndex >= jobValues.Count )
            return false;
        if ( groupValues[groupIndex] == "invalido" || jobValues[jobIndex] == "invalido" )
            return false;
        return groupIndex == 0 || jobIndex == 0;
    }

    private bool Restricted()
    {
        return groupIndex != 0 || jobIndex != 0;
    }

    private void PreviousGroup() { ChangeGroup( -1 ); }
    private void NextGroup() { ChangeGroup( 1 ); }
    private void PreviousJob() { ChangeJob( -1 ); }
    private void NextJob() { ChangeJob( 1 ); }

    private void ChangeGroup( int step )
    {
        if ( !CanEdit() || groupValues.Count < 2 ) return;
        groupIndex = (groupIndex + step + groupValues.Count) % groupValues.Count;
        // Existing persistence accepts one restriction at a time.
        if ( groupIndex != 0 && groupValues[groupIndex] != "invalido" ) jobIndex = 0;
        sendFailed = false;
        RefreshSelection();
    }

    private void ChangeJob( int step )
    {
        if ( !CanEdit() || jobValues.Count < 2 ) return;
        jobIndex = (jobIndex + step + jobValues.Count) % jobValues.Count;
        if ( jobIndex != 0 && jobValues[jobIndex] != "invalido" ) groupIndex = 0;
        sendFailed = false;
        RefreshSelection();
    }

    private void RefreshSelection()
    {
        groupLabel.Text = groupNames[groupIndex];
        jobLabel.Text = jobNames[jobIndex];
        if ( Restricted() ) trade = false;
        RefreshOwnerAvailability();
        RefreshControls();
    }

    private void TogglePurchase()
    {
        if ( !CanEdit() || !SelectionValid() || Restricted() ) return;
        trade = !trade;
        sendFailed = false;
        RefreshOwnerAvailability();
        RefreshControls();
    }

    private void RefreshOwnerAvailability()
    {
        bool wasOpen = ownerMenuOpen;
        if ( !CanPickOwner() && selectedOwner != displayedOwner ) ResetOwnerPicker( displayedOwner );
        if ( wasOpen ) ShowOwnerMenu();
    }

    private void RefreshControls()
    {
        if ( target == null || !target.IsValid() ) return;
        bool ownerChanged = selectedOwner != displayedOwner;
        bool validPrice = SimpleDoorsSetting.TryPrice( priceInput.Text, out uint price );
        bool valid = SelectionValid();
        bool restricted = Restricted();
        bool forSale = trade && !restricted && valid;
        groupPrevious.Disabled = groupValues.Count < 2;
        groupNext.Disabled = groupValues.Count < 2;
        jobPrevious.Disabled = jobValues.Count < 2;
        jobNext.Disabled = jobValues.Count < 2;
        purchaseButton.Disabled = restricted || !valid;
        purchaseIcon.Text = forSale ? "lock_open" : "lock";
        purchaseButton.SetClass( "enabled", forSale );
        purchaseState.Text = forSale ? "#simple.doors.enabled" : "#simple.doors.disabled";
        purchaseState.SetClass( "enabled", forSale );
        priceInput.SetClass( "invalid", !validPrice );
        saveButton.Disabled = !valid || !validPrice || (ownerChanged && !forSale);

        string status = "";
        if ( sendFailed ) status = "#simple.doors.status-chat-unavailable";
        else if ( !validPrice ) status = "#simple.doors.status-invalid-price";
        else if ( !valid && groupIndex != 0 && jobIndex != 0 ) status = "#simple.doors.status-exclusive";
        else if ( !valid ) status = "#simple.doors.status-invalid";
        else if ( restricted ) status = "#simple.doors.status-restricted";

        statusInfo.Text = status;
        statusInfo.SetClass( "sd-unused", status == "" );
    }

    private void Save()
    {
        var p = Player.Local;
        if ( !opened || SourceSystem == null || !SourceSystem.IsValid() || !SourceSystem.CanManage( p ) ||
            !SimpleDoorSystem.InReach( p, target ) ) { Close(); return; }
        if ( !SelectionValid() || !SimpleDoorsSetting.TryPrice( priceInput.Text, out uint price ) ) return;
        bool ownerChanged = selectedOwner != displayedOwner;
        if ( ownerChanged && !CanPickOwner() ) return;

        string mode = "livre";
        string access = "-";
        if ( groupIndex != 0 )
        {
            mode = "grupo"; access = groupValues[groupIndex];
        }
        else if ( jobIndex != 0 )
        {
            mode = "cargo"; access = jobValues[jobIndex];
        }
        if ( mode != "livre" && !SimpleDoorsSetting.Valid( mode, access, false ) ) return;

        var args = new List<string> { target.Id.ToString(), mode, access, mode == "livre" && trade ? "1" : "0" };
        if ( ownerChanged )
        {
            args.Add( price != initialPrice ? price.ToString() : "-" );
            args.Add( displayedOwner.ToString() );
            args.Add( selectedOwner.ToString() );
        }
        else if ( price != initialPrice ) args.Add( price.ToString() );
        sendFailed = !SendCommand( args.ToArray() );
        if ( !sendFailed && !ownerChanged ) { Close(); return; }
        RefreshControls();
    }

    private bool SendCommand( string[] args )
    {
        foreach ( var chat in Scene.GetAllComponents<Dxura.RP.Game.Chat>() )
        {
            if ( !chat.IsValid() ) continue;
            chat.ExecuteCommandHost( "simpledoors", args );
            return true;
        }
        return false;
    }

    private void Close()
    {
        if ( !opened ) return;
        if ( ownerMenu != null ) SetOwnerMenuOpen( false );
        opened = false; target = null;
        if ( priceInput != null ) priceInput.Blur();
        if ( overlay != null ) overlay.SetClass( "hidden", true );
        if ( Panel != null ) Panel.SetClass( "editor-open", false );
        SetNativeHintsVisible( true );
    }

    protected override void OnUpdate()
    {
        if ( hint == null ) return;
        if ( ownerMenu == null || ownerPicker == null || ownerMenu.Parent == ownerPicker.Parent ||
            saveButton == null || saveButton.Parent.ChildrenCount != 2 ||
            priceInput == null || priceInput.Parent.ChildrenCount != 2 )
        {
            Close();
            Panel.DeleteChildren( true );
            OnTreeFirstBuilt();
        }
        var player = Player.Local;
        bool permitted = SourceSystem != null && SourceSystem.IsValid() && SourceSystem.CanManage( player );
        if ( SourceSystem != null && SourceSystem.IsValid() && SourceSystem.IsConfigured && player != null && player.IsValid() && !player.IsDead && (!checkedPermission || lastPermission != permitted) )
        {
            checkedPermission = true; lastPermission = permitted;
            Log.Info( "[Simple Doors] " + LabelResolver.ResolveText( "#simple.doors.log.permission" ) + " " +
                SourceSystem.PermissionId + " | " + LabelResolver.ResolveText( "#simple.doors.log.permission-granted" ) + ": " + permitted );
        }
        if ( opened )
        {
            if ( !permitted || !SimpleDoorSystem.InReach( player, target ) ||
                (!priceInput.HasFocus && Input.Keyboard.Pressed( "R" )) || Input.EscapePressed ) { Close(); return; }
            if ( displayedOwner != target.Owner ) ResetOwnerPicker( target.Owner );
            RefreshControls();
            return;
        }
        Door door = null;
        if ( permitted && player.CachedEyeTrace.Hit )
            door = SimpleDoorSystem.FromHit( player.CachedEyeTrace.GameObject );

        bool canOpen = permitted && door != null && SimpleDoorSystem.InReach( player, door ) && !Input.MouseCursorVisible;
        hint.SetClass( "hidden", !canOpen );
        if ( canOpen && Input.Keyboard.Pressed( "R" ) ) Open( door );
    }

    protected override void OnDestroy()
    {
        Close();
        base.OnDestroy();
    }
}
