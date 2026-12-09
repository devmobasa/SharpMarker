using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.Interaction.Canvas;

namespace SharpMarker.Interaction.Tests;

public sealed class CaptureBadgePlacementTests
{
    [Theory]
    [InlineData( 150, 115 )]
    [InlineData( 0, 115 )]
    [InlineData( 159, 0 )]
    [InlineData( 159, 119 )]
    public void LinesAndArrowsKeepTheirBadgeAtTheStart( float x, float y )
    {
        var start = new Point2( x, y );
        var end = new Point2( x < 80 ? 145 : 14, y < 60 ? 100 : 12 );
        var line = new LineShape
        {
            Id = ShapeId.New( ),
            Style = Session.Create( ).Tools.StyleFor( Tool.Line ),
            Placement = default,
            Start = start,
            End = end
        };
        var arrow = new ArrowShape { Id = ShapeId.New( ), Style = line.Style, Placement = default, Start = start, End = end };

        AssertNextTo( line, start );
        AssertNextTo( arrow, start );
    }

    [Fact]
    public void StrokeUsesTheClosestPointOnTheSegmentEvenAtAnEdge( )
    {
        var stroke = new StrokeShape
        {
            Id = ShapeId.New( ),
            Style = Session.Create( ).Tools.StyleFor( Tool.Pen ),
            Placement = default,
            Points = [new( 0, 112 ), new( 112, 0 )]
        };

        AssertNextTo( stroke, new( 56, 56 ) );
    }

    private static void AssertNextTo( Shape shape, Point2 anchor )
    {
        var size = new Size2( 160, 120 );
        var image = new Rect2( 0, 0, size.Width, size.Height );
        var kinds = KindCatalog.Create( );
        var marks = CaptureMarkGeometry.Read( Scene.CreateFirstPage( ) with { Shapes = [shape] }, [], kinds, null!, new( size ), Affine2.Identity, image );

        var mark = Assert.Single( marks );
        var badge = Assert.Single( CaptureBadgeLayout.Place( [new( mark.Number!.Value, mark.Pixels, mark.Anchor, shape.Style.Stroke )], size, 1 ) );

        Assert.True( image.Encloses( badge.Bounds ) );
        Assert.InRange( (badge.Bounds.Center - anchor).Length, 7, 42 );
        Assert.False( kinds.WorldHitTest( shape, badge.Bounds.Center, badge.Bounds.Height / 2, null! ) );
    }
}
