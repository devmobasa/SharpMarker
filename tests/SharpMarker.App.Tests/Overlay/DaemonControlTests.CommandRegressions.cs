using SharpMarker.App;
using SharpMarker.TestSupport;

namespace SharpMarker.App.Tests;

public sealed partial class DaemonControlTests
{
    [Theory]
    [InlineData( false, "file" )]
    [InlineData( true, "clipboard" )]
    public void TheRegionAliasStartsTheCaptureChosenByTheDaemonsLiveConfiguration( bool copy, string sink )
    {
        using var daemon = new Daemon( mode: "whiteboard" );
        daemon.ShowThroughApplication( );
        daemon.PumpUntilShown( );
        var config = daemon.Controller.State.Config;
        config = config with { Capture = config.Capture with { CopyToClipboard = copy, RegionReview = false, IncludeDrawings = true } };
        daemon.Handle( new ConfigChanged( new( config, "", null, [] ) ) );
        daemon.Controller.DirectCapture = true;
        daemon.Handle( new CommandRequested( "capture_region" ) );

        Assert.True( daemon.Controller.State.Surfaces.Contains( new( TestSurfaceNames.RegionPicker ) ) );
        // Supply a verified frame, then inspect the chosen capture before its delivery touches files or the clipboard.
        var freeze = daemon.Controller.State.Operations.Admit( OperationSlot.ZoomFreeze, UiText.English.Operations );
        Assert.True( freeze.Accepted );
        OperationCompletion<FrozenCaptured> pixels = new FrozenCaptured( daemon.Controller.State.Scene.Id, new( new( new string( 'f', 64 ) ), true ),
            new byte[] { 1 } );

        daemon.Controller.Handle( new Completed( TimeProvider.System.GetTimestamp( ), freeze.Id, pixels ) );
        var chosen = daemon.Controller.Handle( new KeyEvent( TimeProvider.System.GetTimestamp( ), KeyCode.A, "", true, false, Modifiers.Ctrl ) );
        var capture = Assert.Single( chosen.Effects.OfType<CaptureScreen>( ) );
        Assert.Equal( "region", capture.Area );
        Assert.Equal( sink, capture.Sink );
        Assert.NotNull( capture.Region );
        Assert.False( daemon.Controller.State.Surfaces.Contains( new( TestSurfaceNames.RegionPicker ) ) );
        Assert.NotNull( daemon.Overlay );
    }

    [Fact]
    public void AnUnresolvableDaemonCommandIsLoggedWithoutHidingTheOverlay( )
    {
        using var daemon = new Daemon( );
        daemon.ShowThroughApplication( );
        daemon.PumpUntilShown( );
        var overlay = daemon.Overlay;
        var log = new RecordingLogger( );
        ShowingInternals.Field( daemon.Showing, "_logger", log );
        daemon.Handle( new CommandRequested( "unknown_command" ) );
        daemon.ApplyLifecycle( );

        Assert.Same( overlay, daemon.Overlay );
        Assert.Equal( DaemonAction.None, daemon.QueuedAction );
        Assert.Contains( "unknown_command", Assert.Single( log.Warnings ) );
    }
}
