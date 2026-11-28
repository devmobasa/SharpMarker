using SharpMarker.App;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.App.Tests;

public sealed partial class DaemonControlTests
{
    [Fact]
    public void ACommandAfterCreationWaitsForTheFirstFrameAndStartupBoard( )
    {
        using var daemon = new Daemon( mode: "whiteboard" );
        daemon.ShowThroughApplication( );
        var pages = daemon.Controller.State.Session.Document.Scenes.Length;
        daemon.Handle( new CommandRequested( CommandNames.NewScene ) );
        Assert.Equal( pages, daemon.Controller.State.Session.Document.Scenes.Length );
        daemon.PumpUntilShown( );

        Assert.Equal( BoardId.Whiteboard, daemon.Controller.State.Session.Document.ActiveBoard.Id );
        Assert.Equal( pages + 1, daemon.Controller.State.Session.Document.Scenes.Length );
    }

    [Fact]
    public void PendingCommandsAreLimitedToSixteenAndTheNextShowingHasItsOwnBudget( )
    {
        using var daemon = new Daemon( );
        var log = new RecordingLogger( );
        ShowingInternals.Field( daemon.Showing, "_logger", log );
        for ( var index = 0; index < 20; index++ )
        {
            daemon.Handle( new CommandRequested( CommandNames.NewScene ) );
        }

        daemon.ApplyLifecycle( );
        daemon.PumpUntilShown( );
        Assert.Equal( 17, daemon.Controller.State.Session.Document.Scenes.Length );
        Assert.Single( log.Warnings );
        daemon.Handle( new CommandRequested( CommandNames.Exit ) );
        daemon.ApplyLifecycle( );
        for ( var index = 0; index < 20; index++ )
        {
            daemon.Handle( new CommandRequested( CommandNames.NewScene ) );
        }

        daemon.ApplyLifecycle( );
        daemon.PumpUntilShown( );
        Assert.Equal( 33, daemon.Controller.State.Session.Document.Scenes.Length );
        Assert.Equal( 2, log.Warnings.Count );
    }

    [Fact]
    public void ExitOnAnIdleHiddenOverlayDoesNotSuspendItOrStartAHide( )
    {
        using var daemon = new Daemon( );
        daemon.Controller.Execute( CommandNames.TogglePresenterMode );
        daemon.Handle( new CommandRequested( CommandNames.Exit ) );
        daemon.ApplyLifecycle( );

        Assert.Equal( DaemonAction.None, daemon.QueuedAction );
        Assert.Equal( ChromeMode.Presenter, daemon.Controller.State.ChromeMode );
        Assert.Null( daemon.Overlay );
    }

    [Fact]
    public void OrdinaryExitKeepsAnAlreadyRequestedReopening( )
    {
        using var daemon = new Daemon( );
        daemon.ShowThroughApplication( );
        daemon.PumpUntilShown( );
        daemon.Handle( new ToggleRequested( TimeProvider.System.GetTimestamp( ) ) );
        daemon.Handle( new CommandRequested( CommandNames.NewScene ) );
        var exit = daemon.Controller.Handle( new KeyEvent( TimeProvider.System.GetTimestamp( ), KeyCode.Escape, "", true, false, Modifiers.None ) );
        Assert.Contains( exit.Effects, effect => effect is Exit );
        daemon.Run( exit );
        daemon.ApplyLifecycle( );
        Assert.NotNull( daemon.Overlay );
        daemon.PumpUntilShown( );
        Assert.Equal( 2, daemon.Controller.State.Session.Document.Scenes.Length );
    }

    [Theory]
    [InlineData( "enter_rectangle_mode", TestKeys.R )]
    [InlineData( "toggle_help", TestKeys.F1 )]
    [InlineData( "undo", TestKeys.CtrlZ )]
    public void DaemonCommandsMatchKeyExecutionIncludingToolTogglesAndRefusalNotices( string command, string key )
    {
        var keyboard = Scenario.Start( );
        using var daemon = new Daemon( );
        daemon.ShowThroughApplication( );
        daemon.PumpUntilShown( );
        if ( command == CommandNames.EnterRectangleMode )
        {
            keyboard.Command( command );
            daemon.Controller.Execute( command );
        }

        keyboard.Key( key );
        daemon.Handle( new CommandRequested( command ) );

        Assert.Equal( keyboard.App.State.Session.Tools.CurrentTool, daemon.Controller.State.Session.Tools.CurrentTool );
        Assert.Equal( keyboard.App.State.Surfaces.Contains( new( TestSurfaceNames.Help ) ),
            daemon.Controller.State.Surfaces.Contains( new( TestSurfaceNames.Help ) ) );

        Assert.Equal( keyboard.App.State.Notices.Text, daemon.Controller.State.Notices.Text );
        if ( command == CommandNames.Undo )
        {
            Assert.NotNull( daemon.Controller.State.Notices.Text );
        }
    }

    [Fact]
    public void CommandsExcludedByHelpDoNotDismissItOrChangeTheTool( )
    {
        var keyboard = Scenario.Start( );
        using var daemon = new Daemon( );
        daemon.ShowThroughApplication( );
        daemon.PumpUntilShown( );
        keyboard.Key( TestKeys.F1 ).Key( TestKeys.R );
        daemon.Handle( new CommandRequested( CommandNames.ToggleHelp ) );
        daemon.Handle( new CommandRequested( CommandNames.EnterRectangleMode ) );

        Assert.Equal( Tool.Pen, daemon.Controller.State.Session.Tools.CurrentTool );
        Assert.Equal( keyboard.App.State.Session.Tools.CurrentTool, daemon.Controller.State.Session.Tools.CurrentTool );
        Assert.True( daemon.Controller.State.Surfaces.Contains( new( TestSurfaceNames.Help ) ) );
        Assert.Equal( keyboard.App.State.Notices.Text, daemon.Controller.State.Notices.Text );
    }

    [Fact]
    public void AHiddenCommandWaitsForOpeningAndNeverRepeatsWhenTheOpeningHookRunsAgain( )
    {
        using var daemon = new Daemon( mode: "whiteboard" );
        var pages = daemon.Controller.State.Session.Document.Scenes.Length;
        daemon.Handle( new CommandRequested( CommandNames.NewScene ) );
        Assert.Equal( pages, daemon.Controller.State.Session.Document.Scenes.Length );
        daemon.ApplyLifecycle( );
        Assert.Equal( pages, daemon.Controller.State.Session.Document.Scenes.Length );
        var opening = typeof( SharpMarker.Platform.Wayland.WaylandOverlayRuntime ).GetField( "_beforeShown", Flags );
        var callback = Assert.IsType<Action>( opening!.GetValue( daemon.Overlay ) );
        daemon.PumpUntilShown( );

        Assert.Equal( BoardId.Whiteboard, daemon.Controller.State.Session.Document.ActiveBoard.Id );
        Assert.Equal( pages + 1, daemon.Controller.State.Session.Document.Scenes.Length );
        // The runtime repeats this callback after a resize before the first presentation completes.
        callback.Invoke( );
        Assert.Equal( pages + 1, daemon.Controller.State.Session.Document.Scenes.Length );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void CommandsFromACancelledShowingNeverRunOnALaterShowing( bool created )
    {
        using var daemon = new Daemon( );
        daemon.Handle( new CommandRequested( CommandNames.NewScene ) );
        if ( created )
        {
            daemon.ApplyLifecycle( );
        }

        daemon.Handle( new ToggleRequested( TimeProvider.System.GetTimestamp( ) ) );
        daemon.ApplyLifecycle( );
        Assert.Null( daemon.Overlay );
        daemon.Handle( new ShowRequested( ) );
        daemon.ApplyLifecycle( );
        daemon.PumpUntilShown( );

        Assert.Single( daemon.Controller.State.Session.Document.Scenes );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void AReplacementCommandDoesNotReviveCommandsFromTheCancelledShowing( bool created )
    {
        using var daemon = new Daemon( );
        daemon.Handle( new CommandRequested( CommandNames.NewScene ) );
        if ( created )
        {
            daemon.ApplyLifecycle( );
        }

        daemon.Handle( new ToggleRequested( TimeProvider.System.GetTimestamp( ) ) );
        daemon.Handle( new CommandRequested( CommandNames.NewScene ) );
        daemon.ApplyLifecycle( );
        daemon.PumpUntilShown( );

        Assert.Equal( 2, daemon.Controller.State.Session.Document.Scenes.Length );
    }

    [Fact]
    public void ACommandBehindAPendingHideRunsOnceInTheReopenedOverlay( )
    {
        using var daemon = new Daemon( );
        daemon.ShowThroughApplication( );
        daemon.PumpUntilShown( );
        var first = daemon.Overlay;
        daemon.Handle( new ToggleRequested( TimeProvider.System.GetTimestamp( ) ) );
        daemon.Handle( new CommandRequested( CommandNames.NewScene ) );
        daemon.ApplyLifecycle( );
        daemon.PumpUntilShown( );

        Assert.NotSame( first, daemon.Overlay );
        Assert.Equal( 2, daemon.Controller.State.Session.Document.Scenes.Length );
    }

    [Fact]
    public void ExitKeepsAHiddenOverlayHiddenAndCancelsAPendingReopening( )
    {
        using var daemon = new Daemon( );
        daemon.Handle( new CommandRequested( CommandNames.Exit ) );
        daemon.ApplyLifecycle( );
        Assert.Null( daemon.Overlay );

        daemon.Handle( new ShowRequested( ) );
        daemon.ApplyLifecycle( );
        daemon.PumpUntilShown( );
        daemon.Handle( new ToggleRequested( TimeProvider.System.GetTimestamp( ) ) );
        daemon.Handle( new CommandRequested( CommandNames.NewScene ) );
        daemon.Handle( new CommandRequested( CommandNames.Exit ) );
        daemon.ApplyLifecycle( );

        Assert.Null( daemon.Overlay );
        Assert.Single( daemon.Controller.State.Session.Document.Scenes );
    }

    [Fact]
    public void AFailedShowingDoesNotReplayItsCommandOnTheNextActivation( )
    {
        using var daemon = new Daemon( );
        daemon.Handle( new CommandRequested( CommandNames.NewScene ) );
        using ( NativeEnvironmentVariable.Set( "WAYLAND_DISPLAY", "/missing-wayscriber-command-socket" ) )
        {
            using var socket = NativeEnvironmentVariable.Unset( "WAYLAND_SOCKET" );
            daemon.ApplyLifecycleWithoutCompositor( );
        }

        Assert.Null( daemon.Overlay );
        daemon.Handle( new ShowRequested( ) );
        daemon.ApplyLifecycle( );
        daemon.PumpUntilShown( );
        Assert.Single( daemon.Controller.State.Session.Document.Scenes );
    }
}
