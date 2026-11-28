using SharpMarker.Domain;

namespace SharpMarker.Interaction.Tests;

public sealed class StrokeSmoothingTests
{
    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void OrdinaryInkSimplifiesWhilePressureKeepsEveryPoint( bool pressure )
    {
        var stroke = new StrokeShape
        {
            Id = ShapeId.New( ),
            Placement = default,
            Style = ToolSettings
                .Create( )
                .StyleFor( Tool.Pen ),
            Points = [new( 0, 0 ), new( 1, 0 ), new( 2, 0 ), new( 3, 8 ), new( 4, 16 )],
            Pressure = pressure ? [0, .2f, .4f, .6f, .8f] : null
        };

        var finished = StrokeSmoothing.Finish( stroke, 0 );
        if ( pressure )
        {
            Assert.Equal( stroke.Points, finished.Points );
            Assert.Equal( stroke.Pressure, finished.Pressure );
        }
        else
        {
            Assert.Equal( new Point2[] { new( 0, 0 ), new( 2, 0 ), new( 4, 16 ) }, finished.Points );
            Assert.Null( finished.Pressure );
        }
    }

    [Theory]
    [InlineData( 0, 0 )]
    [InlineData( 0, 6 )]
    [InlineData( 1, 0 )]
    [InlineData( 1, 6 )]
    [InlineData( 2, 0 )]
    [InlineData( 2, 6 )]
    [InlineData( 12, 0 )]
    [InlineData( 12, 1 )]
    [InlineData( 12, 2 )]
    [InlineData( 12, 3 )]
    [InlineData( 12, 4 )]
    [InlineData( 12, 5 )]
    [InlineData( 12, 6 )]
    public void SmoothingMatchesAnOutOfPlaceDoubleReferenceAndPreservesPressure( int pointCount, int passes )
    {
        var points = Enumerable
            .Range( 0, pointCount )
            .Select( index => new Point2( 10000.123f + index * 20, 10000.321f + (index % 2 == 0 ? -200 : 200) ) )
            .ToArray( );

        var xs = points
            .Select( point => ( double ) point.X )
            .ToArray( );

        var ys = points
            .Select( point => ( double ) point.Y )
            .ToArray( );

        for ( var pass = 0; pass < passes; pass++ )
        {
            xs = xs
                .Select( ( x, index ) => index == 0 || index == xs.Length - 1 ? x : xs[index - 1] * .25 + x * .5 + xs[index + 1] * .25 )
                .ToArray( );

            ys = ys
                .Select( ( y, index ) => index == 0 || index == ys.Length - 1 ? y : ys[index - 1] * .25 + y * .5 + ys[index + 1] * .25 )
                .ToArray( );
        }

        var stroke = new StrokeShape
        {
            Id = ShapeId.New( ),
            Placement = default,
            Style = ToolSettings
                .Create( )
                .StyleFor( Tool.Pen ),
            Points = [.. points],
            Pressure =
            [
                .. Enumerable
                    .Range( 0, pointCount )
                    .Select( index => index / ( float ) pointCount )
            ]
        };

        var finished = StrokeSmoothing.Finish( stroke, passes );
        Assert.Equal( pointCount, finished.Points.Length );
        Assert.Equal( stroke.Pressure, finished.Pressure );
        for ( var index = 0; index < finished.Points.Length; index++ )
        {
            Assert.Equal( new Point2( ( float ) xs[index], ( float ) ys[index] ), finished.Points[index] );
        }
    }
}
