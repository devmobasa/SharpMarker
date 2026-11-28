using SharpMarker.Domain;

namespace SharpMarker.Domain.Tests;

public sealed class TaperedSegmentTests
{
    [Fact]
    public void EqualCirclesHaveParallelExternalTangents( )
    {
        var segment = new TaperedSegment( new( 0, 0 ), new( 10, 0 ), 2, 2 );
        Assert.True( segment.TryTangents( out var quad ) );
        Assert.Equal( new( new( 0, -2 ), new( 10, -2 ), new( 10, 2 ), new( 0, 2 ) ), quad );
    }

    [Fact]
    public void UnequalCirclesMeetTheirTangentsAtRightAngles( )
    {
        var segment = new TaperedSegment( new( 3, 7 ), new( 43, 37 ), 4, 12 );
        Assert.True( segment.TryTangents( out var quad ) );
        Assert.InRange( (quad.StartLeft - segment.Start).Length, 3.999f, 4.001f );
        Assert.InRange( (quad.EndLeft - segment.End).Length, 11.999f, 12.001f );
        var normal = quad.StartLeft - segment.Start;
        var tangent = quad.EndLeft - quad.StartLeft;
        Assert.InRange( normal.X * tangent.X + normal.Y * tangent.Y, -.001f, .001f );
    }

    [Theory]
    [InlineData( 0, 1, 3 )]
    [InlineData( 1, 1, 3 )]
    [InlineData( 2, 1, 3 )]
    public void CoincidentOrContainedCirclesNeedNoQuadrilateral( float distance, float first, float second )
    {
        var segment = new TaperedSegment( new( 0, 0 ), new( distance, 0 ), first, second );
        Assert.False( segment.TryTangents( out _ ) );
        Assert.True( segment.HitTest( new( distance, 2.9f ) ) );
        Assert.False( segment.HitTest( new( distance, 3.1f ) ) );
    }
}
