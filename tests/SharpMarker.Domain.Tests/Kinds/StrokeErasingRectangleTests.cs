using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;

namespace SharpMarker.Domain.Tests;

/// <summary>
/// Wayscriber's rectangle eraser brush: a square of the brush's width, upright on the screen, swept along the pointer's path. Ink is erased
/// where it comes within half its width of the swept square, so the brush reaches into its corners, where the round brush does not.
/// </summary>
public sealed class StrokeErasingRectangleTests
{
    private static StrokeShape Stroke( float width, Placement placement, params Point2[] points ) => new( )
    {
        Id = ShapeId.New( ),
        Placement = placement,
        Style = Session
                .Create( )
                .Tools.StyleFor( Tool.Pen ) with
        {
            Width = width
        },
        Points = [.. points],
        Kind = StrokeKind.Pen
    };

    /// <summary>From world (100, 100) to (300, 100), its points every 50.</summary>
    private static StrokeShape Horizontal( float width ) => Stroke( width, new( new( 100, 100 ), 0 ), new( 0, 0 ), new( 50, 0 ), new( 100, 0 ),
        new( 150, 0 ), new( 200, 0 ) );

    private static EraserSweep Square( Point2 start, Point2 end, float half ) => new( start, end, half, EraserShape.Rectangle );

    private static StrokeShape[] Pieces( ImmutableArray<Shape>? cut ) =>
    [
        .. Assert
            .NotNull( cut )
            .Cast<StrokeShape>( )
    ];

    [Fact]
    public void AnUprightSweepAcrossTheStrokeCutsTheSameGapAsTheRoundBrush( )
    {
        var stroke = Horizontal( 4 );

        // Half the side 10 plus half the 4 px stroke width: centerline x 188..212 (local 88..112) is removed.
        var pieces = Pieces( StrokeErasing.Cut( stroke, Square( new( 200, 40 ), new( 200, 160 ), 10 ) ) );

        Assert.Equal( 2, pieces.Length );
        Assert.Equal( stroke.Id, pieces[0].Id );
        Assert.Equal( 88, pieces[0].Points[^1].X, 3 );
        Assert.Equal( 112, pieces[1].Points[0].X, 3 );
    }

    /// <summary>A square 8 below the stroke still covers it from side to side, where the round brush only reaches a chord of its circle.</summary>
    [Fact]
    public void ASquareCutsAGapAsWideAsItsSideWhereTheRoundBrushCutsAChord( )
    {
        var stroke = Horizontal( 2 );
        var at = new Point2( 200, 108 );

        var square = Pieces( StrokeErasing.Cut( stroke, Square( at, at, 10 ) ) );
        var round = Pieces( StrokeErasing.Cut( stroke, new( at, at, 10 ) ) );

        Assert.Equal( 89, square[0].Points[^1].X, 3 );
        Assert.Equal( 111, square[1].Points[0].X, 3 );
        Assert.Equal( 100 - MathF.Sqrt( 57 ), round[0].Points[^1].X, 3 );
    }

    [Fact]
    public void TheRectangleBrushReachesIntoItsCornersWhereTheRoundBrushDoesNot( )
    {
        // On x + y = 218, 12.7 from the brush's centre: past the round brush and its 1 px of ink, inside the square's corner.
        var diagonal = Stroke( 2, default, new( 80, 138 ), new( 138, 80 ) );
        var dot = Stroke( 2, default, new Point2( 108, 108 ) );
        var at = new Point2( 100, 100 );

        Assert.Null( StrokeErasing.Cut( diagonal, new( at, at, 10 ) ) );
        Assert.Null( StrokeErasing.Cut( dot, new( at, at, 10 ) ) );
        Assert.Equal( 2, Pieces( StrokeErasing.Cut( diagonal, Square( at, at, 10 ) ) ).Length );
        Assert.Empty( Pieces( StrokeErasing.Cut( dot, Square( at, at, 10 ) ) ) );
    }

    /// <summary>A rotated stroke turns, the square does not: it stays upright on the screen, as Wayscriber's does.</summary>
    [Fact]
    public void TheSquareStaysUprightOverARotatedStroke( )
    {
        // Local (0, 0) to (82, 0) about its centre turned a quarter clockwise is the world line x = 141 from y = 59 to 141; a brush at
        // (150, 150) reaches its lower end by its corner only.
        var turned = Stroke( 2, new( new( 100, 100 ), MathF.PI / 2 ), new( 0, 0 ), new( 82, 0 ) );
        var at = new Point2( 150, 150 );

        Assert.Null( StrokeErasing.Cut( turned, new( at, at, 10 ) ) );
        Assert.Single( Pieces( StrokeErasing.Cut( turned, Square( at, at, 10 ) ) ) );
    }

    /// <summary>Moving diagonally, the square sweeps the hexagon round both ends: its leading corner passes ink the round brush misses.</summary>
    [Fact]
    public void ADiagonalSweepCoversTheHexagonRoundBothSquares( )
    {
        // From (100, 100) to (200, 200) with half side 10 the hexagon's upper edge runs from (110, 90) to (210, 190); ink at (205, 188)
        // lies inside it, 12 from the round brush's path, beyond its 10 px plus the 1 px of ink.
        var dot = Stroke( 2, default, new Point2( 205, 188 ) );

        Assert.Null( StrokeErasing.Cut( dot, new( new( 100, 100 ), new( 200, 200 ), 10 ) ) );
        Assert.Null( StrokeErasing.Cut( dot, Square( new( 100, 100 ), new( 200, 200 ), 5 ) ) );
        Assert.Empty( Pieces( StrokeErasing.Cut( dot, Square( new( 100, 100 ), new( 200, 200 ), 10 ) ) ) );
    }

    [Fact]
    public void ASquareBesideTheStrokeLeavesItUnchanged( )
    {
        var stroke = Horizontal( 4 );

        // The ink's edge is 2 below the centerline at y 100; a square of half side 10 at y 112.5 stops at 102.5.
        Assert.Null( StrokeErasing.Cut( stroke, Square( new( 90, 112.5f ), new( 310, 112.5f ), 10 ) ) );
        Assert.Null( StrokeErasing.Cut( stroke, Square( new( 500, 40 ), new( 500, 160 ), 10 ) ) );
    }
}
