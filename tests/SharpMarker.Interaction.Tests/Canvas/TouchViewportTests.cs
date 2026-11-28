using SharpMarker.Domain;

namespace SharpMarker.Interaction.Tests;

public sealed class TouchViewportTests
{
    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void CombinedTransformKeepsTheScenePointUnderTheCentroidWithinHalfAPixel( bool board )
    {
        var view = new Viewport( new( 800, 600 ) ) { Zoom = 2, Pan = new( -300, -200 ), Offset = new( 50, 20 ) };
        var previous = new Point2( 400, 300 );
        var current = new Point2( 410, 305 );
        var point = view.ToScene( previous );
        var next = view.TransformTouch( previous, current, 2.2f, board );
        var shown = next.ToScreen( point );

        Assert.InRange( MathF.Abs( shown.X - current.X ), 0, 0.5f );
        Assert.InRange( MathF.Abs( shown.Y - current.Y ), 0, 0.5f );
    }

    [Fact]
    public void BoardTakesTheClampedAnchorRemainderAndMovesAtOneHundredPercent( )
    {
        var view = new Viewport( new( 800, 600 ) );
        var point = view.ToScene( new( 400, 300 ) );
        var next = view.TransformTouch( new( 400, 300 ), new( 420, 310 ), 1, true );

        Assert.Equal( new Vector2( -20, -10 ), next.Offset );
        Assert.Equal( new Point2( 420, 310 ), next.ToScreen( point ) );
        Assert.Equal( default, next.Pan );

        var edge = next.TransformTouch( new( 420, 310 ), new( 900, 700 ), 3, true );
        Assert.Equal( new Point2( 900, 700 ), edge.ToScreen( point ) );

        var atEdge = new Viewport( new( 800, 600 ) ) { Zoom = 2 };
        var centroid = new Point2( 400, 300 );
        var anchor = atEdge.ToScene( centroid );
        var clamped = atEdge.TransformTouch( centroid, centroid, 1.5f, true );
        Assert.Equal( default, clamped.Pan );
        Assert.Equal( -100f / 1.5f, clamped.Offset.X, 4 );
        Assert.Equal( -75f / 1.5f, clamped.Offset.Y, 4 );
        Assert.InRange( (clamped.ToScreen( anchor ) - centroid).Length, 0, 0.5f );
    }

    [Fact]
    public void DesktopDoesNotMoveAtOneHundredPercentAndPanStaysInsideTheOutput( )
    {
        var view = new Viewport( new( 800, 600 ) );
        var next = view.TransformTouch( new( 400, 300 ), new( 420, 310 ), 1, false );
        Assert.Equal( view, next );

        next = next.TransformTouch( new( 400, 300 ), new( 9000, -9000 ), 2, false );
        Assert.Equal( new Vector2( 0, -600 ), next.Pan );
        Assert.Equal( default, next.Offset );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void LockKeepsTheZoomAnchorButOnlyABoardFollowsCentroidTravel( bool board )
    {
        var view = new Viewport( new( 800, 600 ) ) { Zoom = 2, Pan = new( -300, -200 ), Locked = true };
        var point = view.ToScene( new( 400, 300 ) );
        var next = view.TransformTouch( new( 400, 300 ), new( 420, 310 ), 3, board );

        Assert.Equal( 3, next.Zoom );
        Assert.Equal( board ? new Point2( 420, 310 ) : new Point2( 400, 300 ), next.ToScreen( point ) );
    }
}
