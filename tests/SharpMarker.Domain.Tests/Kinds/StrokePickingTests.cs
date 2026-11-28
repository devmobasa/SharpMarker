using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;

namespace SharpMarker.Domain.Tests;

public sealed class StrokePickingTests
{
    [Theory]
    [InlineData( -3, 0, 2, true )]
    [InlineData( -3.01f, 0, 2, false )]
    [InlineData( 50, 3, 2, true )]
    [InlineData( 50, 3.01f, 2, false )]
    [InlineData( 103, 0, 2, true )]
    [InlineData( 103.01f, 0, 2, false )]
    [InlineData( 50, -3, 2, true )]
    public void SegmentRejectionKeepsInclusiveEdgesRoundCapsAndTolerance( float x, float y, float tolerance, bool hit )
    {
        var stroke = new StrokeShape
        {
            Id = ShapeId.New( ),
            Placement = default,
            Style = new( new Rgba( 0, 0, 0 ), 2, null, 1, LineCap.Round, LineJoin.Round ),
            Points = [new( 100, 0 ), new( 100, 0 ), new( 0, 0 )]
        };

        var kind = new StrokeKindModule( );
        Assert.Equal( hit, kind.HitTest( stroke, new( x, y ), tolerance, null! ) );
    }

    [Theory]
    [InlineData( -2, 0, true )]
    [InlineData( -2.01f, 0, false )]
    [InlineData( 106, 0, true )]
    [InlineData( 106.01f, 0, false )]
    [InlineData( 100, 6, true )]
    [InlineData( 100, 6.01f, false )]
    public void PressureSegmentRejectionKeepsTheThickEndAndTolerance( float x, float y, bool hit )
    {
        var stroke = new StrokeShape
        {
            Id = ShapeId.New( ),
            Placement = default,
            Style = new( new Rgba( 0, 0, 0 ), 10, null, 1, LineCap.Round, LineJoin.Round ),
            Points = [new( 0, 0 ), new( 100, 0 )],
            Pressure = [.2f, 1f]
        };

        var kind = new StrokeKindModule( );
        Assert.Equal( hit, kind.HitTest( stroke, new( x, y ), 1, null! ) );
    }

    [Fact]
    public void SegmentRejectionAllowsDistanceRoundingAtTheToleranceBoundary( )
    {
        // The x gap exceeds 1 exactly, but SegmentDistance rounds it down to 1f.
        var stroke = new StrokeShape
        {
            Id = ShapeId.New( ),
            Placement = default,
            Style = new( new Rgba( 0, 0, 0 ), 0, null, 1, LineCap.Round, LineJoin.Round ),
            Points = [new( 0, 0 ), new( 7.1525574e-8f, 0 )]
        };

        var kind = new StrokeKindModule( );
        Assert.True( kind.HitTest( stroke, new( MathF.BitIncrement( 1f ), 0 ), 1, null! ) );
    }
}
