using System;
using System.Linq;
using Sandbox;
using Dxura.RP.Game;
using Dxura.RP.Game.Entities;
using Dxura.RP.Shared;

Log.Info( "[SimpleRP Core] v0.1.0 | CSX carregado" );

public sealed class SimpleRPPrinterRules
{
    public bool DestroyOnRestrictedJobChange { get; set; } = true;
    public string[] RestrictedJobTags { get; set; } = new string[] { "Government" };

    public bool Restricts( string[] tags )
    {
        if ( !DestroyOnRestrictedJobChange || tags == null || RestrictedJobTags == null )
            return false;

        foreach ( var rule in RestrictedJobTags )
        {
            if ( string.IsNullOrWhiteSpace( rule ) ) continue;
            foreach ( var tag in tags )
                if ( string.Equals( rule.Trim(), tag == null ? "" : tag.Trim(), StringComparison.OrdinalIgnoreCase ) )
                    return true;
        }

        return false;
    }
}

public sealed class SimplePrinterSystem : BaseSystem, IGameEvents
{
    private SimpleRPPrinterRules rules = new SimpleRPPrinterRules();

    private bool eventLogged = false;

    protected override void OnSystemConfigured()
    {
        rules = Context.GetConfig<SimpleRPPrinterRules>() ?? new SimpleRPPrinterRules();
        if ( Networking.IsHost )
            Log.Info( $"[SimpleRP Core] v0.1.0 | Sistema ativo | Regra: {rules.DestroyOnRestrictedJobChange}" );
    }

    public void OnPlayerJobChangedHost( Player player, GameModeJobDto before, GameModeJobDto after )
    {
        if ( !Networking.IsHost || Context == null || !player.IsValid() || player.SteamId <= 0 )
            return;

        if ( !eventLogged )
        {
            eventLogged = true;
            Log.Info( "[SimpleRP Core] v0.1.0 | Evento de cargo recebido" );
        }

        // Só agimos na troca confirmada. Não limpar em login ou recarga do mesmo cargo.
        if ( before == null || after == null || before.Id == Guid.Empty || before.Id == after.Id
             || after.Id == Guid.Empty || !rules.Restricts( after.JobTags ) )
            return;

        // Inclui objetos desativados e os filhos dos racks. Snapshot antes de modificar a cena.
        var owned = Scene.GetComponentsInChildren<PrinterEntity>( true, true )
            .ToArray();

        var removed = 0;
        foreach ( var printer in owned )
        {
            if ( !printer.IsValid() || printer.GameObject.IsDestroyed || printer.Owner != player.SteamId )
                continue;
            try
            {
                Retire( printer );
                removed++;
            }
            catch ( Exception ex )
            {
                Log.Warning( $"[SimpleRP Core] Falha ao remover impressora: {ex.Message}" );
            }
        }

        if ( removed == 0 ) return;
        Log.Info( $"[SimpleRP Core] {player.SteamId} | cargo {after.Id} | impressoras removidas: {removed}" );
        
        try
        {
            SendRemovalNotice( player, removed );
        }
        catch ( Exception ex )
        {
            Log.Warning( $"[SimpleRP Core] Impressoras removidas, mas o aviso falhou: {ex.Message}" );
        }
    }

    // O runtime de scripts não resolve player.Warn como extensão de Player.
    private void SendRemovalNotice( Player player, int count )
    {
        string message = count == 1
            ? "Você assumiu um cargo restrito. Sua impressora foi destruída."
            : $"Você assumiu um cargo restrito. Suas {count} impressoras foram destruídas.";
        PlayerExtensions.Warn( player, message, 6f );
    }

    private void Retire( PrinterEntity printer )
    {
        var obj = printer.GameObject;
        bool visible = obj.Enabled && !obj.Tags.Has( Constants.PocketTag );

        // Aqui usamos só o efeito. Se o prefab mudar, priorizar a remoção sem dano.
        try
        {
            if ( visible && printer.Explosion.IsValid()
                && !printer.Explosion.GetComponentInChildren<AreaDamage>( true, true ).IsValid() )
            {
                var fx = printer.Explosion.Clone( printer.WorldPosition );
                if ( fx.IsValid() && !fx.NetworkSpawn() ) fx.Destroy();
            }
        }
        catch ( Exception ex )
        {
            Log.Warning( $"[SimpleRP Core] Efeito indisponível: {ex.Message}" );
        }
        finally
        {
            if ( obj.IsValid() ) obj.Destroy();
        }
    }
}
