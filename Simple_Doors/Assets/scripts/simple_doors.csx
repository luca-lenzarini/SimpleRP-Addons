using System;
using System.Collections.Generic;
using System.Linq;
using Sandbox;
using Sandbox.UI;
using Dxura.RP.Game;
using Dxura.RP.Shared;

Log.Info( "[Simple Doors] v0.2.7 | CSX carregado" );

// A configuração do portal continua usando o mesmo sistema e a mesma permissão.
public sealed class SimpleDoorsOptions
{
    public string MapKey { get; set; } = "";
}

// Cada registro representa uma única porta. Nenhum proprietário ou preço é persistido.
public sealed class SimpleDoorsSetting
{
    public string Key = "";
    public string Mode = "livre";
    public string Access = "";
    public bool Tradeable;
    public string Wire() => Mode + "|" + Access + "|" + (Tradeable ? "1" : "0");
    public string Line() => Key + "|" + Wire();

    public static bool Valid( string mode, string access, bool trade )
    {
        if ( mode == "livre" ) return access == "";
        if ( mode != "cargo" && mode != "grupo" ) return false;
        return !trade && Guid.TryParse( access, out Guid id ) && id != Guid.Empty;
    }

    public static string FileName( string id )
    {
        string file = "simple_doors_";
        foreach ( char c in id )
            file += (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') ? c.ToString() : "_" + ((int)c).ToString("x4");
        if ( file.Length > 190 ) throw new Exception( "Use um MapKey mais curto." );
        return file + ".txt";
    }

    public static List<SimpleDoorsSetting> Decode( string data, string map )
    {
        var lines = data.Replace( "\r", "" ).Split( '\n' );
        var result = new List<SimpleDoorsSetting>();
        var used = new HashSet<string>();
        if ( lines.Length < 2 || lines[0] != "SRP2|" + map )
            throw new Exception( "Arquivo de outro mapa ou versão." );
        for ( int i = 1; i < lines.Length - 1; i++ )
        {
            var f = lines[i].Split( '|' );
            if ( f.Length != 4 || !ValidKey( f[0] ) || !used.Add( f[0] ) ||
                (f[3] != "0" && f[3] != "1") || !Valid( f[1], f[2], f[3] == "1" ) )
                throw new Exception( "Cadastro inválido na linha " + (i+1) );
            var entry = new SimpleDoorsSetting();
            entry.Key = f[0]; entry.Mode = f[1]; entry.Access = f[2]; entry.Tradeable = f[3] == "1";
            result.Add( entry );
        }
        if ( lines[lines.Length-1] != "FIM|" + result.Count ) throw new Exception( "Arquivo incompleto." );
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
    public void Save( Door door )
    {
        trade = door.Tradeable; job = door.OwnerJobIdentifier; group = door.OwnerGroupIdentifier;
    }
    public void Restore( Door door )
    {
        // Nunca retirar o acesso/possibilidade de venda de um comprador atual.
        if ( door.Owner != 0 ) return;
        door.Tradeable = trade; door.OwnerJobIdentifier = job; door.OwnerGroupIdentifier = group;
    }
}

// Transporte nativo do DXRP. O RPC de Chat identifica o jogador que chamou o comando.
public sealed class SimpleDoorsCommand : ICommand
{
    public string Command => "simpledoors";
    public string Help => "Internal Simple Doors management command (R).";
    public bool IsUsableWhileDead => false;
    public string[] RequiredPermissionIds => new string[] { SimpleDoorSystem.ManagePermission };
    public bool ExecuteHost( Player caller, string[] args, string raw )
    {
        if ( !Networking.IsHost || !caller.IsValid() || caller.IsDead || caller.SteamId <= 0 ) return false;
        var sys = SimpleDoorSystem.FindCurrent();
        if ( sys == null || !sys.IsValid() ) { PlayerExtensions.ChatWarn( caller, "Editor de portas indisponível." ); return true; }
        try { sys.ConfigureDoor( caller, args ); }
        catch ( Exception ex )
        {
            Log.Warning( "[Simple Doors] " + ex.Message );
            PlayerExtensions.ChatWarn( caller, "Não foi possível salvar. Confira o console do servidor." );
        }
        return true;
    }
}

public sealed class SimpleDoorSystem : BaseSystem, IGameEvents
{
    private const string Prefix = "[Simple Doors] ";
    public const string ManagePermission = "simple-doors.manage";
    [Sync( SyncFlags.FromHost )] public NetDictionary<Guid,string> StateByDoor { get; set; } = new NetDictionary<Guid,string>();
    private SimpleDoorsOptions options = new SimpleDoorsOptions();
    private List<SimpleDoorsSetting> settings = new List<SimpleDoorsSetting>();
    private Dictionary<string,Door> doors = new Dictionary<string,Door>();
    private Dictionary<Guid,Door> bound = new Dictionary<Guid,Door>();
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
        options = Context.GetConfig<SimpleDoorsOptions>() ?? new SimpleDoorsOptions();
        if ( Networking.IsHost ) Log.Info( Prefix + "v0.2.7 | Editor de portas individuais | R" );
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
                return m.MapName.Trim().ToLowerInvariant() + ":" + (options.MapKey ?? "");
            }
        }
        if ( !string.IsNullOrWhiteSpace( options.MapKey ) ) return "local:" + options.MapKey;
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
                Log.Info( Prefix + "Using existing legacy door configuration: " + path );
            }
            storagePath = path;
            if ( FileSystem.Data.FileExists( path ) )
            {
                saved = FileSystem.Data.ReadAllText( path );
                settings = SimpleDoorsSetting.Decode( saved, id );
            }
            Scan(); ready = true;
            Log.Info( Prefix + map + " | " + settings.Count + " portas configuradas | data/" + path );
        }
        catch ( Exception ex ) { Log.Warning( Prefix + "Cadastro bloqueado. " + ex.Message ); }
    }

    private void Commit( List<SimpleDoorsSetting> next )
    {
        if ( string.IsNullOrWhiteSpace( storagePath ) ) throw new Exception( "Door storage is not initialized." );
        string path = storagePath;
        string data = Encode( next );
        var verified = SimpleDoorsSetting.Decode( data, map );
        var disk = FileSystem.Data.FileExists( path ) ? FileSystem.Data.ReadAllText( path ) : "";
        if ( disk != saved ) throw new Exception( "Arquivo mudou no disco. Recarregue o mapa." );
        if ( saved != "" )
        {
            FileSystem.Data.WriteAllText( path + ".bak.txt", saved );
            if ( FileSystem.Data.ReadAllText( path + ".bak.txt" ) != saved )
                throw new Exception( "Não foi possível verificar o backup." );
        }
        FileSystem.Data.WriteAllText( path, data );
        if ( FileSystem.Data.ReadAllText( path ) != data ) throw new Exception( "Não foi possível verificar a gravação." );
        saved = data; settings = verified;
    }

    private void Remember( Door d )
    {
        if ( originals.ContainsKey( d.Id ) ) return;
        var old = new SimpleDoorsOriginal(); old.Save( d );
        originals.Add( d.Id, old ); bound.Add( d.Id, d );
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
               d.Tradeable == s.Tradeable;
    }

    private static void Apply( Door d, string mode, string access, bool trade )
    {
        d.OwnerJobIdentifier = mode == "cargo" ? access : "";
        d.OwnerGroupIdentifier = mode == "grupo" ? access : "";
        d.Tradeable = trade;
    }

    private void Reconcile()
    {
        if ( !Networking.IsHost || !ready ) return;
        var keep = new HashSet<Guid>();
        foreach ( var s in settings )
        {
            var d = Resolve( s.Key );
            if ( !d.IsValid() || !AccessExists( s ) ) continue;
            // Se alguém comprou a porta, não confisque nem altere suas condições de venda.
            if ( d.Owner != 0 && !Matches( d, s ) )
            {
                if ( bound.ContainsKey( d.Id ) ) keep.Add( d.Id );
                if ( tick % 30 == 1 ) Log.Warning( Prefix + "Configuração adiada: porta ocupada " + s.Key );
                continue;
            }
            Remember( d ); keep.Add( d.Id );
            if ( !Matches( d, s ) ) Apply( d, s.Mode, s.Access, s.Tradeable );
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
            var f = pair.Value.Split( '|' );
            if ( f.Length != 3 || (f[2] != "1" && f[2] != "0") || !SimpleDoorsSetting.Valid( f[0], f[1], f[2] == "1" ) ) continue;
            Remember( d ); Apply( d, f[0], f[1], f[2] == "1" ); last[pair.Key] = pair.Value;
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
                Log.Info( Prefix + "Aguardando mapa carregado ou MapKey para cena local (Flat)." );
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
        // Em servidor dedicado não existe Player.Local. Evita o tipo Application, indisponível no CSX.
        if ( Player.Local != null && Player.Local.IsValid() && (hud == null || !hud.IsValid()) )
        {
            hud = new GameObject( true, "Simple Doors | Door Manager" );
            hud.NetworkMode = NetworkMode.Never;
            hud.AddComponent<ScreenPanel>().ZIndex = 80;
            hud.AddComponent<SimpleDoorsHud>().SourceSystem = this;
            Log.Info( Prefix + "HUD criado para o jogador local." );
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
            if ( caller.IsValid() ) PlayerExtensions.ChatWarn( caller, "Sem permissão para administrar portas." );
            return;
        }
        if ( args.Length != 4 || !Guid.TryParse( args[0], out Guid id ) || (args[3] != "0" && args[3] != "1") )
        { PlayerExtensions.ChatWarn( caller, "Solicitação inválida." ); return; }
        if ( !ready || map != MapId() )
        { PlayerExtensions.ChatWarn( caller, "Mapa indisponível. Confira MapKey e o console." ); return; }

        // O alvo enviado pelo cliente é apenas uma referência; a mira é recalculada no servidor.
        var tr = Scene.Trace.Ray( caller.AimRay, Config.Current.Game.ReachDistance )
            .IgnoreGameObjectHierarchy( caller.GameObject ).UseHitboxes().Run();
        var door = tr.Hit ? FromHit( tr.GameObject ) : null;
        if ( !InReach( caller, door ) || door.Id != id )
        { PlayerExtensions.ChatWarn( caller, "Mire novamente na mesma porta e aproxime-se." ); return; }
        if ( door.Owner != 0 )
        { PlayerExtensions.ChatWarn( caller, "A porta está ocupada. A edição foi cancelada." ); return; }

        string mode = args[1];
        string access = args[2] == "-" ? "" : args[2];
        bool trade = args[3] == "1";
        if ( !SimpleDoorsSetting.Valid( mode, access, trade ) )
        { PlayerExtensions.ChatWarn( caller, "Configuração inválida. Portas restritas não ficam à venda." ); return; }
        var entry = new SimpleDoorsSetting();
        Scan(); entry.Key = Key( door ); entry.Mode = mode; entry.Access = access; entry.Tradeable = trade;
        if ( Resolve( entry.Key ) != door || !AccessExists( entry ) )
        { PlayerExtensions.ChatWarn( caller, "Porta ambígua ou cargo/grupo inválido." ); return; }

        // O registro de uma porta nunca altera outras portas nem o preço/proprietário.
        var next = SimpleDoorsSetting.Decode( Encode( settings ), map );
        for ( int i = next.Count-1; i >= 0; i-- )
            if ( next[i].Key == entry.Key ) next.RemoveAt( i );
        next.Add( entry );
        Commit( next );
        Reconcile();
        Log.Info( Prefix + caller.SteamId + " | " + map + " | " + entry.Line() );
        PlayerExtensions.ChatSuccess( caller, "Configuração da porta salva." );
    }
}

public sealed class SimpleDoorsHud : PanelComponent
{
    public SimpleDoorSystem SourceSystem { get; set; }
    private Panel hint, overlay;
    private Label ownerInfo, priceInfo, groupLabel, jobLabel, purchaseIcon, purchaseState, statusInfo;
    private Button groupPrevious, groupNext, jobPrevious, jobNext, purchaseButton, saveButton;
    private List<string> groupNames = new List<string>();
    private List<string> groupValues = new List<string>();
    private List<string> jobNames = new List<string>();
    private List<string> jobValues = new List<string>();
    private int groupIndex, jobIndex;
    private Door target;
    private bool opened, trade, sendFailed;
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
        ownerInfo = AddSummaryCard( summary, "sd-owner", "person", "#simple.doors.owner" );
        priceInfo = AddSummaryCard( summary, "sd-price", "attach_money", "#simple.doors.price" );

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
        Log.Info( "[Simple Doors] HUD inicializado." );
    }

    private Label AddSummaryCard( Panel parent, string cls, string icon, string caption )
    {
        var tile = parent.AddChild<Panel>( "sd-tile" );
        tile.AddClass( cls );
        AddIcon( tile, icon );
        var content = tile.AddChild<Panel>( "sd-tile-content" );
        var value = content.AddChild<Label>( "sd-tile-value" );
        content.AddChild<Label>( "sd-tile-caption" ).Text = caption;
        return value;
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
        sendFailed = false;
        RefreshDoorInfo( door );
        opened = true;
        Panel.SetClass( "editor-open", true );
        overlay.SetClass( "hidden", false );
        hint.SetClass( "hidden", true );
        RefreshSelection();
        SetNativeHintsVisible( false );
        Log.Info( "[Simple Doors] Editor aberto | " + door.Id );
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

    private void RefreshDoorInfo( Door door )
    {
        ownerInfo.Text = OwnerName( door );
        priceInfo.Text = "$" + door.Price;
    }

    private string OwnerName( Door d )
    {
        if ( d.Owner == 0 ) return "#simple.doors.no-owner";
        var owner = GameUtils.GetPlayerById( d.Owner );
        return owner != null && owner.IsValid()
            ? owner.DisplayName + " (" + d.Owner + ")"
            : d.Owner.ToString();
    }

    private bool CanEdit()
    {
        return opened && target != null && target.IsValid() && target.Owner == 0;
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
        RefreshControls();
    }

    private void TogglePurchase()
    {
        if ( !CanEdit() || !SelectionValid() || Restricted() ) return;
        trade = !trade;
        sendFailed = false;
        RefreshControls();
    }

    private void RefreshControls()
    {
        if ( target == null || !target.IsValid() ) return;
        bool occupied = target.Owner != 0;
        bool valid = SelectionValid();
        bool restricted = Restricted();
        bool forSale = trade && !restricted && valid;
        groupPrevious.Disabled = occupied || groupValues.Count < 2;
        groupNext.Disabled = occupied || groupValues.Count < 2;
        jobPrevious.Disabled = occupied || jobValues.Count < 2;
        jobNext.Disabled = occupied || jobValues.Count < 2;
        purchaseButton.Disabled = occupied || restricted || !valid;
        purchaseIcon.Text = forSale ? "lock_open" : "lock";
        purchaseButton.SetClass( "enabled", forSale );
        purchaseState.Text = forSale ? "#simple.doors.enabled" : "#simple.doors.disabled";
        purchaseState.SetClass( "enabled", forSale );
        saveButton.Disabled = occupied || !valid;

        string status = "";
        if ( sendFailed ) status = "#simple.doors.status-chat-unavailable";
        else if ( occupied ) status = "#simple.doors.status-occupied";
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
            !SimpleDoorSystem.InReach( p, target ) || target.Owner != 0 ) { Close(); return; }
        if ( !SelectionValid() ) return;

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

        foreach ( var chat in Scene.GetAllComponents<Dxura.RP.Game.Chat>() )
        {
            if ( !chat.IsValid() ) continue;
            chat.ExecuteCommandHost( "simpledoors", target.Id.ToString(), mode, access, mode == "livre" && trade ? "1" : "0" );
            Close();
            return;
        }
        sendFailed = true;
        RefreshControls();
    }

    private void Close()
    {
        if ( !opened ) return;
        opened = false; target = null;
        if ( overlay != null ) overlay.SetClass( "hidden", true );
        if ( Panel != null ) Panel.SetClass( "editor-open", false );
        SetNativeHintsVisible( true );
    }

    protected override void OnUpdate()
    {
        if ( hint == null ) return;
        var player = Player.Local;
        bool permitted = SourceSystem != null && SourceSystem.IsValid() && SourceSystem.CanManage( player );
        if ( SourceSystem != null && SourceSystem.IsValid() && SourceSystem.IsConfigured && player != null && player.IsValid() && !player.IsDead && (!checkedPermission || lastPermission != permitted) )
        {
            checkedPermission = true; lastPermission = permitted;
            Log.Info( "[Simple Doors] Permissao " + SourceSystem.PermissionId + " | autorizado: " + permitted );
        }
        if ( opened )
        {
            if ( !permitted || !SimpleDoorSystem.InReach( player, target ) ||
                Input.Keyboard.Pressed( "R" ) || Input.EscapePressed ) { Close(); return; }
            RefreshDoorInfo( target );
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