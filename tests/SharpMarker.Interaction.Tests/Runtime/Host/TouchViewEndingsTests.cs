using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class TouchViewEndingsTests
{
    [Fact]
    public void PageEdgeSettlesTheFinalMotionEvenWithoutAProtocolBoundary( )
    {
        var touch = new TouchViewDriver( );
        touch.Join( );
        touch.Move( 320, 520 );
        touch.Scenario.Send( new TouchFrame( 0, 1, 0,
            [new( 1, 42, new( 330, 300 ), TouchPhase.Motion, 0, 30 ), new( 2, 42, new( 530, 300 ), TouchPhase.Motion, 0, 30 )],
            Modifiers.None, false ) );
        touch.Scenario.Send( new TouchCanceled( 0, 1, TouchCancelReason.PageEdge, true ) );

        Assert.Equal( new Vector2( -30, 0 ), touch.App.State.Viewport.Offset );
        Assert.Equal( new Vector2( -30, 0 ), touch.App.State.Session.PageOffsets[touch.Scenario.Scene.Id] );
    }

    [Theory]
    [InlineData( TouchCancelReason.Compositor )]
    [InlineData( TouchCancelReason.DeviceLost )]
    [InlineData( TouchCancelReason.PenTakeover )]
    [InlineData( TouchCancelReason.SurfaceGone )]
    public void PhysicalCancellationRevertsZoomPanAndBoardPlace( TouchCancelReason reason )
    {
        var touch = new TouchViewDriver( );
        var before = touch.App.State.Viewport;
        var session = touch.App.State.Session;
        touch.Join( );
        touch.Move( 280, 560, 320 );
        Assert.NotEqual( before, touch.App.State.Viewport );
        touch.Scenario.Send( new TouchCanceled( 0, 1, reason, true ) );

        Assert.Equal( before, touch.App.State.Viewport );
        Assert.Same( session, touch.App.State.Session );
        Assert.False( touch.App.IsViewGestureActive );
        Assert.False( touch.App.Router.ButtonsHeld );
    }

    [Fact]
    public void EscapeRevertsAndConsumesTheKeyAndEveryRemainingFinger( )
    {
        var touch = new TouchViewDriver( );
        var before = touch.App.State.Viewport;
        touch.Join( );
        touch.Move( 280, 560 );
        touch.Scenario.Key( TestKeys.Escape );
        Assert.Equal( before, touch.App.State.Viewport );
        Assert.DoesNotContain( touch.Scenario.Effects, effect => effect is Exit );
        touch.MoveOne( 1, 200, 200, 141 );
        touch.Up( 1, 200, 200 );
        touch.MoveOne( 2, 600, 350, 112 );
        touch.Up( 2, 600, 350 );
        Assert.Empty( touch.Scenario.Scene.Shapes );
        Assert.False( touch.App.State.HasPreview );
    }

    [Fact]
    public void AnEscapeAfterAViewCommandEndedThePinchReachesTheCanvas( )
    {
        var touch = new TouchViewDriver( );
        touch.Join( );
        touch.Move( 280, 560 );
        Assert.True( touch.App.State.Viewport.Zoom > 1 );
        touch.Scenario.Command( CommandNames.ResetZoom );
        Assert.Equal( 1, touch.App.State.Viewport.Zoom );

        touch.Scenario.Key( TestKeys.Escape );
        Assert.Contains( touch.Scenario.Effects, effect => effect is Exit );
    }

    [Fact]
    public void AnEscapeAfterAModalSurfaceEndedThePinchClosesThatSurface( )
    {
        var touch = new TouchViewDriver( );
        touch.Join( );
        touch.Move( 280, 560 );
        touch.Scenario.Command( CommandNames.ToggleHelp );
        Assert.False( touch.App.IsViewGestureActive );
        Assert.Contains( TestSurfaceNames.Help, touch.Scenario.Surfaces );

        touch.Scenario.Key( TestKeys.Escape );
        Assert.DoesNotContain( TestSurfaceNames.Help, touch.Scenario.Surfaces );
    }

    [Theory]
    [InlineData( "lift" )]
    [InlineData( "third" )]
    [InlineData( "edge" )]
    public void NormalEndingsSettleAndSpendTheSequence( string ending )
    {
        var touch = new TouchViewDriver( );
        touch.Join( );
        touch.Move( 320, 520 );
        var view = touch.App.State.Viewport;
        if ( ending == "third" )
        {
            touch.Down( 3, 600 );
        }
        else if ( ending == "edge" )
        {
            touch.Scenario.Send( new TouchCanceled( 0, 1, TouchCancelReason.PageEdge, true ) );
        }
        else
        {
            touch.Up( 1, 320 );
        }

        Assert.Equal( view, touch.App.State.Viewport );
        Assert.Equal( view.Offset, touch.App.State.Session.PageOffsets[touch.Scenario.Scene.Id] );
        touch.MoveOne( 2, 600, 350, 112 );
        touch.Up( 2, 600, 350 );
        touch.Up( 1, 320 );
        touch.Up( 3, 600 );
        Assert.Empty( touch.Scenario.Scene.Shapes );
    }

    [Theory]
    [InlineData( "epoch" )]
    [InlineData( "resize" )]
    [InlineData( "modal" )]
    [InlineData( "hide" )]
    public void ExternalEndingsKeepTheSettledBoardAndCannotRevertItLater( string ending )
    {
        var touch = new TouchViewDriver( );
        touch.Join( );
        touch.Move( 320, 520 );
        touch.Up( 1, 320 );
        var offset = touch.App.State.Viewport.Offset;
        switch ( ending )
        {
            case "epoch":
                touch.Epoch++;
                touch.MoveOne( 2, 540, 300, 40 );

                break;
            case "resize":
                touch.App.ResizeViewport( new( 900, 700 ) );

                break;
            case "modal":
                touch.Scenario.Command( CommandNames.ToggleHelp );

                break;
            default:
                touch.App.Suspend( );

                break;
        }

        touch.Scenario.Send( new TouchCanceled( 0, 1, TouchCancelReason.SurfaceGone, true ) );
        Assert.Equal( offset, touch.App.State.Viewport.Offset );
        Assert.Equal( offset, touch.App.State.Session.PageOffsets[touch.Scenario.Scene.Id] );
    }

    [Theory]
    [InlineData( "epoch" )]
    [InlineData( "resize" )]
    [InlineData( "modal" )]
    [InlineData( "hide" )]
    public void ExternalEndingsAlsoStopAnActiveGesture( string ending )
    {
        var touch = new TouchViewDriver( );
        touch.Join( );
        touch.Move( 320, 520 );
        var offset = touch.App.State.Viewport.Offset;
        if ( ending == "epoch" )
        {
            touch.Epoch++;
            touch.Move( 340, 540 );
        }
        else if ( ending == "resize" )
        {
            touch.App.ResizeViewport( new( 900, 700 ) );
        }
        else if ( ending == "modal" )
        {
            touch.Scenario.Command( CommandNames.ToggleHelp );
        }
        else
        {
            touch.App.Suspend( );
        }

        Assert.False( touch.App.IsViewGestureActive );
        Assert.Equal( offset, touch.App.State.Viewport.Offset );
        touch.Scenario.Send( new TouchCanceled( 0, 1, TouchCancelReason.Compositor, true ) );
        Assert.Equal( offset, touch.App.State.Viewport.Offset );
    }
}
