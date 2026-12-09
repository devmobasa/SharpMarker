using System.Net.Sockets;
using System.Text.Json.Nodes;
using SharpMarker.Services.Shortcuts;
using ConfigTokens = global::SharpMarker.Config;
using ToolingTokens = global::SharpMarker.Tooling;

namespace SharpMarker.Proofs.Spikes;

internal sealed partial class PortalHold
{
    private const string ClassicBinding = "conf";

    private static async Task<JsonObject> Run( ProofOptions options, CancellationToken cancellation )
    {
        var binding = options.Arguments.Optional( CliOptions.Binding ) ?? TokenNames.Lua;
        var classic = binding == ClassicBinding;
        var lockedChord = !classic && !options.Arguments.Has( CliOptions.WithoutLocked );
        var chord = classic ? "" : ChordBinding( binding );
        if ( !lockedChord )
        {
            chord = chord.Replace( "locked=true", "locked=false", StringComparison.Ordinal );
        }

        using var defaultBindings = new StringWriter( );
        var syntax = classic ? "hyprland-conf" : "hyprland-lua";
        HyprlandBindText.Print( syntax, false, ConfigTokens.PathNames.Wayscriber, null, defaultBindings, ServiceText.English );
        var dedicated = defaultBindings.ToString( );
        var classicConfiguration = classic ? $"input:resolve_binds_by_sym = true\n{dedicated}" : null;

        await using var overlay = await OwnedOverlay
            .Start( options, 960, 640, cancellation: cancellation, classicConfiguration: classicConfiguration )
            .ConfigureAwait( false );

        overlay.Keep( ProtocolNames.CompositorVersionJson, await overlay
                                                               .Query( "version" )
                                                               .ConfigureAwait( false ) ??
                                                           new JsonObject( ) );

        var applications = Directory.CreateDirectory( overlay.Private( ConfigTokens.EnvironmentNames.XDGDATAHOME, "applications" ) ).FullName;

        await File
            .WriteAllTextAsync( Path.Combine( applications, ConfigTokens.PathNames.WayscriberDesktop ),
                "[Desktop Entry]\nType=Application\nName=Wayscriber P0\nExec=/usr/bin/true\n", cancellation )
            .ConfigureAwait( false );

        var portalConfig = Directory.CreateDirectory( overlay.Private( ConfigTokens.EnvironmentNames.XDGCONFIGHOME, ProtocolNames.XdgDesktopPortal ) ).FullName;

        await File
            .WriteAllTextAsync( Path.Combine( portalConfig, PathNames.PortalsConf ), "[preferred]\ndefault=hyprland\n", cancellation )
            .ConfigureAwait( false );

        overlay.Spawn( [WidgetCommands.UsrLibXdgDesktopPortalHyprland], ProtocolNames.PortalBackend );
        overlay.Spawn( [WidgetCommands.UsrLibXdgDesktopPortal, WidgetCommands.Verbose], ProtocolNames.PortalFrontend );
        await Task
            .Delay( 1500, cancellation )
            .ConfigureAwait( false );

        using var portal = new ShortcutPortal( overlay.Environment[EnvironmentNames.DBUSSESSIONBUSADDRESS] );
        await portal
            .Start( cancellation )
            .ConfigureAwait( false );

        overlay.Keep( ProtocolNames.GlobalshortcutsJson, await overlay
                                                             .Query( "globalshortcuts" )
                                                             .ConfigureAwait( false ) ??
                                                         new JsonArray( ) );

        overlay.Spawn( [WidgetCommands.WestonTerminal], ProtocolNames.KeyboardTarget );
        await OwnedOverlay
            .WaitAsync( async ( ) => (await overlay
                                         .Query( "clients" )
                                         .ConfigureAwait( false ))?.AsArray( )
                                     .Count >
                                     0, null, "Keyboard target", cancellation: cancellation )
            .ConfigureAwait( false );

        var run = new PortalHold( overlay, portal, cancellation );
        if ( classic )
        {
            await run
                .Check( "classic Scroll Lock press and release while unlocked", [CliOptions.K, ProtocolNames.ScrollLock] )
                .ConfigureAwait( false );

            return run.KeepResult( binding, lockedChord, chord, dedicated );
        }

        var smoke = "hl.bind(\"F4\", hl.dsp.exec_cmd(\"touch " + overlay.Private( "TMPDIR", ProtocolNames.KeyboardOk ) + "\"))";
        await File
            .AppendAllTextAsync( Path.Combine( overlay.Nested.Root, ToolingTokens.PathNames.HyprLua ),
                "hl.config({debug={enable_stdout_logs=true},input={resolve_binds_by_sym=true}})\n" + chord + "\n" + dedicated + "\n" + smoke + "\n",
                cancellation )
            .ConfigureAwait( false );

        await overlay
            .Nested.Control( ["reload"], cancellation )
            .ConfigureAwait( false );

        await Task
            .Delay( 300, cancellation )
            .ConfigureAwait( false );

        overlay.Keep( ProtocolNames.BindsJson, await overlay
                                                   .Query( "binds" )
                                                   .ConfigureAwait( false ) ??
                                               new JsonArray( ) );

        await overlay
            .Press( PropertyNames.F4 )
            .ConfigureAwait( false );

        await OwnedOverlay
            .Wait( ( ) => File.Exists( overlay.Private( "TMPDIR", ProtocolNames.KeyboardOk ) ), null, "Keyboard smoke test", cancellation: cancellation )
            .ConfigureAwait( false );

        await run
            .Check( "dedicated key tapped while unlocked", [CliOptions.K, ProtocolNames.ScrollLock] )
            .ConfigureAwait( false );

        await run
            .Check( "plain H", [CliOptions.K, "h"], 0 )
            .ConfigureAwait( false );

        await run
            .Check( "H pressed before the modifiers", [
                CliOptions.P, "h", CliOptions.CliOptionsM, "logo", CliOptions.CliOptionsM, "alt", CliOptions.CliOptionsP, "h", CliOptions.M, "alt",
                CliOptions.M, "logo"
            ], 0 )
            .ConfigureAwait( false );

        await run
            .Check( "extra Shift at press", [
                CliOptions.CliOptionsM, "shift", CliOptions.CliOptionsM, "logo", CliOptions.CliOptionsM, "alt", CliOptions.K, "h", CliOptions.M, "alt",
                CliOptions.M, "logo", CliOptions.M, "shift"
            ], 0 )
            .ConfigureAwait( false );

        await run
            .Check( "modified chord", [
                CliOptions.CliOptionsM, "logo", CliOptions.CliOptionsM, "alt", CliOptions.P, "h", CliOptions.S, "100", CliOptions.CliOptionsP, "h",
                CliOptions.M, "alt", CliOptions.M, "logo"
            ] )
            .ConfigureAwait( false );

        await run
            .Check( "Shift pressed during chord", [
                CliOptions.CliOptionsM, "logo", CliOptions.CliOptionsM, "alt", CliOptions.P, "h", CliOptions.CliOptionsM, "shift", CliOptions.CliOptionsP, "h",
                CliOptions.M, "shift", CliOptions.M, "alt", CliOptions.M, "logo"
            ] )
            .ConfigureAwait( false );

        await run
            .Check( "Shift pressed and released during chord", [
                CliOptions.CliOptionsM, "logo", CliOptions.CliOptionsM, "alt", CliOptions.P, "h", CliOptions.CliOptionsM, "shift", CliOptions.M, "shift",
                CliOptions.CliOptionsP, "h", CliOptions.M, "alt", CliOptions.M, "logo"
            ] )
            .ConfigureAwait( false );

        await run
            .Check( "SUPER released first", [
                CliOptions.CliOptionsM, "logo", CliOptions.CliOptionsM, "alt", CliOptions.P, "h", CliOptions.M, "logo", CliOptions.CliOptionsP, "h",
                CliOptions.M, "alt"
            ] )
            .ConfigureAwait( false );

        await run
            .Check( "ALT released first", [
                CliOptions.CliOptionsM, "logo", CliOptions.CliOptionsM, "alt", CliOptions.P, "h", CliOptions.M, "alt", CliOptions.CliOptionsP, "h",
                CliOptions.M, "logo"
            ] )
            .ConfigureAwait( false );

        await run
            .Check( "both modifiers released before H", [
                CliOptions.CliOptionsM, "logo", CliOptions.CliOptionsM, "alt", CliOptions.P, "h", CliOptions.M, "alt", CliOptions.M, "logo",
                CliOptions.CliOptionsP, "h"
            ] )
            .ConfigureAwait( false );

        await run
            .Check( "ten holds with modifiers and X kept down", [
                CliOptions.P, "x", CliOptions.CliOptionsM, "logo", CliOptions.CliOptionsM, "alt", .. Enumerable
                    .Range( 0, 10 )
                    .SelectMany( _ => new[] { CliOptions.P, "h", CliOptions.CliOptionsP, "h" } ),
                CliOptions.M, "alt", CliOptions.M, "logo", CliOptions.CliOptionsP, "x"
            ], 10 )
            .ConfigureAwait( false );

        await run
            .Check( "plain H after repeated holds", [CliOptions.K, "h"], 0 )
            .ConfigureAwait( false );

        await run
            .Check( "dedicated key with Shift held at release", [
                CliOptions.P, ProtocolNames.ScrollLock, CliOptions.CliOptionsM, "shift", CliOptions.CliOptionsP, ProtocolNames.ScrollLock, CliOptions.M, "shift"
            ] )
            .ConfigureAwait( false );

        await run
            .Check( "dedicated key with Shift released before release", [
                CliOptions.P, ProtocolNames.ScrollLock, CliOptions.CliOptionsM, "shift", CliOptions.M, "shift", CliOptions.CliOptionsP, ProtocolNames.ScrollLock
            ] )
            .ConfigureAwait( false );

        await run
            .CheckLock( "chord released during ext-session-lock", [
                CliOptions.CliOptionsM, "logo", CliOptions.CliOptionsM, "alt", CliOptions.P, "h", CliOptions.S, WidgetCommands.Value10000,
                CliOptions.CliOptionsP, "h", CliOptions.M, "alt", CliOptions.M, "logo"
            ] )
            .ConfigureAwait( false );

        await run
            .CheckLock( "Scroll Lock pressed unlocked and released during ext-session-lock",
                [CliOptions.P, ProtocolNames.ScrollLock, CliOptions.S, WidgetCommands.Value10000, CliOptions.CliOptionsP, ProtocolNames.ScrollLock],
                checkLockedTaps: true )
            .ConfigureAwait( false );

        await run
            .Check( "Scroll Lock after unlocking", [CliOptions.K, ProtocolNames.ScrollLock] )
            .ConfigureAwait( false );

        await run
            .Check( "plain H after unlocking", [CliOptions.K, "h"], 0 )
            .ConfigureAwait( false );

        if ( options.Arguments.Has( CliOptions.ReloadHeld ) )
        {
            await run
                .CheckReload( )
                .ConfigureAwait( false );
        }

        return run.KeepResult( binding, lockedChord, chord, dedicated );
    }

    private JsonObject KeepResult( string binding, bool lockedChord, string chord, string dedicated )
    {
        var passed = _cases.All( item => item?[ToolingTokens.PropertyNames.Passed]?.GetValue<bool>( ) == true );

        var facts = new JsonObject
        {
            [ToolingTokens.PropertyNames.Passed] = passed,
            [PropertyNames.Binding] = binding,
            [PropertyNames.Locked] = lockedChord,
            [PropertyNames.Cases] = _cases,
            [PropertyNames.Chord] = chord,
            [PropertyNames.Dedicated] = dedicated
        };

        overlay.Keep( ProtocolNames.EdgesJson, facts );
        Proof.Require( passed, "P0 edge delivery failed; see edges.json" );

        return facts;
    }
}
