using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Sandbox;
using Sandbox.UI;
using Dxura.RP.Game;
using Dxura.RP.Shared;

Log.Info( "[SimpleRP Properties] v0.1.2 | CSX carregado" );

public sealed class SrpPropertyOptions
{
    public int RefundPercent { get; set; } = 0;
    public int MaxDoorsPerProperty { get; set; } = 16;
    public bool ShowName { get; set; } = true;
    public bool LockRestrictedOnLoad { get; set; } = true;
    public string MapKey { get; set; } = "";
    public string[] AdminSteamIds { get; set; } = new string[0];
}

// Uma linha por imóvel. A primeira chave é a entrada. Nunca salvar SteamIDs de donos no mapa.
public sealed class SrpBuilding
{
    public string Title = "";
    public string Mode = "venda";
    public string Access = "";
    public uint Price;
    public List<string> Keys = new List<string>();
    public string Main => Keys[0];
    public string Line() => Title + "|" + Mode + "|" + Access + "|" + Price + "|" + string.Join( ";", Keys.ToArray() );

    public static bool Clean( string s )
    {
        if ( string.IsNullOrWhiteSpace( s ) || s.Length > 48 ) return false;
        foreach ( char c in s )
            if ( !char.IsLetterOrDigit( c ) && !" .-_()ºª".Contains( c ) ) return false;
        return true;
    }

    public static string FileName( string id )
    {
        string file = "simplerp_properties_";
        foreach ( char c in id )
            file += (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') ? c.ToString() : "_" + ((int)c).ToString("x4");
        if ( file.Length > 190 ) throw new Exception( "Use um MapKey mais curto." );
        return file + ".txt";
    }

    public static uint Refund( uint paid, int percent )
    {
        if ( percent <= 0 || percent > 100 || paid > 10000000 ) return 0;
        return paid * (uint)percent / 100;
    }

    public static List<SrpBuilding> Decode( string data, string map )
    {
        string[] lines = data.Replace( "\r", "" ).Split( '\n' );
        var result = new List<SrpBuilding>();
        var used = new HashSet<string>();
        if ( lines.Length < 2 || lines[0] != "SRP1|" + map )
            throw new Exception( "Arquivo de outro mapa ou versão." );
        for ( int i = 1; i < lines.Length - 1; i++ )
        {
            var f = lines[i].Split( '|' );
            if ( f.Length != 5 || !Clean( f[0] ) ) throw new Exception( "Cadastro inválido na linha " + (i+1) );
            var b = new SrpBuilding();
            b.Title = f[0]; b.Mode = f[1]; b.Access = f[2]; b.Price = uint.Parse( f[3] );
            if ( b.Mode == "venda" || b.Mode == "publica" )
            {
                if ( b.Access != "" || b.Price > 10000000 || (b.Mode == "venda") != (b.Price > 0) )
                    throw new Exception( "Preço inválido." );
            }
            else if ( (b.Mode != "cargo" && b.Mode != "grupo") || b.Price != 0 || Guid.Parse( b.Access ) == Guid.Empty )
                throw new Exception( "Acesso inválido." );
            foreach ( var key in f[4].Split( ';' ) )
            {
                if ( string.IsNullOrEmpty( key ) || !used.Add( key ) || b.Keys.Count >= 64 )
                    throw new Exception( "Porta duplicada, ausente ou excedente." );
                b.Keys.Add( key );
            }
            result.Add( b );
        }
        if ( lines[lines.Length-1] != "FIM|" + result.Count ) throw new Exception( "Arquivo incompleto." );
        return result;
    }
}

public sealed class SrpOriginalDoor
{
    public bool Trade, Locked, Overlay;
    public uint Price;
    public string Job, Group;
    public void Save( Door d )
    {
        Trade = d.Tradeable; Locked = d.Locked; Overlay = d.ContextOverlay;
        Price = d.Price; Job = d.OwnerJobIdentifier; Group = d.OwnerGroupIdentifier;
    }
    public void Restore( Door d, bool dependent )
    {
        if ( dependent ) d.Owner = 0;
        d.Tradeable = Trade; d.ContextOverlay = Overlay; d.Price = Price;
        d.OwnerJobIdentifier = Job; d.OwnerGroupIdentifier = Group;
        if ( d.Owner == 0 ) d.Locked = Locked;
    }
}

public sealed class SrpPropertyCommand : ICommand
{
    public string Command => "imovel";
    public string Help => "Mire numa porta e use /imovel ou /imovel ajuda";
    public bool IsUsableWhileDead => false;
    public bool ExecuteHost( Player caller, string[] args, string raw )
    {
        if ( !Networking.IsHost || !caller.IsValid() || caller.SteamId <= 0 || caller.IsDead ) return false;
        var sys = SimpleRPPropertiesSystem.FindCurrent();
        if ( !sys.IsValid() ) { PlayerExtensions.ChatWarn( caller, "Ative Imóveis e portas no gamemode." ); return true; }
        try { sys.Run( caller, args ); }
        catch ( Exception ex )
        {
            Log.Warning( "[SimpleRP Properties] " + ex.Message );
            PlayerExtensions.ChatWarn( caller, "Não foi possível concluir. Confira o console do servidor." );
        }
        return true;
    }
}

public sealed class SimpleRPPropertiesSystem : BaseSystem, IGameEvents
{
    // O Breen não aceita campos estáticos mutáveis. Resolva a cena a cada comando.
    public static SimpleRPPropertiesSystem FindCurrent()
    {
        var scene = Sandbox.Game.ActiveScene;
        if ( scene == null ) return null;
        foreach ( var system in scene.GetAllComponents<SimpleRPPropertiesSystem>() )
            if ( system.IsValid() && system.IsConfigured ) return system;
        return null;
    }
    [Sync( SyncFlags.FromHost )] public NetDictionary<Guid,string> StateByDoor { get; set; } = new NetDictionary<Guid,string>();
    private SrpPropertyOptions options = new SrpPropertyOptions();
    private List<SrpBuilding> buildings = new List<SrpBuilding>();
    private Dictionary<string,Door> doors = new Dictionary<string,Door>();
    private Dictionary<long,string> selection = new Dictionary<long,string>();
    private Dictionary<Guid,SrpOriginalDoor> originals = new Dictionary<Guid,SrpOriginalDoor>();
    private Dictionary<Guid,Door> bound = new Dictionary<Guid,Door>();
    private Dictionary<Guid,string> last = new Dictionary<Guid,string>();
    private Dictionary<Guid,long> paidBy = new Dictionary<Guid,long>();
    private Dictionary<Guid,uint> refunds = new Dictionary<Guid,uint>();
    private HashSet<Guid> pending = new HashSet<Guid>();
    private HashSet<long> buyers = new HashSet<long>();
    private string map = "", saved = "";
    private bool ready;
    private int tick;
    private bool warnedNoMap;
    private GameObject hud;
    private const string Prefix = "[SimpleRP Properties] ";

    protected override void OnSystemConfigured()
    {
        options = Context.GetConfig<SrpPropertyOptions>() ?? new SrpPropertyOptions();
        if ( Networking.IsHost )
            Log.Info( Prefix + "v0.1.2 | Sistema ativo | /imovel ajuda | Reembolso " + Percent() + "%" );
    }

    private int Percent() => options.RefundPercent >= 0 && options.RefundPercent <= 100 ? options.RefundPercent : 0;

    private bool Manager( Player p )
    {
        if ( options.AdminSteamIds != null )
            foreach ( var id in options.AdminSteamIds ) if ( id == p.SteamId.ToString() ) return true;
        return RankSystem.HasPermission( p.SteamId, "manage" );
    }

    public static Door FromHit( GameObject go )
    {
        if ( !go.IsValid() ) return null;
        var part = go.GetComponentInParent<DoorPart>();
        if ( part.IsValid() && part.ParentDoor.IsValid() ) return part.ParentDoor;
        return go.GetComponentInParent<Door>();
    }

    private static bool Usable( Door d )
    {
        return d.IsValid() && !d.PartOnly && !d.GameObject.GetComponentInParent<BaseEntity>().IsValid();
    }

    private static string Key( Door d )
    {
        var v = d.WorldPosition;
        return (int)MathF.Round(v.x * 4) + "," + (int)MathF.Round(v.y * 4) + "," + (int)MathF.Round(v.z * 4) + "," + (int)d.Type;
    }

    private string MapId()
    {
        // A propriedade estática herdada Instance não é exposta pelo Breen.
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
            string k = Key( d );
            if ( doors.ContainsKey( k ) ) doors[k] = null;
            else doors.Add( k, d );
        }
    }

    private Door Resolve( string key )
    {
        if ( !doors.ContainsKey( key ) ) return null;
        var d = doors[key];
        return Usable( d ) && Key( d ) == key ? d : null;
    }

    private SrpBuilding Find( string key )
    {
        foreach ( var b in buildings ) if ( b.Keys.Contains( key ) ) return b;
        return null;
    }

    private string Encode( List<SrpBuilding> list )
    {
        string s = "SRP1|" + map + "\n";
        foreach ( var b in list ) s += b.Line() + "\n";
        return s + "FIM|" + list.Count;
    }

    private void LoadMap( string id )
    {
        ClearBindings();
        StateByDoor.Clear(); doors.Clear(); selection.Clear(); buildings.Clear();
        paidBy.Clear(); refunds.Clear();
        map = id; saved = ""; ready = false;
        if ( id == "" ) return;
        try
        {
            string path = SrpBuilding.FileName( map );
            if ( FileSystem.Data.FileExists( path ) )
            {
                saved = FileSystem.Data.ReadAllText( path );
                buildings = SrpBuilding.Decode( saved, map );
            }
            Scan();
            ready = true;
            Log.Info( Prefix + map + " | " + buildings.Count + " imóveis | " + doors.Count + " posições | data/" + path );
        }
        catch ( Exception ex ) { Log.Warning( Prefix + "Edição bloqueada. Confira o arquivo e o .bak.txt. " + ex.Message ); }
    }

    private void Commit( Player p, List<SrpBuilding> next, string action )
    {
        string path = SrpBuilding.FileName( map );
        string data = Encode( next );
        var verified = SrpBuilding.Decode( data, map );
        var disk = FileSystem.Data.FileExists( path ) ? FileSystem.Data.ReadAllText( path ) : "";
        if ( disk != saved ) throw new Exception( "Arquivo mudou no disco. Recarregue o mapa." );
        if ( saved != "" )
        {
            FileSystem.Data.WriteAllText( path + ".bak.txt", saved );
            if ( FileSystem.Data.ReadAllText( path + ".bak.txt" ) != saved )
                throw new Exception( "Falha ao verificar backup. Alteração cancelada." );
        }
        FileSystem.Data.WriteAllText( path, data );
        if ( FileSystem.Data.ReadAllText( path ) != data ) throw new Exception( "Falha ao verificar a gravação." );
        saved = data; buildings = verified;
        Log.Info( Prefix + p.SteamId + " | " + map + " | " + action );
        Reconcile();
        PlayerExtensions.ChatSuccess( p, "Salvo. " + action );
    }

    private void Remember( Door d )
    {
        if ( originals.ContainsKey( d.Id ) ) return;
        var old = new SrpOriginalDoor();
        old.Save( d );
        originals.Add( d.Id, old );
        bound.Add( d.Id, d );
    }

    private void Forget( Guid id )
    {
        var d = bound[id];
        if ( d.IsValid() ) originals[id].Restore( d, last.ContainsKey( id ) && last[id].StartsWith( "i|" ) );
        bound.Remove( id ); originals.Remove( id ); last.Remove( id );
        paidBy.Remove( id ); refunds.Remove( id );
        if ( Networking.IsHost ) StateByDoor.Remove( id );
    }

    private void ClearBindings()
    {
        foreach ( var id in bound.Keys.ToArray() ) Forget( id );
    }

    private void Reconcile()
    {
        if ( !Networking.IsHost || !ready ) return;
        var keep = new HashSet<Guid>();
        foreach ( var b in buildings )
        {
            var root = Resolve( b.Main );
            bool complete = root.IsValid();
            foreach ( string key in b.Keys )
            {
                var part = Resolve( key );
                if ( !part.IsValid() || (!bound.ContainsKey( part.Id ) && part.Owner != 0 && (key != b.Main || b.Mode != "venda")) )
                    complete = false;
            }
            if ( b.Mode == "grupo" && GameModeJobs.FindGroupByReference( b.Access ) == null ) complete = false;
            if ( b.Mode == "cargo" && GameModeJobs.FindByReference( b.Access ) == null ) complete = false;
            if ( (b.Mode == "grupo" || b.Mode == "cargo") && !Config.Current.Game.JobsEnabled ) complete = false;
            long owner = root.IsValid() && b.Mode == "venda" ? root.Owner : 0;
            if ( root.IsValid() && paidBy.ContainsKey( root.Id ) && paidBy[root.Id] != owner )
            {
                paidBy.Remove( root.Id ); refunds.Remove( root.Id );
            }
            foreach ( var k in b.Keys )
            {
                var d = Resolve( k );
                if ( !d.IsValid() ) continue;
                bool inside = k != b.Main;
                bool sale = b.Mode == "venda";
                bool restricted = b.Mode == "grupo" || b.Mode == "cargo";
                if ( !bound.ContainsKey( d.Id ) && d.Owner != 0 && (inside || !sale) )
                {
                    // Não confiscar uma porta comprada antes do sistema ser ativado.
                    if ( tick % 30 == 1 ) Log.Warning( Prefix + "Porta ocupada fora do cadastro: " + k );
                    continue;
                }
                bool first = !originals.ContainsKey( d.Id );
                Remember( d ); keep.Add( d.Id );
                if ( inside && d.Owner != owner )
                {
                    d.Owner = owner;
                    d.Locked = false;
                }
                if ( first && (b.Mode == "publica" || sale && owner == 0) ) d.Locked = false;
                if ( first && restricted ) d.Locked = options.LockRestrictedOnLoad;
                if ( !complete && owner == 0 && first ) d.Locked = restricted;
                d.OwnerGroupIdentifier = b.Mode == "grupo" ? b.Access : "";
                d.OwnerJobIdentifier = b.Mode == "cargo" ? b.Access : "";
                d.Price = b.Price;
                d.Tradeable = sale && !inside && (owner != 0 || (complete && Percent() == 0 && !pending.Contains( d.Id )));
                d.ContextOverlay = !inside && b.Mode != "publica";
                string hint = b.Mode == "publica" ? "Livre acesso" : "";
                if ( !complete ) hint = "Cadastro incompleto";
                else if ( restricted ) hint = (b.Mode == "cargo" ? d.OwnerJob.Name : d.OwnerGroup.Name) ?? "";
                else if ( sale && owner == 0 )
                    hint = inside ? "Compre pela entrada" : "$" + b.Price + (Percent() > 0 ? "  ·  /imovel comprar" : "  ·  Comprar na entrada");
                else if ( sale ) hint = refunds.ContainsKey( root.Id ) ? (inside ? "Venda pela entrada" : "/imovel vender  ·  devolução $" + refunds[root.Id]) : "Ocupado";
                hint = hint.Replace( "|", " " );
                string wire = (inside ? "i" : "p") + "|" + b.Title + "|" + b.Mode + "|" + b.Access + "|" + b.Price
                    + "|" + d.Owner + "|" + (d.Tradeable ? "1" : "0") + "|" + (d.Locked ? "1" : "0") + "|" + hint;
                if ( !last.ContainsKey( d.Id ) || last[d.Id] != wire )
                {
                    StateByDoor[d.Id] = wire;
                    last[d.Id] = wire;
                }
            }
        }
        foreach ( var id in bound.Keys.ToArray() ) if ( !keep.Contains( id ) ) Forget( id );
    }

    private void Receive()
    {
        foreach ( var id in bound.Keys.ToArray() )
            if ( !StateByDoor.ContainsKey( id ) || !bound[id].IsValid() ) Forget( id );
        foreach ( var pair in StateByDoor )
        {
            if ( last.ContainsKey( pair.Key ) && last[pair.Key] == pair.Value ) continue;
            var d = Scene.Directory.FindComponentByGuid( pair.Key ) as Door;
            if ( !d.IsValid() ) continue;
            var f = pair.Value.Split( '|' );
            if ( f.Length != 9 ) continue;
            Remember( d );
            d.OwnerGroupIdentifier = f[2] == "grupo" ? f[3] : "";
            d.OwnerJobIdentifier = f[2] == "cargo" ? f[3] : "";
            d.Price = uint.Parse( f[4] );
            d.Owner = long.Parse( f[5] );
            d.Tradeable = f[6] == "1";
            d.Locked = f[7] == "1";
            d.ContextOverlay = f[0] == "p" && f[2] != "publica";
            last[pair.Key] = pair.Value;
        }
    }

    public void OnSecondlyUpdate()
    {
        if ( !IsConfigured || Scene != Sandbox.Game.ActiveScene ) return;
        tick++;
        if ( Networking.IsHost )
        {
            var current = MapId();
            if ( current == "" && !warnedNoMap )
            {
                warnedNoMap = true;
                Log.Info( Prefix + "Aguardando mapa carregado ou MapKey para cena local (Flat)." );
            }
            if ( current != "" ) warnedNoMap = false;
            if ( current != map ) LoadMap( current );
            if ( ready && buildings.Count > 0 )
            {
                if ( tick % 10 == 0 || tick < 6 ) Scan();
                Reconcile();
            }
        }
        else Receive();
        if ( !Application.IsDedicatedServer && options.ShowName && !hud.IsValid() )
        {
            hud = new GameObject( true, "SimpleRP | Imóveis" );
            hud.NetworkMode = NetworkMode.Never;
            hud.AddComponent<ScreenPanel>().ZIndex = 40;
            hud.AddComponent<SrpPropertyHud>().SourceSystem = this;
        }
        if ( !options.ShowName && hud.IsValid() ) hud.Destroy();
    }

    public void OnPlayerDisconnectHost( long steamId ) { selection.Remove( steamId ); }
    public void OnMapFitted() { if ( Networking.IsHost && IsConfigured ) { Scan(); tick = 0; } }
    protected override void OnDestroy()
    {
        ready = false;
        if ( hud.IsValid() ) hud.Destroy();
        ClearBindings();
        base.OnDestroy();
    }

    private bool Free( SrpBuilding b )
    {
        foreach ( var key in b.Keys )
        {
            var d = Resolve( key );
            if ( !d.IsValid() || d.Owner != 0 || pending.Contains( d.Id ) ) return false;
        }
        return true;
    }

    private string Tail( string[] a, int start )
    {
        string s = "";
        for ( int i = start; i < a.Length; i++ ) s += (i == start ? "" : " ") + a[i];
        return s.Trim();
    }

    private void Tell( Player p, string msg ) { PlayerExtensions.ChatWarn( p, msg ); }

    public void Run( Player p, string[] a )
    {
        if ( !Networking.IsHost || !IsConfigured || !p.IsValid() || p.IsDead ) return;
        bool admin = Manager( p );
        string op = a.Length == 0 ? "info" : a[0].ToLowerInvariant();
        if ( op == "ajuda" )
        {
            Tell( p, "/imovel • info, comprar ou vender. Mire na entrada. Venda nativa não reembolsa." );
            if ( admin )
            {
                Tell( p, "/imovel criar 4000 Casa Azul • anexar • selecionar • soltar • preco 3500 • nome Casa Verde" );
                Tell( p, "/imovel grupo Governo • cargo Prefeito • publica • remover confirmar • mapa" );
            }
            return;
        }
        if ( map != MapId() || !ready ) { Tell( p, "Mapa indisponível. Aguarde ou confira MapKey e o console." ); return; }
        if ( admin && op == "mapa" )
        {
            Scan(); Reconcile();
            Tell( p, map + " | " + buildings.Count + " imóveis | " + doors.Count + " posições de porta" ); return;
        }
        var tr = Scene.Trace.Ray( p.AimRay, Config.Current.Game.ReachDistance )
            .IgnoreGameObjectHierarchy( p.GameObject ).UseHitboxes().Run();
        var d = tr.Hit ? FromHit( tr.GameObject ) : null;
        if ( !Usable( d ) || p.WorldPosition.Distance( d.ReachPosition ) > Config.Current.Game.ReachDistance )
        { Tell( p, "Chegue perto e mire diretamente na porta do mapa." ); return; }
        string key = Key( d );
        if ( admin && op != "info" && op != "comprar" && op != "vender" ) Scan();
        if ( Resolve( key ) != d ) { Tell( p, "Posição ambígua ou porta fora do mapa." ); return; }
        var b = Find( key );
        if ( op == "info" )
        {
            Tell( p, b == null ? "Porta original do DXRP." : b.Title + " | " + b.Mode + " | " + b.Keys.Count + " porta(s) | " +
                (key == b.Main ? "entrada" : "interna") + (b.Mode == "venda" ? " | $" + b.Price : "") );
            if ( admin ) Tell( p, "Posição " + key + " | /imovel ajuda" );
            return;
        }
        if ( op == "comprar" || op == "vender" )
        {
            if ( b == null || b.Mode != "venda" || key != b.Main )
            { Tell( p, "Use na entrada principal de um imóvel à venda." ); return; }
            if ( op == "comprar" ) StartBuy( p, b, d );
            else Sell( p, d );
            return;
        }
        if ( !admin ) { Tell( p, "Você não tem permissão para editar imóveis." ); return; }
        if ( op == "selecionar" && b != null )
        {
            selection[p.SteamId] = b.Main; Tell( p, "Selecionado • " + b.Title ); return;
        }
        if ( d.Owner != 0 || pending.Contains( d.Id ) || (b != null && !Free( b )) )
        { Tell( p, "Imóvel ocupado, incompleto ou em transação." ); return; }

        var next = SrpBuilding.Decode( Encode( buildings ), map );
        SrpBuilding edit = null;
        foreach ( var item in next ) if ( item.Keys.Contains( key ) ) edit = item;
        if ( op == "anexar" )
        {
            if ( b != null || !selection.ContainsKey( p.SteamId ) )
            { Tell( p, "Selecione um imóvel e mire numa porta sem cadastro." ); return; }
            foreach ( var item in next ) if ( item.Main == selection[p.SteamId] ) edit = item;
            if ( edit == null || !Free( edit ) || edit.Keys.Count >= options.MaxDoorsPerProperty || edit.Keys.Count >= 64 )
            { Tell( p, "Revise a seleção, ocupação e limite de portas." ); return; }
            edit.Keys.Add( key );
        }
        else if ( op == "criar" || op == "grupo" || op == "cargo" || op == "publica" )
        {
            if ( b != null ) { Tell( p, "Já cadastrada. Para trocar o tipo, use remover confirmar antes." ); return; }
            edit = new SrpBuilding(); edit.Keys.Add( key );
            string arg = Tail( a, 1 );
            if ( op == "criar" )
            {
                if ( a.Length < 3 || !uint.TryParse( a[1], out uint price ) || price < 1 || price > 10000000 )
                { Tell( p, "Use /imovel criar 4000 Casa Azul. Preço entre 1 e 10000000." ); return; }
                edit.Price = price; edit.Title = Tail( a, 2 );
            }
            else
            {
                edit.Mode = op;
                if ( op == "publica" ) edit.Title = arg == "" ? "Área pública" : arg;
                else
                {
                    if ( !Config.Current.Game.JobsEnabled ) { Tell( p, "Profissões desativadas." ); return; }
                    if ( op == "grupo" )
                    {
                        var g = GameModeJobs.FindGroupByReference( arg );
                        if ( g == null ) { Tell( p, "Grupo não encontrado. Use nome ou UUID." ); return; }
                        edit.Access = g.Id.ToString(); edit.Title = SrpBuilding.Clean( g.Name ) ? g.Name : "Grupo";
                    }
                    else
                    {
                        var j = GameModeJobs.FindByReference( arg );
                        if ( j == null ) { Tell( p, "Profissão não encontrada. Use nome ou UUID." ); return; }
                        edit.Access = j.Id.ToString(); edit.Title = SrpBuilding.Clean( j.Name ) ? j.Name : "Profissão";
                    }
                }
            }
            next.Add( edit );
        }
        else if ( edit != null && op == "nome" ) edit.Title = Tail( a, 1 );
        else if ( edit != null && op == "preco" && edit.Mode == "venda" )
        {
            if ( a.Length != 2 || !uint.TryParse( a[1], out uint amount ) || amount < 1 || amount > 10000000 )
            { Tell( p, "Preço entre 1 e 10000000." ); return; }
            edit.Price = amount;
        }
        else if ( edit != null && op == "soltar" && edit.Main != key ) edit.Keys.Remove( key );
        else if ( edit != null && op == "remover" && a.Length == 2 && a[1] == "confirmar" && edit.Main == key )
            next.Remove( edit );
        else { Tell( p, "Confira a porta e o comando com /imovel ajuda." ); return; }
        if ( !SrpBuilding.Clean( edit.Title ) ) { Tell( p, "Nome de até 48 caracteres. Use letras, números, espaços ou .-_()" ); return; }
        Commit( p, next, op + " • " + edit.Title + " • " + key );
        if ( op == "remover" ) selection.Remove( p.SteamId );
        else selection[p.SteamId] = edit.Main;
    }

    private bool HasRoom( Player p )
    {
        int count = 0;
        foreach ( var door in Scene.GetAllComponents<Door>() )
            if ( door.Tradeable && door.Owner == p.SteamId ) count++;
        return count < Config.Current.Game.DoorLimit;
    }

    private void StartBuy( Player p, SrpBuilding b, Door d )
    {
        int percent = Percent();
        if ( percent == 0 ) { Tell( p, "Use a compra normal do DXRP na porta principal." ); return; }
        if ( !Config.Current.Game.MoneyEnabled || d.Tradeable || !Free( b ) || buyers.Contains( p.SteamId ) ||
            !HasRoom( p ) || !bound.ContainsKey( d.Id ) )
        { Tell( p, "Compra indisponível. Verifique ocupação, limite e saldo." ); return; }
        pending.Add( d.Id ); buyers.Add( p.SteamId );
        _ = Buy( p, p.SteamId, d, d.Id, b, map, percent );
    }

    private async Task Buy( Player p, long sid, Door door, Guid id, SrpBuilding b, string originalMap, int percent )
    {
        bool debited = false, delivered = false;
        try
        {
            Task<bool> charge = p.ChargeHost( b.Price, "Compra de imóvel " + b.Title, true );
            debited = await charge;
            if ( !debited ) { if ( p.IsValid() ) Tell( p, "Pagamento recusado." ); return; }
            if ( !Networking.IsHost || FindCurrent() != this || !ready || map != originalMap || MapId() != map ||
                !p.IsValid() || p.IsDead || p.SteamId != sid || !door.IsValid() || !HasRoom( p ) ||
                !Config.Current.Game.MoneyEnabled || p.WorldPosition.Distance( door.ReachPosition ) > Config.Current.Game.ReachDistance ) return;
            var current = Find( b.Main );
            if ( current == null || current.Line() != b.Line() || Resolve( b.Main ) != door ) return;
            foreach ( string key in b.Keys )
            {
                var part = Resolve( key );
                if ( !part.IsValid() || part.Owner != 0 ) return;
            }
            door.Owner = sid;
            delivered = true;
            paidBy[id] = sid; refunds[id] = SrpBuilding.Refund( b.Price, percent );
            door.Tradeable = true;
            Reconcile();
            Log.Info( Prefix + "Compra " + sid + " | " + b.Main + " | $" + b.Price );
            PlayerExtensions.ChatSuccess( p, b.Title + " é seu. Para receber $" + refunds[id] + " use /imovel vender na entrada." );
        }
        catch ( Exception ex ) { Log.Warning( Prefix + "Revisar compra " + sid + " | " + b.Main + " | " + ex.Message ); }
        finally
        {
            pending.Remove( id ); buyers.Remove( sid );
            if ( debited && !delivered ) _ = Credit( sid, b.Price, "Estorno de compra " + b.Main );
        }
    }

    private void Sell( Player p, Door d )
    {
        Guid id = d.Id;
        if ( d.Owner != p.SteamId || !d.Tradeable || !paidBy.ContainsKey( id ) || paidBy[id] != p.SteamId ||
            !refunds.ContainsKey( id ) || pending.Contains( id ) || !Config.Current.Game.MoneyEnabled )
        { Tell( p, "Sem recibo de reembolso nesta sessão. Venda normal do DXRP não devolve dinheiro." ); return; }
        uint amount = refunds[id];
        paidBy.Remove( id ); refunds.Remove( id );
        d.ForceSell();
        Reconcile();
        Log.Info( Prefix + "Venda " + p.SteamId + " | " + Key( d ) + " | $" + amount );
        _ = Credit( p.SteamId, amount, "Venda de imóvel " + Key( d ) );
    }

    private async Task Credit( long sid, uint value, string reason )
    {
        try
        {
            Task<bool> payment = GameUtils.CreditAsync( sid, value, reason, true );
            bool ok = await payment;
            if ( !ok ) throw new Exception( "Crédito recusado" );
        }
        catch ( Exception ex )
        {
            Log.Warning( Prefix + "CONFERIR CRÉDITO MANUAL | " + sid + " | $" + value + " | " + reason + " | " + ex.Message );
            var recipient = GameUtils.GetPlayerById( sid );
            if ( recipient.IsValid() ) Tell( recipient, "Crédito não confirmado. Avise a administração." );
            return;
        }
        var player = GameUtils.GetPlayerById( sid );
        if ( player.IsValid() ) PlayerExtensions.ChatSuccess( player, "Crédito de $" + value + " no banco." );
    }
}

// A placa é local e só aparece ao mirar, sem criar um objeto de rede por porta.
public sealed class SrpPropertyHud : PanelComponent
{
    public SimpleRPPropertiesSystem SourceSystem { get; set; }
    private Label title;
    private Label note;
    private Panel card;
    private string previous = "";

    protected override void OnTreeFirstBuilt()
    {
        Panel.StyleSheet.Load( "/scripts/ui/srp_properties.csx.scss" );
        Panel.AddClass( "srp-properties" );
        card = Panel.AddChild<Panel>( "srp-plate" );
        title = card.AddChild<Label>( "srp-title" );
        note = card.AddChild<Label>( "srp-note" );
        card.SetClass( "hidden", true );
    }

    protected override void OnUpdate()
    {
        if ( card == null ) return;
        var p = Player.Local;
        var sys = SourceSystem;
        string wire = "";
        if ( p.IsValid() && !p.IsDead && sys.IsValid() && p.CachedEyeTrace.Hit )
        {
            var d = SimpleRPPropertiesSystem.FromHit( p.CachedEyeTrace.GameObject );
            if ( d.IsValid() && sys.StateByDoor.ContainsKey( d.Id ) && p.WorldPosition.Distance( d.ReachPosition ) <= Config.Current.Game.ReachDistance )
                wire = sys.StateByDoor[d.Id];
        }
        if ( previous == wire ) return;
        previous = wire;
        var f = wire.Split( '|' );
        card.SetClass( "hidden", f.Length != 9 );
        if ( f.Length != 9 ) return;
        title.Text = f[1];
        note.Text = f[5] != "0" && f[5] != p.SteamId.ToString() && f[2] == "venda" ? "Ocupado" : f[8];
    }
}
