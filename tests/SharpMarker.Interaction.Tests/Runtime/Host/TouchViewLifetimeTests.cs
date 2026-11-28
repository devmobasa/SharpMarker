using SharpMarker.Config;
using SharpMarker.Domain;

namespace SharpMarker.Interaction.Tests;

public sealed class TouchViewLifetimeTests
{
    [Theory]
    [InlineData( CommandNames.PreviousScene )]
    [InlineData( CommandNames.NextScene )]
    [InlineData( CommandNames.BackToLastPage )]
    [InlineData( CommandNames.PreviousBoard )]
    [InlineData( CommandNames.NextBoard )]
    [InlineData( CommandNames.RestoreDeletedScene )]
    [InlineData( CommandNames.RestoreDeletedBoard )]
    [InlineData( CommandNames.FocusNextOutput )]
    [InlineData( CommandNames.FocusPrevOutput )]
    public void RefusedNavigationSpendsTouchBeforeCommandAdmission( string command )
    {
        var session = Session.Create( );
        session = session with { Document = session.Document with { Boards = [session.Document.ActiveBoard] } };

        var touch = new TouchViewDriver( false, session: session );
        Assert.Single( touch.App.State.Session.Document.Boards );
        touch.Join( );
        touch.Move( 320, 520 );
        Assert.True( touch.App.IsViewGestureActive );
        Assert.False( touch.App.Availability( command ).Available );
        var scene = touch.Scenario.Scene;
        touch.Scenario.Command( command );
        Assert.False( touch.App.IsViewGestureActive );
        var commanded = touch.App.State.Viewport;
        touch.Move( 280, 560 );
        touch.Down( 3, 600 );
        Assert.Equal( commanded, touch.App.State.Viewport );
        Assert.Same( scene, touch.Scenario.Scene );
        Assert.Empty( touch.Scenario.Effects.OfType<CaptureBackground>( ) );
        Assert.False( touch.App.State.HasPreview );
    }

    [Fact]
    public void ReturningToTheAlreadyLiveDesktopSpendsAMovementWithoutPixelsOrCapture( )
    {
        var touch = new TouchViewDriver( false );
        touch.Join( );
        touch.Move( 320, 520 );
        Assert.True( touch.App.IsViewGestureActive );
        Assert.Equal( 1, touch.App.State.Viewport.Zoom );
        Assert.Null( touch.App.State.Viewport.Frozen );
        Assert.False( touch.App.State.Freeze.HeldByUser );
        Assert.Empty( touch.Scenario.Effects.OfType<CaptureBackground>( ) );

        touch.Scenario.Command( CommandNames.ReturnToTransparent );
        var commanded = touch.App.State.Viewport;
        Assert.False( touch.App.IsViewGestureActive );
        touch.Move( 280, 560 );
        touch.Down( 3, 600 );
        Assert.Equal( commanded, touch.App.State.Viewport );
        Assert.Equal( 1, touch.App.State.Viewport.Zoom );
        Assert.Null( touch.App.State.Viewport.Frozen );
        Assert.Empty( touch.Scenario.Effects.OfType<CaptureBackground>( ) );
        Assert.False( touch.App.State.HasPreview );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void SelectingTheCurrentPageOrBoardStillSpendsTouch( bool board )
    {
        var touch = new TouchViewDriver( false );
        touch.Join( );
        touch.Move( 320, 520 );
        Assert.True( touch.App.IsViewGestureActive );
        if ( board )
        {
            touch.Scenario.Command( CommandNames.SwitchBoard, BoardId.Overlay );
        }
        else
        {
            touch.App.ShowPage( touch.Scenario.Scene.Id );
        }

        Assert.False( touch.App.IsViewGestureActive );
        var commanded = touch.App.State.Viewport;
        touch.Move( 280, 560 );
        Assert.Equal( commanded, touch.App.State.Viewport );
        Assert.Empty( touch.Scenario.Effects.OfType<CaptureBackground>( ) );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void BorrowedCaptureTimeoutReportsOnceIncludingAcrossConsecutivePinches( bool chained )
    {
        var touch = new TouchViewDriver( false );
        touch.Scenario.Command( CommandNames.ToggleFreeze );
        touch.Join( );
        touch.Move( 280, 520 );
        if ( chained )
        {
            touch.Up( 1, 280 );
            touch.Up( 2, 520 );
            touch.Join( );
            touch.Move( 280, 520 );
        }

        Assert.Single( touch.Scenario.Effects.OfType<CaptureBackground>( ) );
        var before = touch.App.State.Notices.Revision;
        touch.Scenario.Advance( 4_001 );
        Assert.Equal( before + 1, touch.App.State.Notices.Revision );
        Assert.Equal( touch.App.UiText.RuntimeNotices.DesktopFreezeTimedOutTryAgain, touch.App.State.Notices.Text );
        Assert.False( touch.App.State.Freeze.HeldByUser );
        Assert.False( touch.App.State.Freeze.Capturing );
        Assert.False( touch.App.IsViewGestureActive );
        Assert.Equal( 1, touch.App.State.Viewport.Zoom );
        Assert.Null( touch.App.State.Viewport.Frozen );
        touch.Move( 260, 540 );
        Assert.Equal( before + 1, touch.App.State.Notices.Revision );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void ResetZoomSpendsTouchBeforeAndAfterItsPixelsArrive( bool completed )
    {
        var touch = new TouchViewDriver( false );
        touch.Join( );
        touch.Move( 280, 520 );
        if ( completed )
        {
            CompleteCapture( touch );
            touch.Scenario.Key( "Ctrl+Alt+0" );
        }
        else
        {
            touch.Scenario.Command( CommandNames.ResetZoom );
        }

        Assert.Equal( 1, touch.App.State.Viewport.Zoom );
        Assert.Null( touch.App.State.Viewport.Frozen );
        touch.Move( 260, 540 );
        touch.Down( 3, 600 );
        Assert.Equal( 1, touch.App.State.Viewport.Zoom );
        Assert.Null( touch.App.State.Viewport.Frozen );
        Assert.False( touch.App.State.HasPreview );
        if ( !completed )
        {
            CompleteCapture( touch );
            Assert.DoesNotContain( touch.Scenario.Effects, effect => effect is InstallFrozenAsset );
            Assert.Equal( 1, touch.App.State.Viewport.Zoom );
            Assert.Null( touch.App.State.Viewport.Frozen );
        }
    }

    [Theory]
    [InlineData( CommandNames.ResetZoom )]
    [InlineData( CommandNames.ZoomIn )]
    [InlineData( CommandNames.ZoomOut )]
    [InlineData( CommandNames.ToggleZoomLock )]
    [InlineData( CommandNames.RefreshZoomCapture )]
    [InlineData( CommandNames.ToggleFreeze )]
    [InlineData( CommandNames.ReturnToTransparent )]
    [InlineData( CommandNames.ResetCanvasPosition )]
    [InlineData( CommandNames.NewScene )]
    [InlineData( CommandNames.ToggleWhiteboard )]
    public void ViewCommandsWinAndSpendEveryRemainingFinger( string command )
    {
        var board = command == CommandNames.ResetCanvasPosition;
        var touch = new TouchViewDriver( board );
        touch.Join( );
        touch.Move( 280, 560 );
        if ( !board )
        {
            CompleteCapture( touch );
        }

        touch.Scenario.Command( command );
        var commanded = touch.App.State.Viewport;
        var scene = touch.Scenario.Scene;
        touch.Move( 260, 600 );
        touch.Down( 3, 650 );
        touch.MoveOne( 3, 700, 340, 64 );
        Assert.Equal( commanded, touch.App.State.Viewport );
        Assert.Same( scene, touch.Scenario.Scene );
        Assert.False( touch.App.State.HasPreview );
        if ( command == CommandNames.ResetZoom )
        {
            Assert.Equal( 1, commanded.Zoom );
            Assert.Null( commanded.Frozen );
            Assert.Equal( 1, touch.App.State.Viewport.Zoom );
        }

        Assert.False( touch.App.State.Backdrop.IsLive && touch.App.State.Viewport is { Zoom: > 1, Frozen: null } &&
            !touch.App.State.Freeze.Capturing );
    }

    [Fact]
    public void ConsecutivePinchesTransferThePendingTargetAndOnlyCaptureOnce( )
    {
        var touch = new TouchViewDriver( false );
        touch.Join( );
        touch.Move( 280, 520 );
        touch.Up( 1, 280 );
        touch.Up( 2, 520 );
        touch.Join( );
        touch.Move( 280, 520 );
        Assert.Equal( 1, touch.App.State.Viewport.Zoom );
        Assert.Single( touch.Scenario.Effects.OfType<CaptureBackground>( ) );
        touch.Up( 1, 280 );
        touch.Up( 2, 520 );
        CompleteCapture( touch );

        Assert.Equal( 1.44f, touch.App.State.Viewport.Zoom, 5 );
        Assert.NotNull( touch.App.State.Viewport.Frozen );
        Assert.Single( touch.Scenario.Effects.OfType<InstallFrozenAsset>( ) );
        Assert.False( touch.App.IsViewGestureActive );
    }

    [Fact]
    public void CancelingAChainedPinchKeepsThePrecedingTargetForTheNextPinch( )
    {
        var touch = new TouchViewDriver( false );
        touch.Join( );
        touch.Move( 280, 520 );
        touch.Up( 1, 280 );
        touch.Up( 2, 520 );
        touch.Join( );
        touch.Move( 280, 520 );
        touch.Scenario.Send( new TouchCanceled( 0, 1, TouchCancelReason.Compositor, true ) );
        Assert.Equal( 1, touch.App.State.Viewport.Zoom );
        touch.Join( );
        touch.Move( 280, 520 );
        CompleteCapture( touch );
        Assert.Single( touch.Scenario.Effects.OfType<CaptureBackground>( ) );
        Assert.Equal( 1.44f, touch.App.State.Viewport.Zoom, 5 );
    }

    [Fact]
    public void CancelingAPinchBorrowsAndPreservesTheUsersPendingCapture( )
    {
        var touch = new TouchViewDriver( false );
        touch.Scenario.Command( CommandNames.ToggleFreeze );
        var capture = Assert.Single( touch.Scenario.Effects.OfType<CaptureBackground>( ) );
        touch.Join( );
        touch.Move( 280, 520 );
        touch.Scenario.Send( new TouchCanceled( 0, 1, TouchCancelReason.Compositor, true ) );
        Assert.Single( touch.Scenario.Effects.OfType<CaptureBackground>( ) );
        Assert.DoesNotContain( touch.Scenario.Effects, effect => effect is CancelOperation cancel && cancel.Operation == capture.Operation );
        Assert.True( touch.App.State.Freeze.HeldByUser );
        CompleteCapture( touch );
        Assert.Equal( 1, touch.App.State.Viewport.Zoom );
        Assert.NotNull( touch.App.State.Viewport.Frozen );
        Assert.True( touch.App.State.Freeze.HeldByUser );
    }

    [Fact]
    public void UnverifiedUserPixelsTellOnlyTheVerificationFailure( )
    {
        var touch = new TouchViewDriver( false );
        touch.Scenario.Command( CommandNames.ToggleFreeze );
        touch.Join( );
        touch.Move( 280, 520 );
        var capture = touch.Scenario.Effects
            .OfType<CaptureBackground>( )
            .Last( );
        var before = touch.App.State.Notices.Revision;
        var pixels = new FrozenBackground( new( new string( 'a', 64 ) ), false );
        touch.Scenario.Complete( capture, new FrozenCaptured( touch.Scenario.Scene.Id, pixels, new byte[] { 1 } ) );

        Assert.Equal( before + 1, touch.App.State.Notices.Revision );
        Assert.Equal( touch.App.UiText.RuntimeNotices.FreezeScreenRequiresAVerifiedCaptureOfThisOutput, touch.App.State.Notices.Text );
        touch.Move( 260, 540 );
        Assert.Equal( before + 1, touch.App.State.Notices.Revision );
    }

    [Fact]
    public void AThirdFingerAfterAPageEdgeCannotStartDrawingUntilAllFingersLift( )
    {
        var touch = new TouchViewDriver( );
        touch.Join( );
        touch.Move( 320, 520 );
        touch.Scenario.Send( new TouchCanceled( 0, 1, TouchCancelReason.PageEdge, true ) );
        touch.Down( 3, 600 );
        touch.MoveOne( 3, 650, 350, 71 );
        Assert.False( touch.App.State.HasPreview );
        touch.Up( 3, 650, 350 );
        Assert.Empty( touch.Scenario.Scene.Shapes );
        touch.Up( 1, 320 );
        touch.Up( 2, 520 );
        touch.Down( 4, 600 );
        touch.MoveOne( 4, 650, 350, 71 );
        touch.Up( 4, 650, 350 );
        Assert.Single( touch.Scenario.Scene.Shapes );
    }

    private static void CompleteCapture( TouchViewDriver touch )
    {
        var capture = touch.Scenario.Effects
            .OfType<CaptureBackground>( )
            .Last( );
        var pixels = new FrozenBackground( new( new string( 'a', 64 ) ), true );
        touch.Scenario.Complete( capture, new FrozenCaptured( touch.Scenario.Scene.Id, pixels, new byte[] { 1 } ) );
    }
}
