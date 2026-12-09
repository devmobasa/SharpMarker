using System.Runtime.Versioning;
using SharpMarker.App;
using SharpMarker.Config;
using SharpMarker.Services.Images;
using SharpMarker.Services.Processes;
using SharpMarker.Services.Tray;
using SharpMarker.TestSupport;

namespace SharpMarker.App.Tests;

public sealed partial class DaemonControlTests
{
    /// <summary>No session bus, so links skip the portal and reach the stand-in helper; the portal side has its own tests.</summary>
    private const string NoBus = " ";

    [Fact]
    public void TheMenuAddsCaptureHelpAndSettingsLinksAroundTheBoards( )
    {
        using var daemon = new Daemon( );
        var menu = new TrayMenuModel( ).Capture( daemon.Controller, shown: false, TrayText.English );

        Assert.Equal(
        [
            "Hidden · Transparent · page 1 of 1", "Show overlay", "Turn on passthrough", "Freeze", "Capture", "Recent screenshots",
            "Command palette…", "Help", "", "Transparent", "Whiteboard",
            "Blackboard", "", "Settings…",
            "Session settings…", "Interface language…", "Open config file", "Open log folder", "Copy debug info", "About Wayscriber", "Check for updates",
            "Quit"
        ], menu.Items.Select( item => item.Label ) );

        var capture = Assert.Single( menu.Items, item => !item.Children.IsDefaultOrEmpty );
        Assert.Null( capture.Action );
        Assert.Equal( ["Full screen", "Active window", "Region"], capture.Children.Select( item => item.Label ) );
        Assert.Equal( ["capture_full_screen", "capture_active_window", "capture_region"], capture.Children.Select( item => item.Action!.Command ) );
        Assert.All( capture.Children, item => Assert.True( item.Enabled ) );
        Assert.Equal( menu.All.Count( ), menu.All.Select( item => item.Id ).Distinct( ).Count( ) );
    }

    [Theory]
    [InlineData( "capture_full_screen" )]
    [InlineData( "capture_active_window" )]
    [InlineData( "capture_region" )]
    public void TrayCapturesShowAHiddenOverlayAndRunOnceAsACompositorBindingDoes( string command )
    {
        using var daemon = new Daemon( );

        daemon.Handle( new TrayRequested( new( command ) ) );

        Assert.Equal( DaemonAction.Show, daemon.QueuedAction );
        Assert.Equal( [command], daemon.Pending.Commands.Select( queued => queued.Name ) );
        Assert.Null( daemon.Overlay );
    }

    [Fact]
    public void TrayHelpShowsAHiddenOverlayWithHelpOpen( )
    {
        using var daemon = new Daemon( );

        daemon.Handle( new TrayRequested( new( "toggle_help" ) ) );
        daemon.ApplyLifecycle( );
        daemon.PumpUntilShown( );

        Assert.True( daemon.Controller.State.Surfaces.Contains( new( TestSurfaceNames.Help ) ) );
        Assert.Empty( daemon.Pending.Commands );
    }

    [Theory]
    [InlineData( UiLanguageNames.English, "Session settings…" )]
    [InlineData( UiLanguageNames.SimplifiedChinese, "会话设置…" )]
    public async Task TraySessionSettingsOpensSettingsAtTheSessionPage( string language, string caption )
    {
        var root = Directory.CreateTempSubdirectory( "sm-session-launch-" );
        try
        {
            // The bundle lookup needs an executable path, but the injected launcher never starts it.
            File.WriteAllText( Path.Combine( root.FullName, "wayscriber-configurator" ), "" );
            var called = new TaskCompletionSource<HelperCommand>( TaskCreationOptions.RunContinuationsAsynchronously );
            using var daemon = new Daemon( launcher: ( command, _ ) =>
            {
                called.SetResult( command );

                return Task.FromResult( new CompanionResult( null ) );
            }, companionDirectory: root.FullName, language: language );
            var snapshot = new TrayMenuModel( ).Capture( daemon.Controller, shown: false, ApplicationLanguages.Shipped.Resolve( language ).Text.Tray );
            var item = Assert.Single( snapshot.Items, item => item.Label == caption );

            daemon.Handle( new TrayRequested( Assert.IsType<TrayAction>( item.Action ) ) );
            daemon.DrainUntil( ( ) => called.Task.IsCompleted );

            var arguments = (await called.Task).Arguments;
            Assert.Equal( ["--section", "session", "--ui-language", language], arguments.Skip( 3 ) );
            Assert.Null( daemon.Overlay );
        }
        finally
        {
            root.Delete( true );
        }
    }

    [Fact]
    [SupportedOSPlatform( "linux" )]
    public void TheConfigFileAndLogFolderOpenWhileAMissingFileIsRefusedAndNotCreated( )
    {
        using var helper = new StandInTool( "printf '%s\\n' \"$#\" \"$1\" >> \"$0.calls\"\n" );
        using var notifier = new StandInTool( "printf '%s\\n' \"$*\" >> \"$0.calls\"\n" );
        using var daemon = LinkDaemon( helper.Path, notifier );
        var config = (( ConfigurationStore ) daemon.Field( "_configStore" )!).WritePath;
        var state = (( AppPaths ) daemon.Field( "_paths" )!).StateDirectory;

        daemon.Handle( new TrayRequested( new( "open_config_file" ) ) );
        // The helper records its call before its completion reaches the owner, so the next link waits for the first to let the overlay go.
        daemon.DrainUntil( ( ) => helper.Calls( ).Length == 2 && !daemon.Controller.State.Operations.IsHeld( OperationHold.Overlay ) );
        daemon.Handle( new TrayRequested( new( "open_log_folder" ) ) );
        daemon.DrainUntil( ( ) => helper.Calls( ).Length == 4 && !daemon.Controller.State.Operations.IsHeld( OperationHold.Overlay ) );

        Assert.Equal( ["1", new Uri( config ).AbsoluteUri, "1", new Uri( state ).AbsoluteUri], helper.Calls( ) );

        File.Delete( config );
        daemon.Handle( new TrayRequested( new( "open_config_file" ) ) );
        daemon.DrainUntil( ( ) => notifier.Calls( ).Length > 0 );

        Assert.Equal( $"--app-name=Wayscriber Open config file Could not open the config file: {config} does not exist",
            Assert.Single( notifier.Calls( ) ) );

        Assert.False( File.Exists( config ) );
        Assert.Equal( 4, helper.Calls( ).Length );
    }

    /// <summary>
    /// The desktop may ask which application opens the file, and waits for the person. Meanwhile the opening holds the overlay's foreground
    /// as Settings does: activation cannot show the overlay over the chooser, and another link is refused with a notification while hidden.
    /// Closing the chooser ends the hold, and its refusal is reported in the tray's words.
    /// </summary>
    [Fact]
    [SupportedOSPlatform( "linux" )]
    public async Task ActivationCannotCoverATrayLinksChooserAndClosingItReleasesTheOverlay( )
    {
        using var bus = PrivateBus.Start( );
        await using var portal = await FakePortal.StartAsync( bus.Address, FakeBehavior.RespondWhenReleased( 2 ) );

        using var notifier = new StandInTool( "printf '%s\\n' \"$*\" >> \"$0.calls\"\n" );
        using var daemon = LinkDaemon( Path.Combine( notifier.Folder, "missing-helper" ), notifier, bus.Address );

        daemon.Handle( new TrayRequested( new( "open_config_file" ) ) );
        daemon.DrainUntil( ( ) => portal.OpenUriCalls.Count == 1 );
        daemon.Handle( new ShowRequested( ) );
        daemon.ApplyLifecycle( );
        daemon.Handle( new TrayRequested( new( "open_log_folder" ) ) );
        daemon.DrainUntil( ( ) => notifier.Calls( ).Length == 2 );

        Assert.Null( daemon.Overlay );
        Assert.True( daemon.Controller.State.Operations.IsBusy( OperationSlot.TrayLink ) );
        Assert.Contains( notifier.Calls( ), call => call.EndsWith( "Show overlay Finish the current operation first: Open link", StringComparison.Ordinal ) );
        Assert.Contains( "--app-name=Wayscriber Open log folder Could not open the log folder: Finish the current interaction before using the tray",
            notifier.Calls( ) );

        portal.ReleaseReply( );
        daemon.DrainUntil( ( ) => notifier.Calls( ).Length == 3 );

        Assert.False( daemon.Controller.State.Operations.IsBusy( OperationSlot.TrayLink ) );
        Assert.StartsWith( "--app-name=Wayscriber Open config file Could not open the config file: ", notifier.Calls( )[2], StringComparison.Ordinal );
        daemon.Handle( new ShowRequested( ) );
        daemon.ApplyLifecycle( );
        daemon.PumpUntilShown( );
        Assert.Single( portal.OpenUriCalls );
    }

    /// <summary>A shown overlay is unmapped before the chooser can show, stays unmapped while it is open, and returns once the file opens.</summary>
    [Fact]
    [SupportedOSPlatform( "linux" )]
    public async Task AShownOverlayMakesWayForATrayLinksChooserUntilItCloses( )
    {
        using var bus = PrivateBus.Start( );
        await using var portal = await FakePortal.StartAsync( bus.Address, FakeBehavior.RespondWhenReleased( 0 ) );

        using var notifier = new StandInTool( "printf '%s\\n' \"$*\" >> \"$0.calls\"\n" );
        using var daemon = LinkDaemon( Path.Combine( notifier.Folder, "missing-helper" ), notifier, bus.Address );
        daemon.ShowThroughApplication( );
        daemon.PumpUntilShown( );

        daemon.Handle( new TrayRequested( new( "open_config_file" ) ) );
        daemon.PumpUntil( ( ) => portal.OpenUriCalls.Count == 1 );

        Assert.Contains( "wl_surface.attach null", daemon.Requests );
        Assert.False( RemappedAfterUnmap( daemon ) );
        Assert.True( daemon.Controller.State.Operations.IsHeld( OperationHold.Overlay ) );

        portal.ReleaseReply( );
        daemon.PumpUntil( ( ) => !daemon.Controller.State.Operations.IsBusy( OperationSlot.TrayLink ) && RemappedAfterUnmap( daemon ) );

        Assert.False( daemon.Controller.State.Operations.IsBusy( OperationSlot.TrayLink ) );
        Assert.True( RemappedAfterUnmap( daemon ) );
    }

    private static bool RemappedAfterUnmap( Daemon daemon )
    {
        var requests = daemon.Requests.ToArray( );
        var unmapped = Array.IndexOf( requests, "wl_surface.attach null" );

        return unmapped >= 0 &&
               requests
                   .Skip( unmapped + 1 )
                   .Any( request => request.StartsWith( "wl_surface.attach ", StringComparison.Ordinal ) && request != "wl_surface.attach null" );
    }

    /// <summary>
    /// A daemon whose links open through <paramref name="bus"/> and <paramref name="helper"/>, and notify through
    /// <paramref name="notifier"/>.
    /// </summary>
    [SupportedOSPlatform( "linux" )]
    private static Daemon LinkDaemon( string helper, StandInTool notifier, string bus = NoBus )
    {
        var tools = TestDesktopTools.Create( ) with { DesktopBus = bus, Helper = new DesktopHelper( helper ), Notifier = notifier.Path };

        return new Daemon( tools: tools );
    }
}
