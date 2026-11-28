using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.TestSupport;

namespace SharpMarker.Domain.Tests;

public sealed class PressureGeometryTests
{
    private static readonly StrokeKindModule Kind = new( );

    private static readonly ShapeContext Context = new( new TestTextLayout( ), _ => null );

    [Fact]
    public void HitsFollowTheTaperAndStillIncludeTheRoundCaps( )
    {
        var stroke = Stroke( 100 );

        Assert.False( Kind.HitTest( stroke, new( 0, 2 ), 0, Context ) );
        Assert.True( Kind.HitTest( stroke, new( 0, 2 ), 1.1f, Context ) );
        Assert.True( Kind.HitTest( stroke, new( 100, 2.5f ), 0, Context ) );
        Assert.True( Kind.HitTest( stroke, new( 102.5f, 0 ), 0, Context ) );
        Assert.False( Kind.HitTest( stroke, new( 103.1f, 0 ), 0, Context ) );
        Assert.True( Kind.HitTest( stroke with { Pressure = null }, new( 0, 2 ), 0, Context ) );
    }

    [Theory]
    [InlineData( 1, .8f )]
    [InlineData( 2, 1.2f )]
    public void ContainedAndLinearSegmentsCutAtTheExactTaperBoundary( float length, float remainingEnd )
    {
        var stroke = Stroke( length );
        var cut = StrokeErasing.Cut( stroke, new( new( 4.4f, 0 ), new( 4.4f, 0 ), 1 ) );
        var piece = Assert.IsType<StrokeShape>( Assert.Single( cut!.Value ) );

        Assert.Equal( remainingEnd, piece.Points[^1].X, 5 );
        Assert.Equal( (1 + 2 * remainingEnd / length) / 3, piece.Pressure!.Value[^1], 5 );
    }

    [Fact]
    public void ABrushNearTheThinEndMissesAndTheThickEndReallyIntersects( )
    {
        var stroke = Stroke( 100 );
        Assert.Null( StrokeErasing.Cut( stroke, new( new( 0, 3 ), new( 0, 4 ), .5f ) ) );
        Assert.NotNull( StrokeErasing.Cut( stroke, new( new( 100, 3 ), new( 100, 4 ), .5f ) ) );
    }

    [Theory]
    [InlineData( 1 )]
    [InlineData( -1 )]
    public void BrushBandsUseLinearReachOnEitherSideAndForBothSweepDirections( int side )
    {
        var stroke = Stroke( 100 );
        foreach ( var sweep in new[]
                  {
                      new EraserSweep( new( -10, side * 3 ), new( 110, side * 3 ), 1 ),
                      new EraserSweep( new( 110, side * 3 ), new( -10, side * 3 ), 1 )
                  } )
        {
            var piece = Assert.IsType<StrokeShape>( Assert.Single( StrokeErasing.Cut( stroke, sweep )!.Value ) );

            Assert.Equal( 50, piece.Points[^1].X, 4 );
            Assert.Equal( 2f / 3, piece.Pressure!.Value[^1], 5 );
        }
    }

    [Fact]
    public void PressureDotsUseTheirOwnRadiusForHitsAndConstantDiscCuts( )
    {
        var dot = Stroke( 0 ) with { Points = [new( 0, 0 )], Pressure = [1f / 3] };

        Assert.False( Kind.HitTest( dot, new( 0, 1.1f ), 0, Context ) );
        Assert.True( Kind.HitTest( dot, new( 0, .9f ), 0, Context ) );
        Assert.Null( StrokeErasing.Cut( dot, new( new( 0, 2.1f ), new( 0, 2.1f ), 1 ) ) );
        Assert.Empty( StrokeErasing.Cut( dot, new( new( 0, 1.9f ), new( 0, 1.9f ), 1 ) )!.Value );
    }

    private static StrokeShape Stroke( float length ) => new( )
    {
        Id = ShapeId.New( ),
        Placement = default,
        Style = ToolSettings
                .Create( )
                .StyleFor( Tool.Pen ) with
        { Width = 6 },
        Points = [new( 0, 0 ), new( length, 0 )],
        Pressure = [1f / 3, 1]
    };
}
