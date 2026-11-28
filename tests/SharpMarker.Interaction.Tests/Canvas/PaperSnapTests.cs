using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// The Shape Pen puts what it recognizes on a board's paper when it is drawn near it, as Wayscriber's does, and leaves it as drawn otherwise.
/// Wayscriber's own cases are among them, in exact positions where it rounds to whole pixels.
/// </summary>
public sealed class PaperSnapTests
{
    private static readonly Paper Grid = new( PaperKind.Grid, 40 );

    private static readonly Paper Isometric = new( PaperKind.IsometricLines, 40 );

    private static readonly double Column = 40 * Math.Sqrt( 3 ) / 2;

    private static readonly Style Pen = ToolSettings
        .Create( 3 )
        .StyleFor( Tool.Pen );

    private static readonly ShapeKindRegistry Kinds = KindCatalog.Create( );

    /// <summary>A level line within 6 of a line of 40-apart paper moves onto it, its ends staying where they were along it; beyond, it stays.</summary>
    [Theory]
    [InlineData( 43, 40 )]
    [InlineData( 37, 40 )]
    [InlineData( 47, 47 )]
    public void ALevelLineMovesOntoTheNearestLevelLine( float drawn, float expected )
    {
        var line = Snap( Line( new( 10, drawn ), new( 110, drawn ) ), Grid );

        Assert.Equal( (new Point2( 10, expected ), new Point2( 110, expected )), Ends( line ) );
    }

    /// <summary>
    /// Squared paper puts an upright line on its uprights; ruled paper has none, so it stays; a line whose ends are not both near one stays
    /// too.
    /// </summary>
    [Theory]
    [InlineData( PaperKind.Grid, 42f, 42f, 40f )]
    [InlineData( PaperKind.Dots, 42f, 42f, 40f )]
    [InlineData( PaperKind.Lines, 42f, 42f, 42f )]
    [InlineData( PaperKind.Grid, 41f, 47f, null )]
    public void AnUprightLineMovesOntoTheNearestUprightLine( PaperKind kind, float startX, float endX, float? expected )
    {
        var drawn = Line( new( startX, 10 ), new( endX, 110 ) );

        var line = Snap( drawn, new( kind, 40 ) );

        Assert.Equal( expected is { } x ? (new Point2( x, 10 ), new Point2( x, 110 )) : Ends( drawn ), Ends( line ) );
    }

    /// <summary>
    /// On isometric paper a line at about 30° moves onto the nearest line at exactly 30°, Wayscriber's (0,1)→(120,69) becoming (0,0)→(120,69.3),
    /// and an upright one onto the nearest upright of its columns.
    /// </summary>
    [Fact]
    public void IsometricPaperPutsSlantedAndUprightLinesOnItsLines( )
    {
        var slanted = Snap( Line( new( 0, 1 ), new( 120, 69 ) ), Isometric );
        var upright = Snap( Line( new( 36, 10 ), new( 36, 110 ) ), Isometric );

        Near( [new( 0, 0 ), new( 120, ( float ) (120 / Math.Sqrt( 3 )) )], [
            Ends( slanted )
                .Start,
            Ends( slanted )
                .End
        ] );

        Near( [new( ( float ) Column, 10 ), new( ( float ) Column, 110 )], [
            Ends( upright )
                .Start,
            Ends( upright )
                .End
        ] );
    }

    /// <summary>
    /// Wayscriber's case: a rectangle drawn a little off squared paper's lines takes them, edge by edge, and one drawn 20 off every line
    /// stays; ruled paper moves only its top and bottom, and isometric paper leaves it as drawn.
    /// </summary>
    [Theory]
    [InlineData( PaperKind.Grid, 42, 38, 117, 83, 40,
        40, 120, 80 )]
    [InlineData( PaperKind.Grid, 20, 20, 120, 80, 20,
        20, 120, 80 )]
    [InlineData( PaperKind.Lines, 42, 38, 117, 83, 42,
        40, 117, 80 )]
    [InlineData( PaperKind.IsometricLines, 42, 38, 117, 83, 42,
        38, 117, 83 )]
    [InlineData( PaperKind.IsometricDots, 36, 38, 102, 83, 36,
        38, 102, 83 )]
    public void ARectanglesEdgesEachMoveOntoTheNearestLine( PaperKind kind, float x, float y, float width, float height, float left, float top,
        float snappedWidth, float snappedHeight )
    {
        var rectangle = new RectangleShape
        {
            Id = ShapeId.New( ),
            Placement = new( new( x, y ), 0 ),
            Style = Pen,
            Size = new( width, height )
        };

        var snapped = Assert.IsType<RectangleShape>( Snapped( rectangle, new( kind, 40 ) ) );

        Assert.Equal( (new Point2( left, top ), new Size2( snappedWidth, snappedHeight )), (snapped.Placement.Origin, snapped.Size) );
    }

    /// <summary>An oval's box takes the lines as a rectangle's does; a narrow one whose sides would meet keeps its width as drawn.</summary>
    [Fact]
    public void AnOvalsBoxTakesTheLinesUnlessItWouldCollapse( )
    {
        var oval = new EllipseShape
        {
            Id = ShapeId.New( ),
            Placement = new( new( 38, 100 ), 0 ),
            Style = Pen,
            Size = new( 5, 58 )
        };

        var snapped = Assert.IsType<EllipseShape>( Snapped( oval, Grid ) );

        Assert.Equal( (new Point2( 38, 100 ), new Size2( 5, 60 )), (snapped.Placement.Origin, snapped.Size) );
    }

    /// <summary>Wayscriber's case: a triangle's corners each move onto the nearest point of isometric paper, lined or dotted.</summary>
    [Theory]
    [InlineData( PaperKind.IsometricLines )]
    [InlineData( PaperKind.IsometricDots )]
    public void ATrianglesCornersMoveOntoTheNearestIsometricPoints( PaperKind kind )
    {
        var triangle = Snap( Triangle( new( 72, 157 ), new( 205, 163 ), new( 140, 43 ) ), new( kind, 40 ) );

        Near( [new( ( float ) (2 * Column), 160 ), new( ( float ) (6 * Column), 160 ), new( ( float ) (4 * Column), 40 )], Corners( triangle ) );
    }

    /// <summary>Every other column of isometric points sits half a spacing lower, as the paper draws them.</summary>
    [Fact]
    public void OddIsometricColumnsSitHalfASpacingLower( )
    {
        var triangle = Snap( Triangle( new( 36, 22 ), new( 102, 19 ), new( 70, 78 ) ), Isometric );

        Near( [new( ( float ) Column, 20 ), new( ( float ) (3 * Column), 20 ), new( ( float ) (2 * Column), 80 )], Corners( triangle ) );
    }

    /// <summary>On squared paper a triangle's corners take the nearest lines each way; a snap that would squash it to under half is not made.</summary>
    [Fact]
    public void ATrianglesCornersTakeTheNearestLinesUnlessThatSquashesIt( )
    {
        var triangle = Snap( Triangle( new( 42, 38 ), new( 118, 41 ), new( 79, 117 ) ), Grid );
        var small = Triangle( new( 38, 38 ), new( 44, 39 ), new( 41, 45 ) );

        Assert.Equal( [new( 40, 40 ), new( 120, 40 ), new( 80, 120 )], Corners( triangle ) );
        Assert.Same( small, Snapped( small, Grid ) );
    }

    /// <summary>Plain paper, and a turned shape, leave a shape as drawn.</summary>
    [Fact]
    public void PlainPaperAndATurnedShapeLeaveItAsDrawn( )
    {
        var line = Line( new( 10, 43 ), new( 110, 43 ) );
        var turned = line with { Placement = line.Placement with { Rotation = 0.5f } };

        Assert.Same( line, Snapped( line, Paper.Plain ) );
        Assert.Same( turned, Snapped( turned, Grid ) );
    }

    /// <summary>
    /// A line drawn with the Shape Pen 3 off a line of the shown board's grid lands on it, as its preview showed; with snapping turned off, or
    /// on the live desktop, where no paper is drawn, it stays where it was drawn.
    /// </summary>
    [Theory]
    [InlineData( true, true )]
    [InlineData( false, true )]
    [InlineData( true, false )]
    public void AShapePenLineLandsOnTheShownBoardsPaper( bool snap, bool board )
    {
        var s = OnGrid( snap, board );
        var near = Nearest( s );

        var (preview, line) = DrawLine( s, new( near.X, near.Y + 3 ), new( near.X + 200, near.Y + 3 ) );

        var expected = snap && board ? near.Y : near.Y + 3;
        Near( [new( near.X, expected ), new( near.X + 200, expected )], [
            Ends( line )
                .Start,
            Ends( line )
                .End
        ] );

        Assert.Equal( (preview.Placement, preview.Start, preview.End), (line.Placement, line.Start, line.End) );
    }

    /// <summary>
    /// A line levelled or stood upright from a slightly sloping stroke goes on the paper only when both ends of the stroke were near the same
    /// line, as Wayscriber decides it, not where the line was levelled to: ends 3 and 5 off go on it, 3 and 13 off stay as levelled.
    /// </summary>
    [Theory]
    [InlineData( false, 2, true )]
    [InlineData( false, 10, false )]
    [InlineData( true, 2, true )]
    [InlineData( true, 10, false )]
    public void AnAlignedLineGoesOnThePaperOnlyWhenBothEndsOfItsStrokeWereNear( bool upright, float drift, bool snaps )
    {
        var s = OnGrid( true, true );
        var near = Nearest( s );
        var off = snaps ? 0 : 3;

        var (_, line) = upright
            ? DrawLine( s, new( near.X + 3, near.Y ), new( near.X + 3 + drift, near.Y + 200 ) )
            : DrawLine( s, new( near.X, near.Y + 3 ), new( near.X + 200, near.Y + 3 + drift ) );

        var (start, end) = Ends( line );
        Assert.Equal( upright ? (near.X + off, near.X + off) : (near.Y + off, near.Y + off), upright ? (start.X, end.X) : (start.Y, end.Y) );
    }

    /// <summary>The same for a line given the stroke it was recognized from, levelled to where the stroke began.</summary>
    [Theory]
    [InlineData( 323, 333, 323 )]
    [InlineData( 321, 325, 320 )]
    public void ALevelledLineGoesOnThePaperOnlyWhenBothEndsOfItsStrokeWereNear( float first, float last, float expected )
    {
        var levelled = Line( new( 300, first ), new( 500, first ) );

        var line = Assert.IsType<LineShape>( Kinds
            .For( levelled )
            .SnapToPaper( levelled, Grid, (new( 300, first ), new( 500, last )) ) );

        Assert.Equal( (new Point2( 300, expected ), new Point2( 500, expected )), Ends( line ) );
    }

    /// <summary>The Shape Pen on the live desktop, or on a whiteboard of 40-apart squared paper, snapping on or off.</summary>
    private static Scenario OnGrid( bool snap, bool board )
    {
        var s = Scenario
            .Start( new( )
            {
                Drawing = new( ) { ShapeRecognitionPaperSnap = snap },
                Boards = new( )
                {
                    Templates =
                    [
                        new( )
                        {
                            Id = "whiteboard",
                            Name = "Whiteboard",
                            Color = "#f8f9fc",
                            Paper = "grid",
                            Spacing = 40
                        }
                    ]
                }
            } )
            .Key( TestKeys.S );

        if ( board )
        {
            s.Command( CommandNames.ToggleWhiteboard );
        }

        return s;
    }

    /// <summary>A crossing of the 40-apart lines in view, in the board's units.</summary>
    private static Point2 Nearest( Scenario s )
    {
        var corner = s.App.State.Viewport.ToScene( new( 300, 200 ) );

        return new( MathF.Round( corner.X / 40 ) * 40, MathF.Round( corner.Y / 40 ) * 40 );
    }

    /// <summary>A Shape Pen stroke from <paramref name="start"/> to <paramref name="end"/>, in the board's units: the line it showed, and kept.</summary>
    private static (LineShape Preview, LineShape Kept) DrawLine( Scenario s, Point2 start, Point2 end )
    {
        var from = s.App.State.Viewport.ToScreen( start );
        var to = s.App.State.Viewport.ToScreen( end );
        s.Press( from.X, from.Y );
        for ( var index = 1; index <= 40; index++ )
        {
            s.Move( from.X + (to.X - from.X) * index / 40, from.Y + (to.Y - from.Y) * index / 40 );
        }

        var preview = Assert.IsType<LineShape>( Assert.IsType<RecognizedShapeVisual>( s
                .App.Build( )
                .Single( node => node.Key.Owner == "shape-recognition" )
                .Payload )
            .Shape );

        s.Release( );

        return (preview, Assert.IsType<LineShape>( Assert.Single( s.Scene.Shapes ) ));
    }

    /// <summary>A line drawn from a stroke that starts at (5, 5), its ends given from there, as recognition gives them.</summary>
    private static LineShape Line( Point2 start, Point2 end ) => new( )
    {
        Id = ShapeId.New( ),
        Placement = new( new( 5, 5 ), 0 ),
        Style = Pen,
        Start = new( start.X - 5, start.Y - 5 ),
        End = new( end.X - 5, end.Y - 5 )
    };

    private static PolygonShape Triangle( Point2 a, Point2 b, Point2 c ) => new( )
    {
        Id = ShapeId.New( ),
        Placement = new( new( 5, 5 ), 0 ),
        Style = Pen,
        Vertices = [new( a.X - 5, a.Y - 5 ), new( b.X - 5, b.Y - 5 ), new( c.X - 5, c.Y - 5 )]
    };

    private static T Snap<T>( T shape, Paper paper ) where T : Shape => Assert.IsType<T>( Snapped( shape, paper ) );

    /// <summary>A shape put on the paper as if recognized from a stroke drawn along it: a line's from its start to its end.</summary>
    private static Shape Snapped( Shape shape, Paper paper ) =>
        Kinds
            .For( shape )
            .SnapToPaper( shape, paper, shape is LineShape line ? Ends( line ) : default );

    private static (Point2 Start, Point2 End) Ends( LineShape line ) => (World( line, line.Start ), World( line, line.End ));

    private static ImmutableArray<Point2> Corners( PolygonShape triangle ) => [.. triangle.Vertices.Select( vertex => World( triangle, vertex ) )];

    /// <summary>Points alike to a thousandth, as a point on the paper keeps its place to about a millionth once given from where the stroke began.</summary>
    private static void Near( ImmutableArray<Point2> expected, ImmutableArray<Point2> actual )
    {
        Assert.Equal( expected.Length, actual.Length );
        foreach ( var (want, got) in expected.Zip( actual ) )
        {
            Assert.Equal( want.X, got.X, 0.001f );
            Assert.Equal( want.Y, got.Y, 0.001f );
        }
    }

    private static Point2 World( Shape shape, Point2 local ) => new( shape.Placement.Origin.X + local.X, shape.Placement.Origin.Y + local.Y );
}
