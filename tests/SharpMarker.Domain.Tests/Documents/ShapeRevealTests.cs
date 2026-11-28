using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;

namespace SharpMarker.Domain.Tests;

/// <summary>What a shape looks like part way through being drawn.</summary>
public sealed class ShapeRevealTests
{
    private static readonly Style Pen = Session
        .Create( )
        .Tools.StyleFor( Tool.Pen );

    private static StrokeShape Stroke( int points ) => new( )
    {
        Id = ShapeId.New( ),
        Placement = default,
        Style = Pen,
        Points = [.. Enumerable.Range( 0, points ).Select( index => new Point2( index, 0 ) )],
        Pressure = [.. Enumerable.Repeat( 0.5f, points )]
    };

    [Theory]
    [InlineData( 0f, 1 )]
    [InlineData( 0.5f, 5 )]
    [InlineData( 0.51f, 6 )]
    [InlineData( 1f, 10 )]
    public void AStrokeShowsThatShareOfItsPoints( float share, int points )
    {
        var part = Assert.IsType<StrokeShape>( ShapeReveal.Part( Stroke( 10 ), share ) );

        Assert.Equal( points, part.Points.Length );
        Assert.Equal( points, part.Pressure!.Value.Length );
    }

    [Fact]
    public void ALineGrowsFromItsStart( )
    {
        var line = new LineShape { Id = ShapeId.New( ), Placement = default, Style = Pen, Start = new( 10, 20 ), End = new( 30, 60 ) };

        var part = Assert.IsType<LineShape>( ShapeReveal.Part( line, 0.5f ) );

        Assert.Equal( new( 10, 20 ), part.Start );
        Assert.Equal( new( 20, 40 ), part.End );
    }

    [Fact]
    public void AShapeWithNoPathHasNoPart( )
    {
        var box = new RectangleShape { Id = ShapeId.New( ), Placement = default, Style = Pen, Size = new( 10, 10 ) };

        Assert.Null( ShapeReveal.Part( box, 0.5f ) );
    }
}
