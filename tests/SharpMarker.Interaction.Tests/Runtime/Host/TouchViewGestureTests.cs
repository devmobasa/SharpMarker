using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class TouchViewGestureTests
{
    [Fact]
    public void CatchUpAnchorsAtJoinAndLaterMotionHasNoLagOrJump( )
    {
        var touch = new TouchViewDriver( );
        var point = touch.App.State.Viewport.ToScene( new( 400, 300 ) );
        touch.Join( );
        touch.Move( 290, 510 );
        Assert.Equal( 1, touch.App.State.Viewport.Zoom );
        touch.Move( 280, 520 );
        Assert.Equal( 1.2f, touch.App.State.Viewport.Zoom, 5 );
        Assert.Equal( new Point2( 400, 300 ), touch.App.State.Viewport.ToScreen( point ) );

        var previous = touch.App.State.Viewport.ToScreen( point );
        touch.Move( 285, 525 );
        var shown = touch.App.State.Viewport.ToScreen( point );
        Assert.InRange( (shown - new Point2( 405, 300 )).Length, 0, 0.5f );
        Assert.InRange( (shown - previous).Length, 0, 5.01f );
    }

    [Fact]
    public void BoardMovesAtAnyZoomAndPublishesItsPlaceOnlyOnceAtTheEnd( )
    {
        var touch = new TouchViewDriver( );
        var session = touch.App.State.Session;
        touch.Join( );
        touch.Move( 320, 520 );
        Assert.Equal( new Vector2( -20, 0 ), touch.App.State.Viewport.Offset );
        touch.Move( 330, 530 );
        Assert.Same( session, touch.App.State.Session );
        touch.Up( 1, 330 );
        var settled = touch.App.State.Session;
        Assert.Equal( new Vector2( -30, 0 ), settled.PageOffsets[touch.Scenario.Scene.Id] );
        touch.MoveOne( 2, 650, 350, 160 );
        touch.Up( 2, 650, 350 );
        Assert.Same( settled, touch.App.State.Session );
        Assert.Empty( touch.Scenario.Scene.Shapes );
    }

    [Fact]
    public void MaximumZoomAdvancesItsBaselineAndReversesOnTheNextFrame( )
    {
        var touch = new TouchViewDriver( );
        touch.App.State.Viewport = touch.App.State.Viewport with { Zoom = 8, Pan = new( -2000, -1500 ) };
        touch.Join( );
        touch.Move( 270, 530 );
        Assert.Equal( 8, touch.App.State.Viewport.Zoom );
        var previous = touch.App.State.Viewport.Offset;
        touch.Move( 280, 540 );
        Assert.NotEqual( previous, touch.App.State.Viewport.Offset );
        touch.Move( 281, 539 );
        Assert.InRange( touch.App.State.Viewport.Zoom, 7.9f, 7.99f );
    }

    [Fact]
    public void SnapEntersBelowOnePointZeroTwoAndSlowOutwardPinchLeavesOnlyAboveOnePointZeroFour( )
    {
        var touch = new TouchViewDriver( );
        touch.Join( );
        touch.Move( 280, 520 );
        touch.Move( 299, 501 );
        Assert.Equal( 1, touch.App.State.Viewport.Zoom );
        touch.Move( 298, 502 );
        touch.Move( 297, 503 );
        touch.Move( 296, 504 );
        Assert.Equal( 1, touch.App.State.Viewport.Zoom );
        touch.Move( 295, 505 );
        Assert.InRange( touch.App.State.Viewport.Zoom, 1.049f, 1.051f );
        touch.Move( 310, 490 );
        touch.Move( 320, 480 );
        Assert.Equal( 1, touch.App.State.Viewport.Zoom );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void ZoomLockStillZoomsAndABoardStillMoves( bool board )
    {
        var touch = new TouchViewDriver( board );
        touch.App.State.Viewport = touch.App.State.Viewport with { Zoom = 2, Pan = new( -400, -300 ), Locked = true };
        var point = touch.App.State.Viewport.ToScene( new( 400, 300 ) );
        if ( !board )
        {
            touch.App.State.Viewport = touch.App.State.Viewport with { Frozen = new( new( new string( 'a', 64 ) ), true ) };
        }

        touch.Join( );
        touch.Move( 300, 560 );
        Assert.Equal( 2.6f, touch.App.State.Viewport.Zoom, 5 );
        Assert.Equal( board ? new Point2( 430, 300 ) : new Point2( 400, 300 ), touch.App.State.Viewport.ToScreen( point ) );
    }
}
