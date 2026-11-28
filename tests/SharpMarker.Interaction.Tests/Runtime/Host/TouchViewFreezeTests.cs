using SharpMarker.Config;
using SharpMarker.Domain;

namespace SharpMarker.Interaction.Tests;

public sealed class TouchViewFreezeTests
{
    [Fact]
    public void ViewWaitsForPixelsThenAppliesTheAccumulatedTransformOnceAndCapturesOnlyOnce( )
    {
        var touch = new TouchViewDriver( false );
        var before = touch.App.State.Viewport;
        touch.Join( );
        touch.Move( 280, 520 );
        var capture = Assert.Single( touch.Scenario.Effects.OfType<CaptureBackground>( ) );
        touch.Move( 260, 560 );
        Assert.Equal( before, touch.App.State.Viewport );
        Assert.Contains( touch.App.Build( ), node => node.Key.Owner == "zoom-pill:value" && node.Payload is WidgetVisual { Label: "150%" } );
        var pixels = new FrozenBackground( new( new string( 'c', 64 ) ), true );
        touch.Scenario.Complete( capture, new FrozenCaptured( touch.Scenario.Scene.Id, pixels, new byte[] { 1 } ) );
        Assert.Equal( 1.5f, touch.App.State.Viewport.Zoom, 5 );
        Assert.Equal( pixels, touch.App.State.Viewport.Frozen );
        Assert.Single( touch.Scenario.Effects.OfType<InstallFrozenAsset>( ) );

        for ( var index = 0; index < 3; index++ )
        {
            touch.Move( 280, 520 );
            touch.Move( 300, 500 );
            Assert.Equal( 1, touch.App.State.Viewport.Zoom );
            Assert.Equal( pixels, touch.App.State.Viewport.Frozen );
            touch.Move( 280, 520 );
        }

        Assert.Single( touch.Scenario.Effects.OfType<CaptureBackground>( ) );
        touch.Move( 300, 500 );
        touch.Up( 1, 300 );
        Assert.Null( touch.App.State.Viewport.Frozen );
    }

    [Fact]
    public void EndingAtOneHundredPercentKeepsTheUsersFreeze( )
    {
        var touch = new TouchViewDriver( false );
        touch.Scenario.Command( CommandNames.ToggleFreeze );
        var capture = Assert.Single( touch.Scenario.Effects.OfType<CaptureBackground>( ) );
        var pixels = new FrozenBackground( new( new string( 'd', 64 ) ), true );
        touch.Scenario.Complete( capture, new FrozenCaptured( touch.Scenario.Scene.Id, pixels, new byte[] { 1 } ) );
        touch.Join( );
        touch.Move( 280, 520 );
        touch.Move( 300, 500 );
        touch.Up( 1, 300 );

        Assert.Equal( 1, touch.App.State.Viewport.Zoom );
        Assert.Equal( pixels, touch.App.State.Viewport.Frozen );
        Assert.True( touch.App.State.Freeze.HeldByUser );
        Assert.Single( touch.Scenario.Effects.OfType<CaptureBackground>( ) );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void FailedOrStaleCaptureEndsZoomAndDoesNotRequestOrReportAgain( bool stale )
    {
        var touch = new TouchViewDriver( false );
        touch.Join( );
        touch.Move( 280, 520 );
        var capture = Assert.Single( touch.Scenario.Effects.OfType<CaptureBackground>( ) );
        var revision = touch.App.State.Notices.Revision;
        if ( stale )
        {
            var pixels = new FrozenBackground( new( new string( 'e', 64 ) ), true );
            touch.Scenario.Complete( capture, new FrozenCaptured( new SceneId( Guid.NewGuid( ) ), pixels, new byte[] { 1 } ) );
        }
        else
        {
            touch.Scenario.Complete( capture, OperationCompletion<FrozenCaptured>.Failed( "capture failed" ) );
        }

        Assert.Equal( 1, touch.App.State.Viewport.Zoom );
        Assert.Null( touch.App.State.Viewport.Frozen );
        Assert.False( touch.App.IsViewGestureActive );
        Assert.Equal( revision + 1, touch.App.State.Notices.Revision );
        var notice = touch.App.State.Notices.Text;
        var deadline = touch.App.State.Notices.Deadline;
        Assert.False( string.IsNullOrEmpty( notice ) );
        touch.Scenario.Wait( 100 );
        touch.Move( 260, 540 );
        touch.Move( 250, 550 );
        Assert.Equal( notice, touch.App.State.Notices.Text );
        Assert.Equal( deadline, touch.App.State.Notices.Deadline );
        Assert.Single( touch.Scenario.Effects.OfType<CaptureBackground>( ) );
    }

    [Fact]
    public void CancelPendingCaptureReleasesItsIdentityAndLatePixelsCannotZoomTheView( )
    {
        var touch = new TouchViewDriver( false );
        touch.Join( );
        touch.Move( 280, 520 );
        var capture = Assert.Single( touch.Scenario.Effects.OfType<CaptureBackground>( ) );
        touch.Scenario.Send( new TouchCanceled( 0, 1, TouchCancelReason.Compositor, true ) );
        Assert.Contains( touch.Scenario.Effects, effect => effect is CancelOperation cancel && cancel.Operation == capture.Operation );
        var pixels = new FrozenBackground( new( new string( 'f', 64 ) ), true );
        touch.Scenario.Complete( capture, new FrozenCaptured( touch.Scenario.Scene.Id, pixels, new byte[] { 1 } ) );

        Assert.Equal( 1, touch.App.State.Viewport.Zoom );
        Assert.Null( touch.App.State.Viewport.Frozen );
        Assert.DoesNotContain( touch.Scenario.Effects, effect => effect is InstallFrozenAsset );
    }

    [Fact]
    public void ANewerCaptureIsNotAdoptedOrCanceledByTheOldGesturesLease( )
    {
        var touch = new TouchViewDriver( false );
        touch.Join( );
        touch.Move( 280, 520 );
        var old = Assert.Single( touch.Scenario.Effects.OfType<CaptureBackground>( ) );
        touch.Scenario.Command( CommandNames.ZoomIn );
        var current = touch.Scenario.Effects.OfType<CaptureBackground>( ).Last( );
        Assert.NotEqual( old.Operation, current.Operation );
        var view = touch.App.State.Viewport;
        touch.Scenario.Send( new TouchCanceled( 0, 1, TouchCancelReason.Compositor, true ) );
        Assert.Equal( view, touch.App.State.Viewport );
        Assert.DoesNotContain( touch.Scenario.Effects, effect => effect is CancelOperation cancel && cancel.Operation == current.Operation );
        var pixels = new FrozenBackground( new( new string( 'b', 64 ) ), true );
        touch.Scenario.Complete( current, new FrozenCaptured( touch.Scenario.Scene.Id, pixels, new byte[] { 1 } ) );
        Assert.Equal( pixels, touch.App.State.Viewport.Frozen );
    }

    /// <summary>
    /// A spread staged without a frame boundary and a lift in the next frame are recognized together: the spread past 100% asks for the
    /// desktop's pixels and the lift ends the view. Each callback runs through the runtime, which returns what the frame recognized
    /// before it, so the request must come back once, not again with the lift's result.
    /// </summary>
    [Fact]
    public void ASpreadEndedByALiftInOneFrameAsksForThePixelsOnce( )
    {
        var touch = new TouchViewDriver( false );
        touch.Join( );
        var now = touch.App.State.Clock.Timestamp;
        touch.Scenario.Send( new TouchFrame( now, 1, touch.Epoch,
            [new( 1, 42, new( 280, 300 ), TouchPhase.Motion, now, 20 ), new( 2, 42, new( 520, 300 ), TouchPhase.Motion, now, 20 )], Modifiers.None, false ) );

        touch.Up( 1, 280 );

        Assert.Single( touch.Scenario.Effects.OfType<CaptureBackground>( ) );
    }
}
