using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.TestSupport;

namespace SharpMarker.Domain.Tests;

public sealed class ConnectorPickingTests
{
    private static readonly ShapeKindRegistry Kinds = KindCatalog.Create( );

    private static readonly ShapeContext Context = new( new TestTextLayout( ), _ => null );

    private static readonly Style Ink = ToolSettings.Create( ).StyleFor( Tool.Rectangle ) with { Width = 6 };

    private const float HitTolerance = 6;

    private const float WidePenWidth = 21;

    private const int DistantPolygonCount = 10_000;

    private const int PolygonVertexCount = 100;

    [Theory]
    [InlineData( 0 )]
    [InlineData( MathF.PI / 4 )]
    public void DistantPolygonsNeverReachExactHitTestingButAcceptedRectangleCornersDo( float rotation )
    {
        var counts = new CountingKinds( );
        var polygons = DistantPolygons( );
        var scene = Scene.Create( "Page" ) with { Shapes = [.. polygons] };

        Assert.Null( Connectors.TargetAt( scene, default, null, counts.Registry, Context, HitTolerance ) );
        Assert.Equal( 0, counts.HitTests );

        var near = Box( 100 ) with { Placement = new( new( 100, 100 ), rotation ) };
        var local = new Rect2( 0, 0, 100, 20 );
        var toWorld = near.Placement.Transform( local );
        var corner = toWorld.Transform( new Point2( -8, -8 ) );
        var withNear = scene with { Shapes = scene.Shapes.Insert( 0, near ) };

        counts.Reset( );

        Assert.Same( near, Connectors.TargetAt( withNear, corner, null, counts.Registry, Context, HitTolerance ) );
        Assert.Equal( 1, counts.HitTests );
    }

    [Theory]
    [InlineData( false, 0 )]
    [InlineData( true, 0 )]
    [InlineData( false, MathF.PI / 4 )]
    [InlineData( true, MathF.PI / 4 )]
    public void TextAndImageMarginsUseOnlyTheSelectionToleranceDespiteAWidePen( bool image, float rotation )
    {
        var shape = UnstrokedTarget( image, rotation );
        var scene = Scene.Create( "Page" ) with { Shapes = [shape] };
        var local = new Rect2( 0, 0, 100, 20 );
        var toWorld = shape.Placement.Transform( local );

        Assert.Null( Pick( scene, toWorld.Transform( new Point2( 107, 10 ) ) ) );
        Assert.Same( shape, Pick( scene, toWorld.Transform( new Point2( 105, 10 ) ) ) );
        Assert.Same( shape, Pick( scene, toWorld.Transform( new Point2( 105, -5 ) ) ) );
    }

    [Fact]
    public void ACalloutsSelectionMarginIncludesItsStrokeAndFollowsTheCircularOutline( )
    {
        var callout = new CalloutShape
        {
            Id = ShapeId.New( ),
            Placement = default,
            Style = Ink with { Width = WidePenWidth },
            Radius = 18,
            Number = 1
        };

        var scene = Scene.Create( "Page" ) with { Shapes = [callout] };

        Assert.Null( Pick( scene, new( 29, 24 ) ) );
        Assert.Null( Pick( scene, new( 34.6f, 0 ) ) );
        Assert.Same( callout, Pick( scene, new( 34.5f, 0 ) ) );
        Assert.Same( callout, Pick( scene, new( 22, 0 ) ) );
    }

    [Theory]
    [InlineData( 0, 21 )]
    [InlineData( 6, 27 )]
    public void CalloutRingAndClickMarginAttachButPointsBeyondDoNot( float tolerance, float edge )
    {
        var callout = new CalloutShape
        {
            Id = ShapeId.New( ),
            Placement = default,
            Style = Ink,
            Radius = 18,
            Number = 1
        };

        var scene = Scene.Create( "" ) with { Shapes = [callout] };

        Assert.Null( Pick( scene, new( edge + 0.1f, 0 ), tolerance ) );
        Assert.Same( callout, Pick( scene, new( 21, 0 ), tolerance ) );
        Assert.Same( callout, Pick( scene, new( edge, 0 ), tolerance ) );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void InsideWinsOverMarginRegardlessOfLayer( bool marginOnTop )
    {
        var inside = Box( 0 );
        var margin = Box( 105 );
        var scene = Scene.Create( "" ) with { Shapes = marginOnTop ? [inside, margin] : [margin, inside] };

        Assert.Same( inside, Pick( scene, new( 99, 10 ) ) );
        Assert.Same( margin, Pick( scene with { Shapes = [margin] }, new( 99, 10 ) ) );

        var upper = inside with { Id = ShapeId.New( ) };
        Assert.Same( upper, Pick( scene with { Shapes = [inside, margin, upper] }, new( 99, 10 ) ) );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void NearestMarginWinsThenTopmostAndExcludedTargetsAreIgnored( bool nearestOnTop )
    {
        var left = Box( 0 );
        var right = Box( 110 );
        var scene = Scene.Create( "" ) with { Shapes = nearestOnTop ? [left, right] : [right, left] };

        Assert.Same( right, Pick( scene, new( 106, 10 ) ) );
        Assert.Same( scene.Shapes[^1], Pick( scene, new( 105, 10 ) ) );
        Assert.Same( left, Connectors.TargetAt( scene, new( 106, 10 ), right.Id, Kinds, Context, HitTolerance ) );
    }

    [Fact]
    public void RotatedMarginsUseSelectionHitTestingInTheShapesOwnFrame( )
    {
        var box = Box( 100 ) with { Placement = new( new( 100, 100 ), MathF.PI / 4 ) };
        var scene = Scene.Create( "" ) with { Shapes = [box] };
        var local = new Rect2( 0, 0, 100, 20 );
        var toWorld = box.Placement.Transform( local );

        Assert.Null( Pick( scene, toWorld.Transform( new Point2( 50, -10 ) ) ) );
        Assert.Null( Pick( scene, toWorld.Transform( new Point2( -10, -10 ) ) ) );
        Assert.Same( box, Pick( scene, toWorld.Transform( new Point2( -7, -7 ) ) ) );
        Assert.Same( box, Pick( scene, toWorld.Transform( new Point2( 50, -8 ) ) ) );
        Assert.Same( box, Pick( scene, toWorld.Transform( new Point2( -6, -6 ) ) ) );
    }

    private static Shape? Pick( Scene scene, Point2 point, float tolerance = HitTolerance ) =>
        Connectors.TargetAt( scene, point, null, Kinds, Context, tolerance );

    private static IEnumerable<PolygonShape> DistantPolygons( )
    {
        var vertices = Enumerable
            .Range( 0, PolygonVertexCount )
            .Select( index => new Point2( MathF.Cos( index * MathF.Tau / PolygonVertexCount ), MathF.Sin( index * MathF.Tau / PolygonVertexCount ) ) )
            .ToImmutableArray( );

        return Enumerable
            .Range( 0, DistantPolygonCount )
            .Select( index => new PolygonShape
            {
                Id = ShapeId.New( ),
                Placement = new( new( 1000 + index * 20, 1000 ), 0 ),
                Style = Ink,
                Vertices = vertices
            } );
    }

    private static Shape UnstrokedTarget( bool image, float rotation )
    {
        var placement = new Placement( new( 100, 100 ), rotation );
        var style = Ink with { Width = WidePenWidth };
        if ( image )
        {
            return new ImageShape
            {
                Id = ShapeId.New( ),
                Placement = placement,
                Style = style,
                Size = new( 100, 20 )
            };
        }

        return new TextShape
        {
            Id = ShapeId.New( ),
            Placement = placement,
            Style = style,
            Text = "0123456789",
            TextStyle = new( "Sans", 20 )
        };
    }

    private static RectangleShape Box( float x ) => new( )
    {
        Id = ShapeId.New( ),
        Placement = new( new( x, 0 ), 0 ),
        Style = Ink,
        Size = new( 100, 20 )
    };
}
