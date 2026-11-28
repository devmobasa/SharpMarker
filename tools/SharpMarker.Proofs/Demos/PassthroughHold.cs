using System.Text.Json.Nodes;
using SharpMarker.Proofs.Spikes;
using SharpMarker.Tooling;
using ConfigTokens = global::SharpMarker.Config;
using ToolingTokens = global::SharpMarker.Tooling;

namespace SharpMarker.Proofs.Demos;

/// <summary>
/// Hold to draw through the real GlobalShortcuts portal in the owned compositor: the daemon registers <c>wayscriber</c> on a private bus,
/// Scroll_Lock is bound with <c>global</c> and held with an acknowledged virtual keyboard. While passthrough passes input through, a click
/// focuses the terminal below; while the key is held, a drag draws and the terminal keeps its focus; the release passes input through again.
/// A configuration reload, a session lock and a portal restart during a hold each end it, and once a fresh session is bound the key draws
/// again.
/// </summary>
internal static class PassthroughHold
{
    internal static readonly Proof Proof = new( ProofGroups.Demo, LocalNames.PassthroughHold, "Hold Scroll_Lock to draw in passthrough through the portal.",
        [ProofOptions.AppOption], [], [], Run );

    private const string Bind = "hl.bind(\"Scroll_Lock\", hl.dsp.global(\"wayscriber:draw-hold\"), {locked=true, ignore_mods=true, transparent=true})";

    private static async Task<JsonObject> Run( ProofOptions options, CancellationToken cancellation )
    {
        await using var overlay = await OwnedOverlay
            .Start( options, 1280, 720, cancellation: cancellation )
            .ConfigureAwait( false );

        var applications = Directory.CreateDirectory( overlay.Private( ConfigTokens.EnvironmentNames.XDGDATAHOME, "applications" ) ).FullName;

        await File
            .WriteAllTextAsync( Path.Combine( applications, ConfigTokens.PathNames.WayscriberDesktop ),
                "[Desktop Entry]\nType=Application\nName=Wayscriber\nExec=/usr/bin/true\n", cancellation )
            .ConfigureAwait( false );

        var portals = Directory.CreateDirectory( overlay.Private( ConfigTokens.EnvironmentNames.XDGCONFIGHOME, ProtocolNames.XdgDesktopPortal ) ).FullName;

        await File
            .WriteAllTextAsync( Path.Combine( portals, PathNames.PortalsConf ), "[preferred]\ndefault=hyprland\n", cancellation )
            .ConfigureAwait( false );

        overlay.Spawn( [WidgetCommands.UsrLibXdgDesktopPortalHyprland], ProtocolNames.PortalBackend );
        var frontend = overlay.Spawn( [WidgetCommands.UsrLibXdgDesktopPortal, WidgetCommands.Verbose], ProtocolNames.PortalFrontend );
        await File
            .AppendAllTextAsync( Path.Combine( overlay.Nested.Root, ToolingTokens.PathNames.HyprLua ), Bind + "\n", cancellation )
            .ConfigureAwait( false );

        await overlay
            .Nested.Control( ["reload"], cancellation )
            .ConfigureAwait( false );

        var terminal = overlay.Nested.Spawn( [WidgetCommands.WestonTerminal], "terminal", confined: true );
        await OwnedOverlay
            .WaitAsync( async ( ) => await Active( overlay )
                .ConfigureAwait( false ) is not null, terminal, "The terminal", cancellation: cancellation )
            .ConfigureAwait( false );

        var target = await Active( overlay )
            .ConfigureAwait( false );

        var config = overlay.Config( LocalNames.PassthroughHoldJson,
            new JsonObject
            {
                [ToolingTokens.PropertyNames.SchemaVersion] = 1,
                [PropertyNames.Session] = new JsonObject { [ToolingTokens.PropertyNames.Save] = false }
            } );

        var app = await overlay
            .Launch( "daemon", [CliOptions.Daemon, CliOptions.Active, CliOptions.Verbose, CliOptions.Config, config], cancellation: cancellation )
            .ConfigureAwait( false );

        var log = overlay.Private( ConfigTokens.EnvironmentNames.XDGSTATEHOME,
            Path.Combine( ConfigTokens.PathNames.Wayscriber, LocalNames.WayscriberLog ) );

        await Bound( log, 1, app, cancellation )
            .ConfigureAwait( false );

        async Task<AppSnapshot> Until( Func<AppSnapshot, bool> condition, string what ) =>
            await app
                .SnapshotUntil( condition, what, cancellation: cancellation )
                .ConfigureAwait( false );

        await overlay
            .Press( PropertyNames.F6 )
            .ConfigureAwait( false );

        await Until( snapshot => Passing( snapshot ), "F6 passing input through" )
            .ConfigureAwait( false );

        var keyboard = await HoldKeyboardDriver
            .Start( overlay, cancellation )
            .ConfigureAwait( false );

        await keyboard
            .Send( WidgetCommands.DownScrollLock )
            .ConfigureAwait( false );

        await Until( snapshot => Drawing( snapshot ) == TokenNames.Held && !Passing( snapshot ), "The held key taking input to draw" )
            .ConfigureAwait( false );

        await overlay
            .Point( "warp 400 300\ndown\nmove 560 380\nup", cancellation )
            .ConfigureAwait( false );

        await Until( snapshot => snapshot.Shapes.Count == 1, "A drag drawing while the key is held" )
            .ConfigureAwait( false );

        Proof.Require( await Active( overlay )
                           .ConfigureAwait( false ) ==
                       target, "Drawing must leave the terminal its focus" );

        await overlay
            .Screenshot( LocalNames.HeldPng )
            .ConfigureAwait( false );

        await keyboard
            .Send( WidgetCommands.UpScrollLock )
            .ConfigureAwait( false );

        await Until( snapshot => Drawing( snapshot ) == TokenNames.Off && Passing( snapshot ), "The release passing input through" )
            .ConfigureAwait( false );

        // A reload drops an armed release, so it ends a hold at once; the daemon binds a fresh session behind a new event fence.
        await keyboard
            .Send( WidgetCommands.DownScrollLock )
            .ConfigureAwait( false );

        await Until( snapshot => Drawing( snapshot ) == TokenNames.Held, "The key held again" )
            .ConfigureAwait( false );

        await overlay
            .Nested.Control( ["reload"], cancellation )
            .ConfigureAwait( false );

        await Until( snapshot => Drawing( snapshot ) == TokenNames.Off && Passing( snapshot ), "The reload ending the hold" )
            .ConfigureAwait( false );

        await keyboard
            .Send( WidgetCommands.UpScrollLock )
            .ConfigureAwait( false );

        await Bound( log, 2, app, cancellation )
            .ConfigureAwait( false );

        await keyboard
            .Send( WidgetCommands.DownScrollLock )
            .ConfigureAwait( false );

        await Until( snapshot => Drawing( snapshot ) == TokenNames.Held, "The key drawing again after the fresh session" )
            .ConfigureAwait( false );

        await keyboard
            .Send( WidgetCommands.UpScrollLock )
            .ConfigureAwait( false );

        await Until( snapshot => Drawing( snapshot ) == TokenNames.Off && Passing( snapshot ), "The release after the fresh session" )
            .ConfigureAwait( false );

        // A session lock takes the keyboard: the hold that had it ends, its release during the lock changes nothing, and input passes
        // through after unlocking.
        await keyboard
            .Send( WidgetCommands.DownScrollLock )
            .ConfigureAwait( false );

        await Until( snapshot => Drawing( snapshot ) == TokenNames.Held && !Passing( snapshot ), "The key held before the lock" )
            .ConfigureAwait( false );

        var socket = overlay.Private( EnvironmentNames.XDGRUNTIMEDIR, overlay.Environment[ToolingTokens.EnvironmentNames.WAYLANDDISPLAY] );
        var locker = overlay.Spawn( [overlay.Options.Dotnet, typeof( Program ).Assembly.Location, WidgetCommands.P0SessionLock, socket],
            ProtocolNames.SessionLock, input: true );

        await OwnedOverlay
            .Wait( ( ) => overlay
                .Trace( ProtocolNames.SessionLock )
                .Split( '\n' )
                .Contains( "locked" ), locker, "The session locking", cancellation: cancellation )
            .ConfigureAwait( false );

        await keyboard
            .Send( WidgetCommands.UpScrollLock )
            .ConfigureAwait( false );

        await locker
            .StandardInput.WriteLineAsync( "unlock".AsMemory( ), cancellation )
            .ConfigureAwait( false );

        await locker
            .StandardInput.FlushAsync( cancellation )
            .ConfigureAwait( false );

        await locker
            .WaitForExitAsync( cancellation )
            .WaitAsync( TimeSpan.FromSeconds( 5 ), cancellation )
            .ConfigureAwait( false );

        await Until( snapshot => Drawing( snapshot ) == TokenNames.Off && Passing( snapshot ), "Input passing through after unlocking" )
            .ConfigureAwait( false );

        // A portal restart during a hold ends it; the restarted portal gets a fresh session, and the key draws again.
        await keyboard
            .Send( WidgetCommands.DownScrollLock )
            .ConfigureAwait( false );

        await Until( snapshot => Drawing( snapshot ) == TokenNames.Held, "The key held before the portal restart" )
            .ConfigureAwait( false );

        frontend.Kill( );
        await frontend
            .WaitForExitAsync( cancellation )
            .ConfigureAwait( false );

        await Until( snapshot => Drawing( snapshot ) == TokenNames.Off && Passing( snapshot ), "The portal restart ending the hold" )
            .ConfigureAwait( false );

        await keyboard
            .Send( WidgetCommands.UpScrollLock )
            .ConfigureAwait( false );

        overlay.Spawn( [WidgetCommands.UsrLibXdgDesktopPortal, WidgetCommands.Verbose], LocalNames.PortalFrontendRestarted );
        await Bound( log, 3, app, cancellation )
            .ConfigureAwait( false );

        await keyboard
            .Send( WidgetCommands.DownScrollLock )
            .ConfigureAwait( false );

        await Until( snapshot => Drawing( snapshot ) == TokenNames.Held, "The key drawing again after the portal restart" )
            .ConfigureAwait( false );

        await keyboard
            .Send( WidgetCommands.UpScrollLock )
            .ConfigureAwait( false );

        await Until( snapshot => Drawing( snapshot ) == TokenNames.Off && Passing( snapshot ), "The release after the portal restart" )
            .ConfigureAwait( false );

        await keyboard
            .Finish( )
            .ConfigureAwait( false );

        await app
            .Stop( HarnessSignal.Terminate )
            .ConfigureAwait( false );

        return new JsonObject
        {
            [LocalNames.PortalSessionBoundForWayscriber] = true,
            [LocalNames.HeldKeyTakesInputAndDraws] = true,
            [ProtocolNames.DrawingKeepsTheTerminalFocus] = true,
            [LocalNames.ReleasePassesInputThrough] = true,
            [LocalNames.ReloadEndsTheHold] = true,
            [LocalNames.FreshSessionAfterTheReloadDrawsAgain] = true,
            [LocalNames.SessionLockEndsTheHoldAndInputPassesThroughAfterUnlocking] = true,
            [LocalNames.PortalRestartEndsTheHoldAndAFreshSessionDrawsAgain] = true
        };
    }

    /// <summary>Waits until the daemon has bound this many global shortcut sessions.</summary>
    private static Task Bound( string log, int sessions, OverlayApp app, CancellationToken cancellation ) => OwnedOverlay.Wait( ( ) => File.Exists( log ) &&
        File
            .ReadAllText( log )
            .Split( '\n' )
            .Count( line => line.Contains( "Global shortcuts bound", StringComparison.Ordinal ) ) >=
        sessions, app.Process, "Global shortcuts session " + sessions, 30, cancellation );

    private static string? Drawing( AppSnapshot snapshot ) => snapshot
        .State[PropertyNames.PropertyNamesDrawing]
        ?.GetValue<string>( );

    private static bool Passing( AppSnapshot snapshot ) => snapshot
                                                               .State[PropertyNames.PassingThrough]
                                                               ?.GetValue<bool>( ) ==
                                                           true;

    private static async Task<string?> Active( OwnedOverlay overlay ) =>
        (await overlay
            .Query( "activewindow" )
            .ConfigureAwait( false ))?[PropertyNames.Address]
        ?.GetValue<string>( );
}

file static class LocalNames
{
    internal const string FreshSessionAfterTheReloadDrawsAgain = "fresh_session_after_the_reload_draws_again";

    internal const string HeldKeyTakesInputAndDraws = "held_key_takes_input_and_draws";

    internal const string HeldPng = "held.png";

    internal const string PassthroughHold = "passthrough-hold";

    internal const string PassthroughHoldJson = "passthrough-hold.json";

    internal const string PortalFrontendRestarted = "portal-frontend-restarted";

    internal const string PortalRestartEndsTheHoldAndAFreshSessionDrawsAgain = "portal_restart_ends_the_hold_and_a_fresh_session_draws_again";

    internal const string PortalSessionBoundForWayscriber = "portal_session_bound_for_wayscriber";

    internal const string ReleasePassesInputThrough = "release_passes_input_through";

    internal const string ReloadEndsTheHold = "reload_ends_the_hold";

    internal const string SessionLockEndsTheHoldAndInputPassesThroughAfterUnlocking = "session_lock_ends_the_hold_and_input_passes_through_after_unlocking";

    internal const string WayscriberLog = "wayscriber.log";
}
