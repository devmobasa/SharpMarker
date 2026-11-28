using System.Text.Json.Nodes;
using ConfigTokens = global::SharpMarker.Config;
using ToolingTokens = global::SharpMarker.Tooling;

namespace SharpMarker.Proofs.Spikes;

/// <summary>P0b: acknowledged evdev key events, release transparency, and explicit portal-session fencing.</summary>
internal static class PortalHoldB
{
    public static readonly Proof Proof = new( ProofGroups.Spike, LocalNames.PortalHoldB, "P0b: stepwise hold gate with fixed evdev keymap", [],
        [CliOptions.Binding, LocalNames.KeyMode, LocalNames.Case], [LocalNames.WithoutTransparent, CliOptions.WithoutLocked], Run );

    private static async Task<JsonObject> Run( ProofOptions options, CancellationToken cancellation )
    {
        var binding = options.Arguments.Optional( CliOptions.Binding ) ?? ProtocolNames.GuardedLua;
        var mode = options.Arguments.Optional( LocalNames.KeyMode ) ?? "code";
        var onlyCase = options.Arguments.Optional( LocalNames.Case );
        Proof.Require( mode is LocalNames.Code or LocalNames.Symbol, "--key-mode must be code or symbol." );
        var helper = Binding( binding );
        if ( options.Arguments.Has( LocalNames.WithoutTransparent ) )
        {
            helper = helper.Replace( "transparent=true", "transparent=false", StringComparison.Ordinal );
        }

        if ( options.Arguments.Has( CliOptions.WithoutLocked ) )
        {
            helper = helper.Replace( "locked=true", "locked=false", StringComparison.Ordinal );
        }

        var provenance = await Receipt
            .ProofBinary( )
            .ConfigureAwait( false );

        await using var overlay = await OwnedOverlay
            .Start( options, 960, 640, cancellation: cancellation )
            .ConfigureAwait( false );

        var version = await overlay
                          .Query( "version" )
                          .ConfigureAwait( false ) ??
                      new JsonObject( );

        overlay.Keep( ProtocolNames.CompositorVersionJson, version );
        const string provenCommit = "efb50993780079460b0cbed1363e2166a2de1d9f";
        if ( version[LocalNames.Commit]
                 ?.GetValue<string>( ) !=
             provenCommit )
        {
            Console.Error.WriteLine( "Warning: helper previously proved on Hyprland 0.56.2 (" +
                                     provenCommit +
                                     "); rerun and review P0b after compositor upgrades." );
        }

        var applications = Directory.CreateDirectory( overlay.Private( ConfigTokens.EnvironmentNames.XDGDATAHOME, "applications" ) ).FullName;

        await File
            .WriteAllTextAsync( Path.Combine( applications, ConfigTokens.PathNames.WayscriberDesktop ),
                "[Desktop Entry]\nType=Application\nName=Wayscriber P0b\nExec=/usr/bin/true\n", cancellation )
            .ConfigureAwait( false );

        var config = Directory.CreateDirectory( overlay.Private( ConfigTokens.EnvironmentNames.XDGCONFIGHOME, ProtocolNames.XdgDesktopPortal ) ).FullName;

        await File
            .WriteAllTextAsync( Path.Combine( config, PathNames.PortalsConf ), "[preferred]\ndefault=hyprland\n", cancellation )
            .ConfigureAwait( false );

        overlay.Spawn( [WidgetCommands.UsrLibXdgDesktopPortalHyprland], ProtocolNames.PortalBackend );
        overlay.Spawn( [WidgetCommands.UsrLibXdgDesktopPortal, WidgetCommands.Verbose], ProtocolNames.PortalFrontend );
        using var portal = new ShortcutPortal( overlay.Environment[EnvironmentNames.DBUSSESSIONBUSADDRESS] );
        await portal
            .Start( cancellation )
            .ConfigureAwait( false );

        var smoke = "hl.bind(\"F4\", hl.dsp.exec_cmd(\"touch " + overlay.Private( "TMPDIR", ProtocolNames.KeyboardOk ) + "\"))";
        await File
            .AppendAllTextAsync( Path.Combine( overlay.Nested.Root, ToolingTokens.PathNames.HyprLua ),
                "hl.config({debug={enable_stdout_logs=true},input={resolve_binds_by_sym=" +
                (mode == LocalNames.Symbol ? "true" : "false") +
                "}})\n" +
                helper +
                "\n" +
                smoke +
                "\n", cancellation )
            .ConfigureAwait( false );

        using var events = new HoldEventStream( );
        await events
            .Connect( overlay, cancellation )
            .ConfigureAwait( false );

        await overlay
            .Nested.Control( ["reload"], cancellation )
            .ConfigureAwait( false );

        await events
            .Expect( "configreloaded>>", cancellation )
            .ConfigureAwait( false );

        await events
            .Ready( overlay, cancellation )
            .ConfigureAwait( false );

        overlay.Keep( ProtocolNames.BindsJson, await overlay
                                                   .Query( "binds" )
                                                   .ConfigureAwait( false ) ??
                                               new JsonArray( ) );

        var keyboard = await HoldKeyboardDriver
            .Start( overlay, cancellation )
            .ConfigureAwait( false );

        await keyboard
            .Send( LocalNames.DownF4 )
            .ConfigureAwait( false );

        await keyboard
            .Send( LocalNames.UpF4 )
            .ConfigureAwait( false );

        await OwnedOverlay
            .Wait( ( ) => File.Exists( overlay.Private( "TMPDIR", ProtocolNames.KeyboardOk ) ), null, "Acknowledged keyboard smoke test",
                cancellation: cancellation )
            .ConfigureAwait( false );

        var steps = new HoldSteps( overlay, portal, keyboard, provenance, cancellation );
        var cases = new HoldKeyCases( steps, binding == LocalNames.Dedicated );
        await cases
            .Run( onlyCase )
            .ConfigureAwait( false );

        Proof.Require( onlyCase is null || steps.Cases.Count == 1, "--case must name one of the seven hold-transition cases." );
        var lifecycle = new HoldLifecycleCases( overlay, portal, keyboard, steps, cases, cancellation );
        if ( onlyCase is null &&
             steps.Cases.All( item => item?[ToolingTokens.PropertyNames.Passed]
                                          ?.GetValue<bool>( ) ==
                                      true ) )
        {
            await lifecycle
                .Lock( )
                .ConfigureAwait( false );

            if ( steps.Cases.All( item => item?[ToolingTokens.PropertyNames.Passed]
                                              ?.GetValue<bool>( ) ==
                                          true ) )
            {
                using var afterReload = await lifecycle
                    .Fence( events, reload: true )
                    .ConfigureAwait( false );

                using var afterLoss = await lifecycle
                    .Fence( afterReload, reload: false )
                    .ConfigureAwait( false );
            }
        }

        await cases
            .Plain( "final negative window" )
            .ConfigureAwait( false );

        await keyboard
            .Finish( )
            .ConfigureAwait( false );

        var facts = new JsonObject
        {
            [ProtocolNames.ProofBinary] = provenance,
            [PropertyNames.Binding] = binding,
            [LocalNames.FullGate] = onlyCase is null,
            [LocalNames.CaseFilter] = onlyCase,
            [LocalNames.ProtocolNamesKeyMode] = mode,
            [LocalNames.Keymap] = "evdev/pc105/us, complete keymap, real modifier key events",
            [LocalNames.QuietMsPerStep] = HoldSteps.QuietMilliseconds,
            [LocalNames.Helper] = helper,
            [LocalNames.Compositor] = version.DeepClone( ),
            [LocalNames.PreviouslyProvenHyprlandCommit] = provenCommit,
            [PropertyNames.Cases] = steps.Cases,
            [LocalNames.KeyboardExitCode] = 0,
            [ToolingTokens.PropertyNames.Passed] = steps.Cases.All( item => item?[ToolingTokens.PropertyNames.Passed]
                                                                                ?.GetValue<bool>( ) ==
                                                                            true )
        };

        overlay.Keep( ProtocolNames.EdgesJson, facts );
        Proof.Require( facts[ToolingTokens.PropertyNames.Passed]!.GetValue<bool>( ), "P0b failed; see edges.json for per-step evidence." );

        return facts;
    }

    private static string Binding( string binding ) => binding switch
    {
        ProtocolNames.GuardedLua => """
                                    local press, release
                                    local action = hl.dsp.global("wayscriber:draw-hold")
                                    press = hl.bind("SUPER + ALT + H", function()
                                        hl.dispatch(action)
                                        press:set_enabled(false)
                                        release:set_enabled(true)
                                    end, {locked=true})
                                    release = hl.bind("H", function()
                                        hl.dispatch(action)
                                        release:set_enabled(false)
                                        press:set_enabled(true)
                                    end, {locked=true, release=true, ignore_mods=true, transparent=true})
                                    release:set_enabled(false)
                                    """,
        LocalNames.Dedicated => """hl.bind("Scroll_Lock", hl.dsp.global("wayscriber:draw-hold"), {locked=true, ignore_mods=true, transparent=true})""",
        _ => throw new ArgumentException( "--binding must be guarded-lua or dedicated. Each run installs exactly one hold shortcut." )
    };
}

file static class LocalNames
{
    internal const string Case = "--case";

    internal const string CaseFilter = "case_filter";

    internal const string Code = "code";

    internal const string Commit = "commit";

    internal const string Compositor = "compositor";

    internal const string Dedicated = "dedicated";

    internal const string DownF4 = "down F4";

    internal const string FullGate = "full_gate";

    internal const string Helper = "helper";

    internal const string KeyboardExitCode = "keyboard_exit_code";

    internal const string Keymap = "keymap";

    internal const string KeyMode = "--key-mode";

    internal const string PortalHoldB = "portal-hold-b";

    internal const string PreviouslyProvenHyprlandCommit = "previously_proven_hyprland_commit";

    internal const string ProtocolNamesKeyMode = "key_mode";

    internal const string QuietMsPerStep = "quiet_ms_per_step";

    internal const string Symbol = "symbol";

    internal const string UpF4 = "up F4";

    internal const string WithoutTransparent = "--without-transparent";
}
