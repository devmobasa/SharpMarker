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
/// Differential tests comparing indexed <see cref="ConnectorPick.Hover"/> against <see cref="Connectors.TargetAt"/> across random
/// overlapping, rotated, thick-stroked targets and non-targets, query points, zooms and tolerances.
/// </summary>
public sealed class ConnectorPickDifferentialTests
{
    private static readonly ShapeKindRegistry Kinds = KindCatalog.Create( );

    private static readonly ShapeContext Context = new( new TestTextLayout( ), _ => null );

    private enum CandidateKind
    {
        Rectangle, Ellipse, Polygon, Text, Callout, Stamp, Image, Arrow, Stroke
    }

    private readonly record struct ShapeSpec(
        CandidateKind Kind, float X, float Y, float Width, float Height, float StrokeWidth, float Rotation );

    private readonly record struct QuerySpec( float X, float Y, float Zoom, float HitTolerance, bool Alt );

    [Fact]
    public void IndexedConnectorPickMatchesTargetAtAcrossRandomScenes( )
    {
        var shapeGen = Gen.Select(
            Gen.Enum<CandidateKind>( ),
            Gen.Float[-60, 260],
            Gen.Float[-60, 260],
            Gen.Float[10, 80],
            Gen.Float[10, 80],
            Gen.Float[1, 32],
            Gen.Float[-MathF.PI, MathF.PI],
            ( kind, x, y, w, h, stroke, rot ) => new ShapeSpec( kind, x, y, w, h, stroke, rot ) );

        var queryGen = Gen.Select(
            Gen.Float[-100, 320],
            Gen.Float[-100, 320],
            Gen.OneOf( Gen.Const( 0.5f ), Gen.Const( 1f ), Gen.Const( 2f ), Gen.Const( 4f ) ),
            Gen.OneOf( Gen.Const( 4f ), Gen.Const( 10f ), Gen.Const( 18f ) ),
            Gen.Bool,
            ( x, y, zoom, tol, alt ) => new QuerySpec( x, y, zoom, tol, alt ) );

        Gen
            .Select( shapeGen.Array[1, 48], queryGen.Array[4, 24], ( specs, queries ) => (specs, queries) )
            .Sample( sample => Verify( sample.specs, sample.queries ), iter: 120 );
    }

    [Fact]
    public void IndexedConnectorPickPreservesTopmostTieBreaking( )
    {
        var style = new Style( new( 20, 20, 20 ), 12, null, 1, LineCap.Round, LineJoin.Round );
        var bottom = new RectangleShape { Id = ShapeId.New( ), Placement = new( new( 100, 100 ), 0 ), Style = style, Size = new( 60, 60 ) };
        var top = new RectangleShape { Id = ShapeId.New( ), Placement = new( new( 100, 100 ), 0 ), Style = style, Size = new( 60, 60 ) };
        var filler = Enumerable
            .Range( 0, 40 )
            .Select( index => ( Shape ) new RectangleShape
            {
                Id = ShapeId.New( ),
                Placement = new( new( 1000 + index * 30, 1000 ), 0 ),
                Style = style,
                Size = new( 20, 20 )
            } );

        var scene = Scene.Create( "Ties" ) with { Shapes = [bottom, .. filler, top] };
        var app = new AttachmentStub( new Viewport( new( 800, 600 ) ), hitTolerance: 12 );
        var pick = new ConnectorPick( app, scene );

        // Inside both (distance == 0) and just outside both (equal positive distance): topmost wins.
        foreach ( var point in new Point2[] { new( 130, 130 ), new( 168, 130 ) } )
        {
            pick.Hover( point, Modifiers.None );
            Assert.Same( top, pick.Hovered );
            Assert.Same( Connectors.TargetAt( scene, point, null, Kinds, Context, 12 ), pick.Hovered );
        }
    }

    private static void Verify( ShapeSpec[] specs, QuerySpec[] queries )
    {
        var scene = BuildScene( specs );
        var app = new AttachmentStub( new Viewport( new( 800, 600 ) ), hitTolerance: 10 );
        var pick = new ConnectorPick( app, scene, indexThreshold: 0 );

        foreach ( var query in queries )
        {
            app.Viewport = new Viewport( new( 800, 600 ) ) with { Zoom = query.Zoom };
            app.HitTolerance = query.HitTolerance;
            var mods = query.Alt ? Modifiers.Alt : Modifiers.None;
            var point = new Point2( query.X, query.Y );
            var tolerance = query.HitTolerance / query.Zoom;

            pick.Hover( point, mods );
            var expected = query.Alt ? null : Connectors.TargetAt( scene, point, null, Kinds, Context, tolerance );

            Assert.Same( expected, pick.Hovered );
        }
    }

    private static Scene BuildScene( ShapeSpec[] specs )
    {
        var textStyle = Session.Create( ).Tools.Text;
        var builder = ImmutableArray.CreateBuilder<Shape>( specs.Length );
        foreach ( var spec in specs )
        {
            var style = new Style( new( 20, 20, 20 ), spec.StrokeWidth, null, 1, LineCap.Round, LineJoin.Round );
            Shape shape = spec.Kind switch
            {
                CandidateKind.Ellipse => new EllipseShape
                {
                    Id = ShapeId.New( ),
                    Placement = new( new( spec.X, spec.Y ), spec.Rotation ),
                    Style = style,
                    Size = new( spec.Width, spec.Height )
                },
                CandidateKind.Polygon => new PolygonShape
                {
                    Id = ShapeId.New( ),
                    Placement = new( new( spec.X, spec.Y ), spec.Rotation ),
                    Style = style,
                    Generator = new( PolygonGeneratorKind.Triangle, 3 ),
                    Vertices = [new( 0, spec.Height ), new( spec.Width / 2, 0 ), new( spec.Width, spec.Height )]
                },
                CandidateKind.Text => new TextShape
                {
                    Id = ShapeId.New( ),
                    Placement = new( new( spec.X, spec.Y ), spec.Rotation ),
                    Style = style,
                    Text = "Target",
                    TextStyle = textStyle
                },
                CandidateKind.Callout => new CalloutShape
                {
                    Id = ShapeId.New( ),
                    Placement = new( new( spec.X, spec.Y ), 0 ),
                    Style = style,
                    Radius = Math.Clamp( spec.Width / 2, CalloutLimits.MinimumRadius, CalloutLimits.MaximumRadius ),
                    Number = 1
                },
                CandidateKind.Stamp => new StampShape
                {
                    Id = ShapeId.New( ),
                    Placement = new( new( spec.X, spec.Y ), spec.Rotation ),
                    Style = style,
                    Size = Math.Clamp( spec.Width, StampLimits.MinimumSize, StampLimits.MaximumSize )
                },
                CandidateKind.Image => new ImageShape
                {
                    Id = ShapeId.New( ),
                    Placement = new( new( spec.X, spec.Y ), spec.Rotation ),
                    Style = style,
                    Asset = new( new string( 'b', 64 ) ),
                    Size = new( spec.Width, spec.Height )
                },
                CandidateKind.Arrow => new ArrowShape
                {
                    Id = ShapeId.New( ),
                    Placement = new( new( spec.X, spec.Y ), spec.Rotation ),
                    Style = style,
                    End = new( spec.Width, spec.Height )
                },
                CandidateKind.Stroke => new StrokeShape
                {
                    Id = ShapeId.New( ),
                    Placement = new( new( spec.X, spec.Y ), spec.Rotation ),
                    Style = style,
                    Points = [new( 0, 0 ), new( spec.Width, spec.Height )]
                },
                _ => new RectangleShape
                {
                    Id = ShapeId.New( ),
                    Placement = new( new( spec.X, spec.Y ), spec.Rotation ),
                    Style = style,
                    Size = new( spec.Width, spec.Height )
                }
            };

            builder.Add( shape );
        }

        return Scene.Create( "Connectors" ) with { Shapes = builder.MoveToImmutable( ) };
    }

    private sealed class AttachmentStub( Viewport viewport, float hitTolerance ) : IArrowAttachment
    {
        public bool ArrowsAttach => true;

        public ShapeKindRegistry Kinds => ConnectorPickDifferentialTests.Kinds;

        public ShapeContext ShapeContext => Context;

        public Viewport Viewport { get; set; } = viewport;

        public float HitTolerance { get; set; } = hitTolerance;
    }
}
