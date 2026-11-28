using System.Text.Json.Nodes;
using SharpMarker.Proofs.Measurements;
using SharpMarker.Tooling;
using ConfigTokens = global::SharpMarker.Config;
using ToolingTokens = global::SharpMarker.Tooling;

namespace SharpMarker.Proofs.Demos;

/// <summary>
/// Starts the daemon hidden, refuses a second one, shows and hides it with SIGUSR1 and control clients, and drives Save As, Rename
/// and a failed Open through the real session panel before a clean SIGTERM exit.
/// </summary>
internal static partial class Phase7Daemon
{
    internal static readonly Proof Proof = new( ProofGroups.Demo, ProtocolNames.Phase7Daemon, "Show, hide, save, rename and stop the daemon.",
        [ProofOptions.AppOption], [], [], Run );

    private const string Typed = "Kept across daemon hide";

    /// <summary>The daemon under test, its session file and the steps that drive it.</summary>
    private sealed class Daemon( OwnedOverlay overlay, string config, CancellationToken cancellation )
    {
        private readonly string _session = overlay.Private( ConfigTokens.EnvironmentNames.XDGSTATEHOME, ProtocolNames.DaemonWayscriber );

        private OverlayApp? _app;

        private OverlayApp App => _app ?? throw new InvalidOperationException( "The daemon has not started." );

        private string[] Arguments( string mode ) => mode == CliOptions.Daemon
            ? [CliOptions.Daemon, CliOptions.Verbose, CliOptions.Config, config, CliOptions.Session, _session]
            : [CliOptions.Verbose, CliOptions.Config, config, CliOptions.Session, _session, mode];

        /// <summary>A hidden daemon saves nothing, refuses a second daemon, and shows for --active clients without toggling off.</summary>
        public async Task StartHidden( )
        {
            // The capture trace shows what each showing committed first; each showing writes its own when it hides.
            _app = await overlay
                .Launch( "daemon", Arguments( CliOptions.Daemon ),
                    new Dictionary<string, string> { [ToolingTokens.EnvironmentNames.WAYSCRIBERCADENCETRACE] = "1" }, mapped: false,
                    cancellation: cancellation )
                .ConfigureAwait( false );

            await Task
                .Delay( 500, cancellation )
                .ConfigureAwait( false );

            Proof.Require( !App.Process.HasExited &&
                           !await overlay
                               .Mapped( )
                               .ConfigureAwait( false ), "The daemon must start running and hidden" );

            Proof.Require( !File.Exists( _session ), "An unused hidden daemon must not save a session" );
            var second = await Client( ProtocolNames.SecondDaemon, CliOptions.Daemon )
                .ConfigureAwait( false );

            Proof.Require( second == 1, "A second daemon must be refused with exit code 1, not " + second );
            var forwarded = await Client( ProtocolNames.ForwardedActive, CliOptions.Active )
                .ConfigureAwait( false );

            Proof.Require( forwarded == 0, "An --active client must forward to the daemon and exit 0, not " + forwarded );
            await OwnedOverlay
                .WaitAsync( overlay.Mapped, App.Process, "The daemon shown by --active", cancellation: cancellation )
                .ConfigureAwait( false );

            var visible = await Client( ProtocolNames.AlreadyVisibleActive, CliOptions.Active )
                .ConfigureAwait( false );

            Proof.Require( visible == 0, "A second --active client must exit 0, not " + visible );
            Proof.Require( await overlay
                .Mapped( )
                .ConfigureAwait( false ), "A show-only control client must not toggle a visible daemon off" );

            await Task
                .Delay( 400, cancellation )
                .ConfigureAwait( false );
        }

        /// <summary>
        /// <c>--toggle --frozen</c> shows the hidden daemon frozen: a verified freeze at 100%, read once, and explicit, so zooming in and back
        /// to 100% keeps it. Its capture trace shows that the first frame it showed restored that freeze, after the transparent frame. Hidden
        /// again and shown by the activation signal, the overlay starts live, without another capture.
        /// </summary>
        public async Task<int> OpenFrozen( )
        {
            await Toggle( ( ) => true, "Hiding before opening frozen" )
                .ConfigureAwait( false );

            await Task
                .Delay( 300, cancellation )
                .ConfigureAwait( false );

            var client = await overlay
                .Launch( ProtocolNames.ToggleFrozen, [CliOptions.Toggle, CliOptions.Frozen], diagnostics: false, mapped: false, cancellation: cancellation )
                .ConfigureAwait( false );

            var code = await client
                .Exit( 8 )
                .ConfigureAwait( false );

            Proof.Require( code == 0, "--toggle --frozen must exit 0, not " + code );
            await OwnedOverlay
                .WaitAsync( overlay.Mapped, App.Process, "The daemon shown frozen", cancellation: cancellation )
                .ConfigureAwait( false );

            var frozen = await App
                .SnapshotUntil( snapshot => snapshot
                                                .State[PropertyNames.Viewport]?[PropertyNames.Frozen]?[PropertyNames.Verified]
                                                ?.GetValue<bool>( ) ==
                                            true &&
                                            snapshot
                                                .State[PropertyNames.Viewport]?[PropertyNames.Zoom]
                                                ?.GetValue<double>( ) ==
                                            1, "--toggle --frozen must open with a verified explicit freeze", cancellation: cancellation )
                .ConfigureAwait( false );

            var captures = frozen.State[PropertyNames.DesktopCaptures]!.GetValue<int>( );
            Proof.Require( captures == 1, "Opening frozen must read the desktop once, not " + captures + " times" );
            await overlay
                .Screenshot( ProtocolNames.OpenedFrozenPng )
                .ConfigureAwait( false );

            await overlay
                .Chord( PropertyNames.Equal, "ctrl", "alt" )
                .ConfigureAwait( false );

            await App
                .SnapshotUntil( snapshot => snapshot
                                                .State[PropertyNames.Viewport]?[PropertyNames.Zoom]
                                                ?.GetValue<double>( ) >
                                            1, "Zooming in on the opened freeze", cancellation: cancellation )
                .ConfigureAwait( false );

            await overlay
                .Chord( PropertyNames.Value0, "ctrl", "alt" )
                .ConfigureAwait( false );

            var reset = await App
                .SnapshotUntil( snapshot => snapshot
                                                .State[PropertyNames.Viewport]?[PropertyNames.Zoom]
                                                ?.GetValue<double>( ) ==
                                            1, "Returning to 100% on the opened freeze", cancellation: cancellation )
                .ConfigureAwait( false );

            Proof.Require( reset
                               .State[PropertyNames.Viewport]?[PropertyNames.Frozen]?[PropertyNames.Verified]
                               ?.GetValue<bool>( ) ==
                           true &&
                           reset.State[PropertyNames.DesktopCaptures]!.GetValue<int>( ) == captures,
                "The opened freeze must be explicit: back at 100% it must still hold" );

            // The next toggle is outside the configured debounce window.
            await Task
                .Delay( 300, cancellation )
                .ConfigureAwait( false );

            await Toggle( ( ) => true, "Hiding the frozen overlay" )
                .ConfigureAwait( false );

            await OwnedOverlay
                .WaitAsync( ( ) => Task.FromResult( ShownFrozenFirst( App.Log ) ), App.Process,
                    "The overlay opened frozen must first show the freeze it started, committed after its transparent frame and holding the frozen desktop",
                    cancellation: cancellation )
                .ConfigureAwait( false );

            await Task
                .Delay( 300, cancellation )
                .ConfigureAwait( false );

            await Show( )
                .ConfigureAwait( false );

            var live = await App
                .SnapshotUntil( snapshot => snapshot
                    .State[PropertyNames.Viewport]?[PropertyNames.Frozen] is null, "Showing again must start live", cancellation: cancellation )
                .ConfigureAwait( false );

            Proof.Require( live.State[PropertyNames.DesktopCaptures]!.GetValue<int>( ) == captures, "Showing without --frozen must not capture" );
            await Task
                .Delay( 400, cancellation )
                .ConfigureAwait( false );

            return captures;
        }

        /// <summary>
        /// Whether a showing's first shown frame restored a freeze: one committed after that freeze's transparent frame, with the frozen
        /// desktop already in it. Only a showing opened frozen restores a freeze first; a live showing's first frame restores nothing.
        /// </summary>
        private static bool ShownFrozenFirst( string log )
        {
            var trace = CaptureBlink.Trace( log );

            return trace.Any( shown =>
                shown is { Phase: ProtocolNames.FirstShown, Operation: not 0 } &&
                trace.Any( entry => entry.Operation == shown.Operation && entry.Phase == ProtocolNames.HiddenCommit && entry.Now < shown.Now ) &&
                trace.Any( entry => entry.Operation == shown.Operation && entry.Phase == ProtocolNames.RestoreFrozen ) );
        }

        private async Task<int> Client( string name, string mode )
        {
            var client = await overlay
                .Launch( name, Arguments( mode ), diagnostics: false, mapped: false, cancellation: cancellation )
                .ConfigureAwait( false );

            return await client
                .Exit( 8 )
                .ConfigureAwait( false );
        }

        /// <summary>Types a text, hides with SIGUSR1, which saves, and shows again outside the toggle debounce.</summary>
        public async Task<JsonNode> SaveOnHide( )
        {
            await overlay
                .Press( PropertyNames.T )
                .ConfigureAwait( false );

            await overlay
                .Point( "warp 300 300\ndown\nup", cancellation )
                .ConfigureAwait( false );

            await overlay
                .Type( Typed )
                .ConfigureAwait( false );

            await Toggle( ( ) => File.Exists( _session ), "Hiding saves the session" )
                .ConfigureAwait( false );

            Proof.Require( !App.Process.HasExited, "Hiding must keep the daemon running" );
            var text = await File
                .ReadAllTextAsync( _session, cancellation )
                .ConfigureAwait( false );

            Proof.Require( text.Contains( Typed, StringComparison.Ordinal ), "Hiding must commit and save the typed text" );

            // The next deliberate toggle is outside the configured debounce window.
            await Task
                .Delay( 300, cancellation )
                .ConfigureAwait( false );

            await Show( )
                .ConfigureAwait( false );

            await Task
                .Delay( 400, cancellation )
                .ConfigureAwait( false );

            return JsonNode.Parse( text )!;
        }

        /// <summary>Hides with SIGUSR1 and waits until the overlay is unmapped and the condition holds.</summary>
        private async Task Toggle( Func<bool> condition, string what )
        {
            App.Signal( HarnessSignal.Activate );
            await OwnedOverlay
                .WaitAsync( async ( ) => !await overlay
                                             .Mapped( )
                                             .ConfigureAwait( false ) &&
                                         condition( ), App.Process, what, cancellation: cancellation )
                .ConfigureAwait( false );
        }

        private async Task Show( )
        {
            App.Signal( HarnessSignal.Activate );
            await OwnedOverlay
                .WaitAsync( overlay.Mapped, App.Process, "Showing the daemon", cancellation: cancellation )
                .ConfigureAwait( false );
        }

        /// <summary>A snapshot whose UI tree and session are kept as the latest evidence.</summary>
        public async Task<AppSnapshot> Snapshot( )
        {
            var snapshot = await App
                .Snapshot( cancellation: cancellation )
                .ConfigureAwait( false );

            File.Copy( snapshot.Image + StorageNames.UiJson, Path.Combine( overlay.Output, PathNames.LatestUiJson ), overwrite: true );
            File.Copy( snapshot.Image + StorageNames.SessionJson, Path.Combine( overlay.Output, PathNames.LatestSessionJson ), overwrite: true );

            return snapshot;
        }

        private async Task<string?> SessionName( ) => (await Snapshot( )
                .ConfigureAwait( false ))
            .Session[PropertyNames.Info]?[ToolingTokens.PropertyNames.Name]
            ?.GetValue<string>( );

        /// <summary>Clicks the session panel row with this label.</summary>
        private async Task Row( string label )
        {
            var row = (await Snapshot( )
                    .ConfigureAwait( false ))
                .Ui.OfType<JsonObject>( )
                .First( node => node[PropertyNames.Label]
                                    ?.GetValue<string>( ) ==
                                label );

            var (x, y) = OwnedOverlay.Center( row );
            await overlay
                .Point( $"warp {x} {y}\ndown\nup", cancellation )
                .ConfigureAwait( false );

            await Task
                .Delay( 100, cancellation )
                .ConfigureAwait( false );
        }

        /// <summary>Saves a named copy through Save As in the session panel and returns its file.</summary>
        public async Task<string> SaveAs( )
        {
            await overlay
                .Palette( "Manage sessions" )
                .ConfigureAwait( false );

            await Snapshot( )
                .ConfigureAwait( false );

            await Row( "Save As…" )
                .ConfigureAwait( false );

            var prompt = await Snapshot( )
                .ConfigureAwait( false );

            Proof.Require( prompt
                .Nodes( PropertyNames.SessionName )
                .Any( ), "Save As must ask for a session name" );

            await overlay
                .Type( "Daemon copy" )
                .ConfigureAwait( false );

            var typed = await Snapshot( )
                .ConfigureAwait( false );

            Proof.Require( typed
                .Nodes( PropertyNames.SessionName )
                .Any( node => node[PropertyNames.Label]
                                  ?.GetValue<string>( ) ==
                              TokenNames.DaemonCopy ), "The name field must show the typed name" );

            await overlay
                .Press( PropertyNames.Return )
                .ConfigureAwait( false );

            await OwnedOverlay
                .WaitAsync( async ( ) => await SessionName( )
                                             .ConfigureAwait( false ) ==
                                         TokenNames.DaemonCopy, App.Process, "The session adopting the name Daemon copy", cancellation: cancellation )
                .ConfigureAwait( false );

            await overlay
                .Palette( "Manage sessions" )
                .ConfigureAwait( false );

            await overlay
                .Screenshot( ProtocolNames.SessionCopyPng )
                .ConfigureAwait( false );

            var copy = Path.Combine( overlay.Environment[ConfigTokens.EnvironmentNames.XDGDATAHOME], ConfigTokens.PathNames.Wayscriber,
                ConfigTokens.PathNames.Sessions, PathNames.DaemonCopyWayscriber );

            Proof.Require( File.Exists( copy ), "Save As must write " + copy );

            return copy;
        }

        /// <summary>Renames the copy and hides at once, without waiting for the file operation to finish.</summary>
        public async Task RenameThenHide( string copy )
        {
            await Row( "Rename…" )
                .ConfigureAwait( false );

            await overlay
                .Chord( PropertyNames.A, "ctrl" )
                .ConfigureAwait( false );

            await overlay
                .Type( "Renamed daemon" )
                .ConfigureAwait( false );

            await overlay
                .Press( PropertyNames.Return )
                .ConfigureAwait( false );

            var renamed = Path.Combine( Path.GetDirectoryName( copy )!, PathNames.RenamedDaemonWayscriber );
            await Toggle( ( ) => File.Exists( renamed ), "Hiding right after Rename" )
                .ConfigureAwait( false );

            Proof.Require( !File.Exists( copy ), "Hide must not recreate the old name after Rename" );
            Proof.Require( (await File
                .ReadAllTextAsync( renamed, cancellation )
                .ConfigureAwait( false )).Contains( Typed, StringComparison.Ordinal ), "The renamed session must keep the typed text" );

            await Task
                .Delay( 300, cancellation )
                .ConfigureAwait( false );

            await Show( )
                .ConfigureAwait( false );

            await OwnedOverlay
                .WaitAsync( async ( ) => await SessionName( )
                                             .ConfigureAwait( false ) ==
                                         TokenNames.RenamedDaemon, App.Process, "The session adopting the name Renamed daemon", cancellation: cancellation )
                .ConfigureAwait( false );

            await overlay
                .Screenshot( ProtocolNames.RenamedAfterHidePng )
                .ConfigureAwait( false );
        }

        /// <summary>A stale recent entry fails to open, but must keep the current session and must not poison a clean exit.</summary>
        public async Task FailedOpen( )
        {
            await overlay
                .Palette( "Manage sessions" )
                .ConfigureAwait( false );

            var catalogue = JsonNode.Parse( await File
                .ReadAllTextAsync(
                    overlay.Private( ConfigTokens.EnvironmentNames.XDGSTATEHOME,
                        Path.Combine( ConfigTokens.PathNames.Wayscriber, ConfigTokens.PathNames.RecentSessionsJson ) ), cancellation )
                .ConfigureAwait( false ) )!;

            var original = catalogue[PropertyNames.Sessions]!
                .AsArray( )
                .First( entry => entry?[PropertyNames.Path]
                                     ?.GetValue<string>( ) ==
                                 _session )!;

            File.Delete( _session );
            File.Delete( _session + PathNames.BackupSuffix );
            await Row( "Open recent · " + original[PropertyNames.DisplayName]!.GetValue<string>( ) )
                .ConfigureAwait( false );

            await OwnedOverlay
                .Wait( ( ) => App.Log.Contains( "Session operation failed:", StringComparison.Ordinal ), App.Process, "The failed Open",
                    cancellation: cancellation )
                .ConfigureAwait( false );

            Proof.Require( await SessionName( )
                               .ConfigureAwait( false ) ==
                           TokenNames.RenamedDaemon, "A failed Open must keep the current session" );
        }

        /// <summary>Closes the panel and the overlay with Escape, then stops the daemon with SIGTERM.</summary>
        public async Task Exit( string copy )
        {
            await overlay
                .Press( ConfigTokens.PropertyNames.Escape )
                .ConfigureAwait( false );

            // The panel closes first; with nothing left, one Escape offers to close and the next confirms.
            await overlay
                .Press( ConfigTokens.PropertyNames.Escape )
                .ConfigureAwait( false );

            await overlay
                .Press( ConfigTokens.PropertyNames.Escape )
                .ConfigureAwait( false );

            await OwnedOverlay
                .WaitAsync( async ( ) => !await overlay
                    .Mapped( )
                    .ConfigureAwait( false ), App.Process, "Closing the overlay", cancellation: cancellation )
                .ConfigureAwait( false );

            Proof.Require( !App.Log.Contains( "Overlay closed:", StringComparison.Ordinal ), "User Exit was logged as a compositor close" );
            Proof.Require( !App.Process.HasExited, "Closing the overlay must keep the daemon running" );
            App.Signal( HarnessSignal.Terminate );
            var code = await App
                .Exit( )
                .ConfigureAwait( false );

            Proof.Require( code == 0, "Failed Open poisoned the final exit: " + code );
            Proof.Require( !File.Exists( copy ), "Shutdown must save the adopted name" );
        }
    }
}
