using System.Collections.Immutable;
using CsCheck;
using Wayscriber.Domain;
using Wayscriber.Domain.Kinds;
using Wayscriber.Interaction.Canvas;
using Wayscriber.Interaction.Input;
using Wayscriber.Interaction.Runtime.Core;
using Wayscriber.TestSupport;

namespace Wayscriber.Interaction.Tests;

/// <summary>
/// Differential tests comparing slab-clipped <see cref="EraseSession"/> and <see cref="PixelEraseSession"/> against fresh
/// unclipped brute-force references across random shapes, rotations, groups, locks, zero-length sweeps and diagonal sweeps.
/// </summary>
public sealed class EraseClippingDifferentialTests
{
    private static readonly ShapeKindRegistry Kinds = KindCatalog.Create( );

    private static readonly ShapeContext Context = new( new TestTextLayout( ), _ => null );

    private enum EraseShapeKind
    {
        Rectangle, Ellipse, Line, Stroke, Stamp
    }

    private readonly record struct ShapeSpec(
        EraseShapeKind Kind, float X, float Y, float Width, float Height, float StrokeWidth, float Rotation, bool Locked, int GroupSlot );

    private readonly record struct SweepPoint( float X, float Y );

    [Fact]
    public void ClippedEraseSessionMatchesUnclippedReference( )
    {
        var shapeGen = Gen.Select(
            Gen.Enum<EraseShapeKind>( ),
            Gen.Float[-120, 320],
            Gen.Float[-120, 320],
            Gen.Float[4, 90],
            Gen.Float[4, 90],
            Gen.Float[1, 24],
            Gen.Float[-MathF.PI, MathF.PI],
            Gen.Bool,
            Gen.Int[0, 3],
            ( kind, x, y, w, h, stroke, rot, locked, group ) => new ShapeSpec( kind, x, y, w, h, stroke, rot, locked, group ) );

        var sweepGen = Gen.Select( Gen.Float[-160, 360], Gen.Float[-160, 360], ( x, y ) => new SweepPoint( x, y ) );

        Gen
            .Select( shapeGen.Array[1, 24], sweepGen.Array[2, 8], Gen.OneOf( Gen.Const( 0.5f ), Gen.Const( 1f ), Gen.Const( 2f ) ),
                Gen.OneOf( Gen.Const( 6f ), Gen.Const( 12f ) ),
                ( specs, points, zoom, tolerance ) => (specs, points, zoom, tolerance) )
            .Sample( sample => VerifyObjectErase( sample.specs, sample.points, sample.zoom, sample.tolerance ), iter: 120 );
    }

    [Fact]
    public void ClippedEraseSessionHandlesZeroLengthAndAxisAlignedSweeps( )
    {
        var style = new Style( new( 20, 20, 20 ), 12, null, 1, LineCap.Round, LineJoin.Round );
        var shapes = ImmutableArray.Create<Shape>(
            new RectangleShape { Id = ShapeId.New( ), Placement = new( new( 100, 100 ), MathF.PI / 4 ), Style = style, Size = new( 40, 40 ) },
            new LineShape { Id = ShapeId.New( ), Placement = new( new( 220, 100 ), 0 ), Style = style, End = new( 60, 0 ) } );

        var scene = Scene.Create( "Sweep" ) with { Shapes = shapes };
        SweepPoint[][] sweeps =
        [
            [new( 120, 120 ), new( 120, 120 )],
            [new( 0, 120 ), new( 320, 120 )],
            [new( 250, 0 ), new( 250, 240 )],
            [new( 0, 0 ), new( 320, 320 )]
        ];

        foreach ( var points in sweeps )
        {
            VerifySceneObjectErase( scene, points, zoom: 1, hitTolerance: 8 );
        }
    }

    [Theory]
    [InlineData( EraserShape.Round )]
    [InlineData( EraserShape.Rectangle )]
    public void ClippedPixelEraseSessionMatchesUnclippedReference( EraserShape brush )
    {
        var strokeGen = Gen.Select(
            Gen.Float[-80, 280],
            Gen.Float[-80, 280],
            Gen.Float[10, 120],
            Gen.Float[-60, 60],
            Gen.Float[2, 18],
            Gen.Float[-MathF.PI, MathF.PI],
            ( x, y, dx, dy, width, rotation ) => (x, y, dx, dy, width, rotation) );

        var sweepGen = Gen.Select( Gen.Float[-120, 320], Gen.Float[-120, 320], ( x, y ) => new SweepPoint( x, y ) );

        Gen
            .Select( strokeGen.Array[1, 16], sweepGen.Array[2, 6], Gen.Float[2, 16],
                ( specs, points, width ) => (specs, points, width) )
            .Sample( sample => VerifyPixelErase( sample.specs, sample.points, sample.width, brush ), iter: 80 );
    }

    private static void VerifyObjectErase( ShapeSpec[] specs, SweepPoint[] points, float zoom, float hitTolerance )
    {
        var groups = Enumerable
            .Range( 0, 3 )
            .Select( _ => GroupId.New( ) )
            .ToArray( );

        var builder = ImmutableArray.CreateBuilder<Shape>( specs.Length );
        foreach ( var spec in specs )
        {
            var style = new Style( new( 20, 20, 20 ), spec.StrokeWidth, null, 1, LineCap.Round, LineJoin.Round );
            GroupId? group = spec.GroupSlot == 0 ? null : groups[spec.GroupSlot - 1];
            Shape shape = spec.Kind switch
            {
                EraseShapeKind.Ellipse => new EllipseShape
                {
                    Id = ShapeId.New( ),
                    Placement = new( new( spec.X, spec.Y ), spec.Rotation ),
                    Style = style,
                    Size = new( spec.Width, spec.Height ),
                    Locked = spec.Locked,
                    Group = group
                },
                EraseShapeKind.Line => new LineShape
                {
                    Id = ShapeId.New( ),
                    Placement = new( new( spec.X, spec.Y ), spec.Rotation ),
                    Style = style,
                    End = new( spec.Width, spec.Height ),
                    Locked = spec.Locked,
                    Group = group
                },
                EraseShapeKind.Stroke => new StrokeShape
                {
                    Id = ShapeId.New( ),
                    Placement = new( new( spec.X, spec.Y ), spec.Rotation ),
                    Style = style,
                    Points = [new( 0, 0 ), new( spec.Width / 2, spec.Height ), new( spec.Width, 0 )],
                    Locked = spec.Locked,
                    Group = group
                },
                EraseShapeKind.Stamp => new StampShape
                {
                    Id = ShapeId.New( ),
                    Placement = new( new( spec.X, spec.Y ), spec.Rotation ),
                    Style = style,
                    Size = Math.Clamp( spec.Width, StampLimits.MinimumSize, StampLimits.MaximumSize ),
                    Locked = spec.Locked,
                    Group = group
                },
                _ => new RectangleShape
                {
                    Id = ShapeId.New( ),
                    Placement = new( new( spec.X, spec.Y ), spec.Rotation ),
                    Style = style,
                    Size = new( spec.Width, spec.Height ),
                    Locked = spec.Locked,
                    Group = group
                }
            };

            builder.Add( shape );
        }

        var scene = Scene.Create( "ObjectErase" ) with { Shapes = builder.MoveToImmutable( ) };
        VerifySceneObjectErase( scene, points, zoom, hitTolerance );
    }

    private static void VerifySceneObjectErase( Scene scene, SweepPoint[] points, float zoom, float hitTolerance )
    {
        var viewport = new Viewport( new( 800, 600 ) ) with { Zoom = zoom };
        var host = new EraseStub( scene, viewport, hitTolerance );
        var session = new EraseSession( host, new( points[0].X, points[0].Y ) );
        for ( var index = 1; index < points.Length; index++ )
        {
            var screen = viewport.ToScreen( new Point2( points[index].X, points[index].Y ) );
            session.Update( new PointerMoved( index, screen, PointerButtons.Left, Modifiers.None ) );
        }

        var actual = session.Commit( )?.Value ?? scene;
        var expected = ReferenceObjectErase( scene, points, viewport, hitTolerance );

        Assert.Equal( expected.Shapes.Select( shape => shape.Id ), actual.Shapes.Select( shape => shape.Id ) );
    }

    private static Scene ReferenceObjectErase( Scene scene, SweepPoint[] points, Viewport viewport, float hitTolerance )
    {
        var blocked = scene
            .Shapes.Where( shape => shape is { Locked: true, Group: not null } )
            .Select( shape => shape.Group )
            .ToHashSet( );

        var groups = scene
            .Shapes.Where( shape => shape.Group is not null )
            .GroupBy( shape => shape.Group!.Value )
            .ToDictionary( group => group.Key, group => group.Select( shape => shape.Id ).ToArray( ) );

        var targets = new HashSet<ShapeId>( );
        var tolerance = hitTolerance / viewport.Zoom;
        var previous = new Point2( points[0].X, points[0].Y );
        for ( var p = 1; p < points.Length; p++ )
        {
            var point = viewport.ToScene( viewport.ToScreen( new Point2( points[p].X, points[p].Y ) ) );
            var steps = ( int ) Math.Clamp( Math.Ceiling( (point - previous).Length / Math.Max( 0.1, tolerance / 2 ) ), 1, 8192 );
            foreach ( var shape in scene.Shapes )
            {
                if ( targets.Contains( shape.Id ) || shape.Locked || blocked.Contains( shape.Group ) )
                {
                    continue;
                }

                for ( var step = 0; step <= steps; step++ )
                {
                    var sample = previous + (point - previous) * (( float ) step / steps);
                    if ( Kinds.WorldHitTest( shape, sample, tolerance, Context ) )
                    {
                        if ( shape.Group is { } group )
                        {
                            foreach ( var id in groups[group] )
                            {
                                targets.Add( id );
                            }
                        }
                        else
                        {
                            targets.Add( shape.Id );
                        }

                        break;
                    }
                }
            }

            previous = point;
        }

        return targets.Count == 0 ? scene : SceneEdits.Remove( scene, targets ).Value;
    }

    private static void VerifyPixelErase( (float X, float Y, float Dx, float Dy, float Width, float Rotation)[] specs, SweepPoint[] points,
        float eraserWidth, EraserShape brush )
    {
        var session = Session.Create( );
        var tools = ToolDefaults.WithProperty( session.Tools, Wayscriber.Domain.DrawingPropertyNames.Width,
            new PropertyValue.Number( eraserWidth ), Tool.Eraser )!;
        session = session with { Tools = tools };

        var builder = ImmutableArray.CreateBuilder<Shape>( specs.Length );
        foreach ( var spec in specs )
        {
            builder.Add( new StrokeShape
            {
                Id = ShapeId.New( ),
                Placement = new( new( spec.X, spec.Y ), spec.Rotation ),
                Style = new( new( 20, 20, 20 ), spec.Width, null, 1, LineCap.Round, LineJoin.Round ),
                Points = [new( 0, 0 ), new( spec.Dx * 0.5f, spec.Dy ), new( spec.Dx, 0 )]
            } );
        }

        var scene = session.Document.Active with { Shapes = builder.MoveToImmutable( ) };
        session = session with { Document = session.Document with { Scenes = [scene] } };
        var viewport = new Viewport( new( 800, 600 ) );
        var host = new PixelEraseStub( session, scene, viewport, brush );
        var erase = new PixelEraseSession( host, new( points[0].X, points[0].Y ) );
        for ( var index = 1; index < points.Length; index++ )
        {
            var screen = viewport.ToScreen( new Point2( points[index].X, points[index].Y ) );
            erase.Update( new PointerMoved( index, screen, PointerButtons.Left, Modifiers.None ) );
        }

        var actual = erase.Commit( )?.Value ?? scene;
        var expected = ReferencePixelErase( scene, points, viewport, eraserWidth / 2, brush );

        Assert.Equal( expected.Shapes.Length, actual.Shapes.Length );
        for ( var index = 0; index < expected.Shapes.Length; index++ )
        {
            var expectedStroke = Assert.IsType<StrokeShape>( expected.Shapes[index] );
            var actualStroke = Assert.IsType<StrokeShape>( actual.Shapes[index] );
            Assert.Equal( expectedStroke.Placement, actualStroke.Placement );
            Assert.Equal( expectedStroke.Points, actualStroke.Points );
        }
    }

    private static Scene ReferencePixelErase( Scene scene, SweepPoint[] points, Viewport viewport, float radius, EraserShape brush )
    {
        var pieces = ImmutableDictionary<ShapeId, ImmutableArray<Shape>>.Empty;
        var previous = new Point2( points[0].X, points[0].Y );
        for ( var p = 1; p < points.Length; p++ )
        {
            var point = viewport.ToScene( viewport.ToScreen( new Point2( points[p].X, points[p].Y ) ) );
            var sweep = new EraserSweep( previous, point, radius, brush );
            foreach ( var original in scene.Shapes )
            {
                if ( !pieces.TryGetValue( original.Id, out var current ) )
                {
                    if ( StrokeErasing.Cut( original, sweep ) is { } cut )
                    {
                        pieces = pieces.SetItem( original.Id, cut );
                    }

                    continue;
                }

                var next = ImmutableArray.CreateBuilder<Shape>( );
                var changed = false;
                foreach ( var piece in current )
                {
                    if ( StrokeErasing.Cut( piece, sweep ) is { } cut )
                    {
                        changed = true;
                        next.AddRange( cut );
                    }
                    else
                    {
                        next.Add( piece );
                    }
                }

                if ( changed )
                {
                    pieces = pieces.SetItem( original.Id, next.ToImmutable( ) );
                }
            }

            previous = point;
        }

        return pieces.IsEmpty ? scene : new StrokeEraseVisual( pieces ).Apply( scene ).Value;
    }

    private sealed class EraseStub( Scene scene, Viewport viewport, float hitTolerance ) : IEraseContext
    {
        public Scene Scene => scene;

        public Viewport Viewport => viewport;

        public ShapeKindRegistry Kinds => EraseClippingDifferentialTests.Kinds;

        public ShapeContext ShapeContext => Context;

        public float HitTolerance => hitTolerance;

        public void TakePreview( object owner, ScenePreview preview )
        {
        }

        public void ReleasePreview( object owner )
        {
        }
    }

    private sealed class PixelEraseStub( Session session, Scene scene, Viewport viewport, EraserShape brush ) : IPixelEraseContext
    {
        public Session Session => session;

        public Scene Scene => scene;

        public Viewport Viewport => viewport;

        public ShapeKindRegistry Kinds => EraseClippingDifferentialTests.Kinds;

        public ShapeContext ShapeContext => Context;

        public EraserShape EraserShape => brush;

        public void TakePreview( object owner, ScenePreview preview )
        {
        }

        public void ReleasePreview( object owner )
        {
        }
    }
}
