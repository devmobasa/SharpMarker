using System.Collections.Immutable;
using CsCheck;
using Wayscriber.Domain;
using Wayscriber.Domain.Kinds;
using Wayscriber.Interaction.Replay;

namespace Wayscriber.Interaction.Tests;

/// <summary>
/// Differential tests comparing <see cref="ReplayFrames.Prepare"/> and <see cref="ReplayStep.At"/> against a fresh uncached reference
/// across random scenes, strokes, lines, redactions, z-order changes and reveal shares in <c>[0, 1]</c>.
/// </summary>
public sealed class ReplayStepDifferentialTests
{
    private static readonly ShapeKindRegistry Kinds = KindCatalog.Create( );

    private enum ReplayShapeKind
    {
        Stroke, PressureStroke, Line, Rectangle, Redaction
    }

    private readonly record struct ShapeSpec( ReplayShapeKind Kind, int PointCount, float X, float Y, float Dx, float Dy );

    private readonly record struct TransitionSpec(
        ShapeSpec[] BeforeSpecs,
        ShapeSpec[] AddedSpecs,
        int[] AfterOrderSeed,
        bool SameSceneId,
        float[] Shares );

    [Fact]
    public void PreparedReplayStepMatchesUncachedReferenceAcrossRandomTransitionsAndShares( )
    {
        var shapeGen = Gen.Select(
            Gen.Enum<ReplayShapeKind>( ),
            Gen.Int[1, 16],
            Gen.Float[0, 300],
            Gen.Float[0, 300],
            Gen.Float[5, 120],
            Gen.Float[-80, 80],
            ( kind, count, x, y, dx, dy ) => new ShapeSpec( kind, count, x, y, dx, dy ) );

        var transitionGen = Gen.Select(
            shapeGen.Array[0, 10],
            shapeGen.Array[0, 6],
            Gen.Int[0, 100].Array[0, 16],
            Gen.Frequency( (9, Gen.Const( true )), (1, Gen.Const( false )) ),
            Gen.Float[0, 1].Array[2, 8],
            ( before, added, order, sameId, shares ) => new TransitionSpec( before, added, order, sameId, shares ) );

        transitionGen.Sample( VerifyTransition, iter: 150 );
    }

    private static void VerifyTransition( TransitionSpec spec )
    {
        var style = new Style( new( 20, 20, 20 ), 4, null, 1, LineCap.Round, LineJoin.Round );
        var beforeShapes = spec.BeforeSpecs.Select( item => BuildShape( item, style ) ).ToArray( );
        var addedShapes = spec.AddedSpecs.Select( item => BuildShape( item, style ) ).ToArray( );
        var combined = beforeShapes.Concat( addedShapes ).ToList( );

        // Randomly drop or reorder some shapes in after to exercise redaction uncovering and ordering.
        for ( var index = 0; index < spec.AfterOrderSeed.Length && combined.Count > 1; index++ )
        {
            var left = spec.AfterOrderSeed[index] % combined.Count;
            var right = (spec.AfterOrderSeed[index] / 7 + index) % combined.Count;
            (combined[left], combined[right]) = (combined[right], combined[left]);
        }

        var before = Scene.Create( "ReplayBefore" ) with { Shapes = [.. beforeShapes] };
        var after = (spec.SameSceneId ? before : Scene.Create( "ReplayAfter" )) with { Shapes = [.. combined] };

        var prepared = ReplayFrames.Prepare( before, after );
        foreach ( var share in spec.Shares )
        {
            var actual = prepared.At( share );
            var expected = ReferenceBetween( before, after, share );

            Assert.Equal( expected.Id, actual.Id );
            Assert.Equal( ReferenceEquals( expected, before ), !prepared.Grows );
            Assert.Equal( ReferenceEquals( expected, before ), ReferenceEquals( actual, before ) );
            Assert.Equal( expected.Shapes.Length, actual.Shapes.Length );
            for ( var index = 0; index < expected.Shapes.Length; index++ )
            {
                Assert.True( SceneEquality.ShapeEquals( expected.Shapes[index], actual.Shapes[index], Kinds ) );
            }
        }
    }

    private static Shape BuildShape( ShapeSpec spec, Style style ) => spec.Kind switch
    {
        ReplayShapeKind.Stroke => new StrokeShape
        {
            Id = ShapeId.New( ),
            Placement = new( new( spec.X, spec.Y ), 0 ),
            Style = style,
            Points = BuildPoints( spec )
        },
        ReplayShapeKind.PressureStroke => new StrokeShape
        {
            Id = ShapeId.New( ),
            Placement = new( new( spec.X, spec.Y ), 0 ),
            Style = style,
            Points = BuildPoints( spec ),
            Pressure = [.. Enumerable.Range( 0, spec.PointCount ).Select( index => 0.2f + 0.8f * (index % 5) / 4f )]
        },
        ReplayShapeKind.Line => new LineShape
        {
            Id = ShapeId.New( ),
            Placement = new( new( spec.X, spec.Y ), 0 ),
            Style = style,
            End = new( spec.Dx, spec.Dy )
        },
        ReplayShapeKind.Redaction => new RedactionShape
        {
            Id = ShapeId.New( ),
            Placement = new( new( spec.X, spec.Y ), 0 ),
            Style = style,
            Area = new( RedactionAreaKind.Rectangle, new( MathF.Abs( spec.Dx ), MathF.Max( 8, MathF.Abs( spec.Dy ) ) ) ),
            Mode = RedactionMode.Secure,
            Strength = 10
        },
        _ => new RectangleShape
        {
            Id = ShapeId.New( ),
            Placement = new( new( spec.X, spec.Y ), 0 ),
            Style = style,
            Size = new( MathF.Abs( spec.Dx ), MathF.Max( 8, MathF.Abs( spec.Dy ) ) )
        }
    };

    private static ImmutableArray<Point2> BuildPoints( ShapeSpec spec ) =>
    [
        .. Enumerable
            .Range( 0, spec.PointCount )
            .Select( index => new Point2( spec.Dx * index / Math.Max( 1, spec.PointCount - 1 ), spec.Dy * (index % 3) / 2f ) )
    ];

    private static Scene ReferenceBetween( Scene before, Scene after, float share )
    {
        if ( before.Id != after.Id || IsAnyUncovered( before.Shapes, after.Shapes ) )
        {
            return before;
        }

        var known = before.Shapes.ToDictionary( shape => shape.Id );
        var growing = false;
        var shown = ImmutableArray.CreateBuilder<Shape>( after.Shapes.Length );
        foreach ( var shape in after.Shapes )
        {
            if ( known.TryGetValue( shape.Id, out var kept ) )
            {
                shown.Add( kept );
            }
            else if ( ShapeReveal.Part( shape, share ) is { } part )
            {
                shown.Add( part );
                growing = true;
            }
        }

        return growing ? before with { Shapes = shown.ToImmutable( ) } : before;
    }

    private static bool IsAnyUncovered( ImmutableArray<Shape> before, ImmutableArray<Shape> after )
    {
        if ( !before.Any( RedactionKind.Hides ) )
        {
            return false;
        }

        var places = new Dictionary<ShapeId, int>( );
        for ( var place = 0; place < before.Length; place++ )
        {
            places[before[place].Id] = place;
        }

        var highest = -1;
        foreach ( var shape in after )
        {
            if ( !places.TryGetValue( shape.Id, out var place ) )
            {
                continue;
            }

            if ( RedactionKind.Hides( shape ) )
            {
                highest = Math.Max( highest, place );
            }
            else if ( place < highest )
            {
                return true;
            }
        }

        return false;
    }
}
