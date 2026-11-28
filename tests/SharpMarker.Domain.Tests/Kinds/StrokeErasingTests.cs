using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.TestSupport;

namespace SharpMarker.Domain.Tests;

public sealed class StrokeErasingTests
{
    private static readonly ShapeContext Context = new( new TestTextLayout( ), _ => null );

    private static readonly StrokeKindModule Kind = new( );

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

    private static StrokeShape Horizontal( ) => Stroke( 4, new( new( 100, 100 ), 0 ), new( 0, 0 ), new( 50, 0 ), new( 100, 0 ), new( 150, 0 ),
        new( 200, 0 ) );

    private static EraserSweep Vertical( float worldX, float radius ) => new( new( worldX, 40 ), new( worldX, 160 ), radius );

    private static StrokeShape[] Pieces( ImmutableArray<Shape>? cut ) =>
    [
        .. Assert
            .NotNull( cut )
            .Cast<StrokeShape>( )
    ];

    private static Point2 World( StrokeShape shape, Point2 local ) =>
        shape
            .Placement.Transform( Kind.LocalBounds( shape, Context ) )
            .Transform( local );

    [Fact]
    public void AMiddleCutSplitsTheStrokeIntoTwoPiecesWhoseEndsLieOnTheBrushBoundary( )
    {
        var stroke = Horizontal( );

        // Brush radius 10 plus half the 4 px stroke width: centerline x 188..212 (local 88..112) is removed.
        var pieces = Pieces( StrokeErasing.Cut( stroke, Vertical( 200, 10 ) ) );

        Assert.Equal( 2, pieces.Length );
        Assert.Equal( stroke.Id, pieces[0].Id );
        Assert.NotEqual( stroke.Id, pieces[1].Id );
        Assert.Equal( [new Point2( 0, 0 ), new Point2( 50, 0 ), new Point2( 88, 0 )], pieces[0]
            .Points.ToArray( ) );

        Assert.Equal( [new Point2( 112, 0 ), new Point2( 150, 0 ), new Point2( 200, 0 )], pieces[1]
            .Points.ToArray( ) );

        Assert.All( pieces, piece =>
        {
            Assert.Equal( stroke.Style, piece.Style );
            Assert.Equal( stroke.Placement, piece.Placement );
            Assert.Equal( stroke.Kind, piece.Kind );
        } );

        Assert.Equal( 12, MathF.Abs( World( pieces[0], pieces[0]
                                             .Points[^1] )
                                         .X -
                                     200 ), 3 );

        Assert.Equal( 12, MathF.Abs( World( pieces[1], pieces[1]
                                             .Points[0] )
                                         .X -
                                     200 ), 3 );
    }

    [Fact]
    public void AnEndCutShortensTheStrokeUnderItsOwnId( )
    {
        var stroke = Horizontal( );

        var pieces = Pieces( StrokeErasing.Cut( stroke, Vertical( 300, 10 ) ) );

        var piece = Assert.Single( pieces );
        Assert.Equal( stroke.Id, piece.Id );
        Assert.Equal( [new Point2( 0, 0 ), new Point2( 50, 0 ), new Point2( 100, 0 ), new Point2( 150, 0 ), new Point2( 188, 0 )], piece.Points.ToArray( ) );
    }

    [Fact]
    public void ASweepAlongTheWholeStrokeErasesItAndASweepBesideItLeavesItUnchanged( )
    {
        var stroke = Horizontal( );

        Assert.Empty( Pieces( StrokeErasing.Cut( stroke, new( new( 90, 100 ), new( 310, 100 ), 3 ) ) ) );
        Assert.Empty( Pieces( StrokeErasing.Cut( Stroke( 4, default, new Point2( 5, 5 ) ), new( new( 0, 0 ), new( 0, 0 ), 6 ) ) ) );

        // The painted edge is 2 px from the centerline; a 10 px brush at 12.5 px leaves a visible gap and must not cut.
        Assert.Null( StrokeErasing.Cut( stroke, new( new( 90, 112.5f ), new( 310, 112.5f ), 10 ) ) );
        Assert.Null( StrokeErasing.Cut( stroke, Vertical( 500, 10 ) ) );
    }

    [Fact]
    public void EveryCrossingOfAZigzagCutsItsOwnGap( )
    {
        var zigzag = Stroke( 2, default, new( 0, -50 ), new( 20, 50 ), new( 40, -50 ), new( 60, 50 ),
            new( 80, -50 ) );

        var pieces = Pieces( StrokeErasing.Cut( zigzag, new( new( -100, 0 ), new( 200, 0 ), 5 ) ) );

        Assert.Equal( 5, pieces.Length );
        Assert.Equal( zigzag.Id, pieces[0].Id );
        Assert.Equal( 5, pieces
            .Select( piece => piece.Id )
            .Distinct( )
            .Count( ) );

        Assert.All( pieces.SelectMany( piece => piece.Points ), point => Assert.True( MathF.Abs( point.Y ) >= 6 - 1e-3f, $"{point} is erased ink" ) );
        Assert.All( pieces.Skip( 1 ), piece => Assert.Equal( 6, MathF.Abs( piece.Points[0].Y ), 3 ) );
        Assert.All( pieces.SkipLast( 1 ), piece => Assert.Equal( 6, MathF.Abs( piece.Points[^1].Y ), 3 ) );
        Assert.Equal( new Point2( 0, -50 ), pieces[0]
            .Points[0] );

        Assert.Equal( new Point2( 80, -50 ), pieces[^1]
            .Points[^1] );

        Assert.Equal( [new Point2( 20, 50 )], pieces[1]
            .Points.Where( point => point.Y == 50 )
            .ToArray( ) );
    }

    [Fact]
    public void PressureSamplesStayWithTheirPointsAndInterpolateAtTheCuts( )
    {
        var stroke = Horizontal( ) with { Pressure = [0, 0.25f, 0.5f, 0.75f, 1] };

        var pieces = Pieces( StrokeErasing.Cut( stroke, Vertical( 200, 10 ) ) );

        // Here radius = x/100, so |100-x| <= 10+x/100 cuts 90/1.01 .. 110/.99.
        Assert.Equal( [0, 0.25f, (90f / 1.01f) / 200], pieces[0].Pressure!.Value.ToArray( ), new FloatTolerance( 1e-5f ) );
        Assert.Equal( [(110f / .99f) / 200, 0.75f, 1], pieces[1].Pressure!.Value.ToArray( ), new FloatTolerance( 1e-5f ) );
        Assert.All( pieces, piece => Assert.Equal( piece.Points.Length, piece.Pressure!.Value.Length ) );
        Assert.Null( Pieces( StrokeErasing.Cut( Horizontal( ), Vertical( 200, 10 ) ) )[0].Pressure );
    }

    [Fact]
    public void RotatedInkIsCutWhereItAppearsAndEveryPieceKeepsItsWorldPosition( )
    {
        var stroke = Horizontal( ) with { Placement = new( new( 100, 100 ), MathF.PI / 3 ) };
        var center = World( stroke, new( 100, 0 ) );
        var across = World( stroke, new( 100, 80 ) ) - center;

        var pieces = Pieces( StrokeErasing.Cut( stroke, new( center + across, center + across * -1, 10 ) ) );

        Assert.Equal( 2, pieces.Length );
        foreach ( var piece in pieces )
        {
            Assert.NotEqual( stroke.Placement.Origin, piece.Placement.Origin );
            Assert.Equal( stroke.Placement.Rotation, piece.Placement.Rotation );
            foreach ( var point in piece.Points.Where( point => point.X is 0 or 50 or 150 or 200 ) )
            {
                var expected = World( stroke, point );
                var actual = World( piece, point );
                Assert.Equal( expected.X, actual.X, 3 );
                Assert.Equal( expected.Y, actual.Y, 3 );
            }
        }

        Assert.Equal( 12, (World( pieces[0], pieces[0]
                               .Points[^1] ) -
                           center).Length, 3 );

        Assert.Equal( 12, (World( pieces[1], pieces[1]
                               .Points[0] ) -
                           center).Length, 3 );
    }

    [Fact]
    public void FragmentsShorterThanTheMinimumAreDroppedAndTheIdMovesToTheFirstKeptPiece( )
    {
        var stroke = Stroke( 4, default, new( 0, 0 ), new( 100, 0 ) );

        // Reach 12 around x = 12.1 erases 0.1..24.1, leaving a 0.1 px sliver at the start.
        var pieces = Pieces( StrokeErasing.Cut( stroke, new( new( 12.1f, -20 ), new( 12.1f, 20 ), 10 ) ) );

        var piece = Assert.Single( pieces );
        Assert.Equal( stroke.Id, piece.Id );
        Assert.Equal( 24.1f, piece.Points[0].X, 3 );
        Assert.True( StrokeErasing.MinimumPieceLength < 1 );
    }

    [Fact]
    public void OnlyFreehandInkCanBeCut( )
    {
        var style = Session
            .Create( )
            .Tools.StyleFor( Tool.Rectangle );

        Shape[] others =
        [
            new LineShape
            {
                Id = ShapeId.New( ),
                Placement = default,
                Style = style,
                End = new( 100, 0 )
            },
            new ArrowShape
            {
                Id = ShapeId.New( ),
                Placement = default,
                Style = style,
                End = new( 100, 0 )
            },
            new RectangleShape
            {
                Id = ShapeId.New( ),
                Placement = default,
                Style = style,
                Size = new( 100, 100 )
            },
            new EllipseShape
            {
                Id = ShapeId.New( ),
                Placement = default,
                Style = style,
                Size = new( 100, 100 )
            },
            new PolygonShape
            {
                Id = ShapeId.New( ),
                Placement = default,
                Style = style,
                Vertices = [new( 0, 0 ), new( 100, 0 ), new( 50, 90 )]
            },
            new TextShape
            {
                Id = ShapeId.New( ),
                Placement = default,
                Style = style,
                Text = "ink",
                TextStyle = new( "Sans", 20 )
            },
            new ImageShape
            {
                Id = ShapeId.New( ),
                Placement = default,
                Style = style,
                Asset = new( new string( 'a', 64 ) ),
                Size = new( 100, 100 )
            },
            new RedactionShape
            {
                Id = ShapeId.New( ),
                Placement = default,
                Style = style,
                Area = new( RedactionAreaKind.Rectangle, new( 100, 100 ) ),
                Mode = RedactionMode.Secure,
                Strength = 12
            }
        ];

        foreach ( var shape in others )
        {
            Assert.False( StrokeErasing.CanErase( shape ) );
            Assert.Null( StrokeErasing.Cut( shape, new( new( -10, 50 ), new( 110, 50 ), 40 ) ) );
        }

        var highlighter = Horizontal( ) with { Kind = StrokeKind.Highlighter };
        Assert.True( StrokeErasing.CanErase( highlighter ) );
    }

    [Fact]
    public void SplittingKeepsPiecesAtTheOriginalZOrderAndRespectsLocks( )
    {
        var rectangle = new RectangleShape
        {
            Id = ShapeId.New( ),
            Placement = default,
            Style = Session
                .Create( )
                .Tools.StyleFor( Tool.Rectangle ),
            Size = new( 10, 10 )
        };

        var group = GroupId.New( );
        var stroke = Horizontal( ) with { Group = group };
        var partner = rectangle with { Id = ShapeId.New( ), Group = group };
        var above = rectangle with { Id = ShapeId.New( ) };
        var scene = SceneEdits.Add( Session
                .Create( )
                .Document.Scenes[0], [rectangle, stroke, partner, above] ).Value;

        var cut = Assert.NotNull( StrokeErasing.Cut( stroke, Vertical( 200, 10 ) ) );

        var split = SceneEdits.Split( scene, ImmutableDictionary<ShapeId, ImmutableArray<Shape>>.Empty.Add( stroke.Id, cut ) );

        Assert.True( split.Success );
        Assert.Equal( [rectangle.Id, cut[0].Id, cut[1].Id, partner.Id, above.Id], split
            .Value.Shapes.Select( shape => shape.Id )
            .ToArray( ) );

        Assert.All( split
            .Value.Shapes.Skip( 1 )
            .Take( 3 ), shape => Assert.Equal( group, shape.Group ) );

        var erased = SceneEdits.Split( scene, ImmutableDictionary<ShapeId, ImmutableArray<Shape>>.Empty.Add( stroke.Id, [] ) ).Value;

        Assert.Equal( [rectangle.Id, partner.Id, above.Id], erased
            .Shapes.Select( shape => shape.Id )
            .ToArray( ) );

        Assert.Null( erased.Shapes[1].Group );

        var locked = SceneEdits.Lock( scene, [partner.Id] ).Value;

        Assert.Equal( EditRefusal.AllLocked, SceneEdits.Split( locked, ImmutableDictionary<ShapeId, ImmutableArray<Shape>>.Empty.Add( stroke.Id, cut ) )
            .Refusal );

        Assert.Equal( EditRefusal.DuplicateId, SceneEdits.Split( scene,
                ImmutableDictionary<ShapeId, ImmutableArray<Shape>>.Empty.Add( stroke.Id, [cut[0], cut[1] with { Id = above.Id }] ) )
            .Refusal );
    }

    private sealed class FloatTolerance( float tolerance ) : IEqualityComparer<float>
    {
        public bool Equals( float x, float y ) => MathF.Abs( x - y ) <= tolerance;

        public int GetHashCode( float value ) => 0;
    }
}
