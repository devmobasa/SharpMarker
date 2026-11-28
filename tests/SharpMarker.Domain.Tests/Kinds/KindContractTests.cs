using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;

namespace SharpMarker.Domain.Tests;

public sealed class KindContractTests
{
    private static readonly Style Style = new( new Rgba( 255, 0, 0 ), 2, null, 1, LineCap.Round, LineJoin.Round );

    private static readonly ShapeContext Context = new( new FixedText( ), _ => null );

    public static IEnumerable<object[]> Cases( )
    {
        var id = ShapeId.New( );
        var placement = new Placement( new Point2( 20, 30 ), 0 );

        yield return
        [
            new StrokeShape
            {
                Id = id,
                Placement = placement,
                Style = Style,
                Points = [new( 0, 0 ), new( 10, 0 )]
            },
            new Point2( 5, 0 ), new Rect2( 0, 0, 10, 0 )
        ];

        yield return
        [
            new LineShape
            {
                Id = id,
                Placement = placement,
                Style = Style,
                Start = new( 0, 0 ),
                End = new( 10, 0 )
            },
            new Point2( 5, 0 ), new Rect2( 0, 0, 10, 0 )
        ];

        // The 2 px minimum grows to 3 × width = 6, then the 30% cap leaves 3: half-base 3 × sin 30° = 1.5.
        yield return
        [
            new ArrowShape
            {
                Id = id,
                Placement = placement,
                Style = Style,
                Start = new( 0, 0 ),
                End = new( 10, 0 ),
                HeadLength = 2,
                HeadAngle = 30
            },
            new Point2( 5, 0 ), new Rect2( 0, -1.5f, 10, 1.5f )
        ];

        yield return
        [
            new RectangleShape
            {
                Id = id,
                Placement = placement,
                Style = Style,
                Size = new( 10, 10 )
            },
            new Point2( 5, 5 ),
            new Rect2( 0, 0, 10, 10 )
        ];

        yield return
        [
            new EllipseShape
            {
                Id = id,
                Placement = placement,
                Style = Style,
                Size = new( 10, 10 )
            },
            new Point2( 5, 5 ),
            new Rect2( 0, 0, 10, 10 )
        ];

        yield return
        [
            new PolygonShape
            {
                Id = id,
                Placement = placement,
                Style = Style with { Fill = Style.Stroke },
                Vertices = [new( 0, 0 ), new( 10, 0 ), new( 5, 10 )]
            },
            new Point2( 5, 5 ), new Rect2( 0, 0, 10, 10 )
        ];

        yield return
        [
            new CalloutShape
            {
                Id = id,
                Placement = placement,
                Style = Style,
                Number = 1,
                Radius = 5
            },
            new Point2( 0, 0 ),
            new Rect2( -5, -5, 5, 5 )
        ];

        yield return
        [
            new TextShape
            {
                Id = id,
                Placement = placement,
                Style = Style,
                Text = "ab",
                TextStyle = new( "Sans", 10 )
            },
            new Point2( 5, 5 ), new Rect2( 0, 0, 10, 10 )
        ];

        yield return
        [
            new ImageShape
            {
                Id = id,
                Placement = placement,
                Style = Style,
                Asset = new( new string( 'a', 64 ) ),
                Size = new( 10, 10 )
            },
            new Point2( 5, 5 ), new Rect2( 0, 0, 10, 10 )
        ];

        yield return
        [
            new RedactionShape
            {
                Id = id,
                Placement = placement,
                Style = Style,
                Area = new( RedactionAreaKind.Rectangle, new( 10, 10 ) )
            },
            new Point2( 5, 5 ), new Rect2( 0, 0, 10, 10 )
        ];
    }

    [Theory]
    [MemberData( nameof( Cases ) )]
    public void EveryKindHasGeometricBoundsLocalAndRotatedHitTestsAndStyleProperties( Shape shape, Point2 inside, Rect2 expected )
    {
        var registry = KindCatalog.Create( );
        var kind = registry.For( shape );
        var bounds = kind.LocalBounds( shape, Context );
        Assert.InRange( MathF.Abs( bounds.Left - expected.Left ), 0, 0.0001f );
        Assert.InRange( MathF.Abs( bounds.Top - expected.Top ), 0, 0.0001f );
        Assert.InRange( MathF.Abs( bounds.Right - expected.Right ), 0, 0.0001f );
        Assert.InRange( MathF.Abs( bounds.Bottom - expected.Bottom ), 0, 0.0001f );
        Assert.True( kind.HitTest( shape, inside, 0, Context ) );

        // An arrowhead is wider than its shaft, so the top of an arrow's bounds is a base corner of its head.
        var top = shape is ArrowShape arrow
            ? ArrowKind
                .Vertices( arrow )
                .MinBy( vertex => vertex.Y )
            : new Point2( bounds.Center.X, bounds.Top );

        Assert.Equal( bounds.Top, top.Y );
        Assert.True( kind.HitTest( shape, top, 0.001f, Context ) );
        Assert.False( kind.HitTest( shape, new Point2( 100, 100 ), 0, Context ) );
        var rotated = shape with { Placement = shape.Placement with { Rotation = MathF.PI / 2 } };
        var point = rotated
            .Placement.Transform( bounds )
            .Transform( inside );

        Assert.True( registry.WorldHitTest( rotated, point, 0, Context ) );
        var fields = kind.Properties( shape ).Fields;

        var opacity = new PropertyId( "opacity" );
        if ( fields.Any( field => field.Id == opacity ) )
        {
            var changed = kind.SetProperty( shape, opacity, new PropertyValue.Number( 0.5f ), Context );
            Assert.Equal( 0.5f, changed.Style.Opacity );
            Assert.Equal( 1, shape.Style.Opacity );
        }

        Assert.Throws<ArgumentException>( ( ) => kind.SetProperty( shape, new( "unrecognized" ), new PropertyValue.Number( 2 ), Context ) );
    }

    [Theory]
    [MemberData( nameof( Cases ) )]
    public void RotationPropertyPreservesTheCenterForEveryRotatableKind( Shape shape, Point2 inside, Rect2 expected )
    {
        var registry = KindCatalog.Create( );
        var kind = registry.For( shape );
        Assert.Equal( expected, kind.LocalBounds( shape, Context ) );
        var property = kind
            .Properties( shape )
            .Fields.FirstOrDefault( field => field.Id.Value == "rotation" );

        if ( shape is CalloutShape )
        {
            Assert.Null( property );

            return;
        }

        Assert.NotNull( property );
        var center = registry.WorldBounds( shape, Context ).Center;

        var turned = kind.SetProperty( shape, new( "rotation" ), new PropertyValue.Number( 37 ), Context );
        Assert.InRange( MathF.Abs( turned.Placement.Rotation - 37 * MathF.PI / 180 ), 0, 0.0001f );
        Assert.InRange( (registry.WorldBounds( turned, Context )
                             .Center -
                         center).Length, 0, 0.001f );

        var point = turned
            .Placement.Transform( kind.LocalBounds( turned, Context ) )
            .Transform( inside );

        Assert.True( registry.WorldHitTest( turned, point, 0, Context ) );
    }

    [Theory]
    [InlineData( "rectangle" )]
    [InlineData( "ellipse" )]
    [InlineData( "image" )]
    public void RotatedMarqueeUsesTheShapeInteriorInsteadOfItsWorldBox( string type )
    {
        Shape shape = type switch
        {
            "rectangle" => new RectangleShape
            {
                Id = ShapeId.New( ),
                Placement = default,
                Style = Style,
                Size = new( 100, 50 )
            },
            "ellipse" => new EllipseShape
            {
                Id = ShapeId.New( ),
                Placement = default,
                Style = Style,
                Size = new( 100, 50 )
            },
            _ => new ImageShape
            {
                Id = ShapeId.New( ),
                Placement = default,
                Style = Style,
                Size = new( 100, 50 ),
                Asset = new( new string( 'a', 64 ) )
            }
        };

        shape = shape with { Placement = new( new( 100, 100 ), 0.7f ) };
        var registry = KindCatalog.Create( );
        var box = registry.WorldBounds( shape, Context );
        Assert.False( registry.WorldIntersects( shape, new( box.Left - 1, box.Top - 1, box.Left + 2, box.Top + 2 ), Context ) );
        Assert.True( registry.WorldIntersects( shape, Rect2
            .FromPoints( box.Center, box.Center )
            .Inflate( 2 ), Context ) );

        Assert.True( registry.WorldIntersects( shape, box.Inflate( 1 ), Context ) );
    }

    [Theory]
    [MemberData( nameof( ResizeCases ) )]
    public void ResizeAtEachCornerAndSidePreservesIdentityAndStrokeWidth( Shape shape, Rect2 expected )
    {
        shape = shape with { Placement = shape.Placement with { Rotation = 0.7f } };
        var kind = KindCatalog
            .Create( )
            .For( shape );

        foreach ( var (x, y) in new[] { (-5f, -5f), (0f, -5f), (5f, -5f), (5f, 0f), (5f, 5f), (0f, 5f), (-5f, 5f), (-5f, 0f) } )
        {
            var target = new Rect2( expected.Left + x, expected.Top + y, expected.Right + x + 20, expected.Bottom + y + 20 );
            var resized = kind.Resize( shape, expected, target, new ResizeOptions( FixedAnchor: ResizeAnchor.Center ), Context );
            Assert.Equal( shape.Id, resized.Id );
            Assert.Equal( shape.Style.Width, resized.Style.Width );
            var bounds = kind.LocalBounds( resized, Context );
            Assert.True( float.IsFinite( bounds.Width ) && float.IsFinite( bounds.Height ) );
            Assert.InRange( MathF.Abs( bounds.Width - target.Width ), 0, 0.001f );
            var world = KindCatalog
                .Create( )
                .WorldBounds( resized, Context );

            var targetCenter = shape
                .Placement.Transform( expected )
                .Transform( target.Center );

            Assert.InRange( MathF.Abs( world.Center.X - targetCenter.X ), 0, 0.001f );
            Assert.InRange( MathF.Abs( world.Center.Y - targetCenter.Y ), 0, 0.001f );
        }
    }

    public static IEnumerable<object[]> ResizeCases( ) => Cases( )
        .Select( values => new[] { values[0], values[2] } );

    [Fact]
    public void TextResizePreservesOppositeHandleAtMeasuredFontSize( )
    {
        var shape = new TextShape
        {
            Id = ShapeId.New( ),
            Placement = default,
            Style = Style,
            Text = "abcdef",
            TextStyle = new( "Sans", 10 )
        };

        var registry = KindCatalog.Create( );
        var kind = registry.For( shape );
        var resized = kind.Resize( shape, kind.LocalBounds( shape, Context ), new Rect2( 0, 0, 100, 30 ), new ResizeOptions( ResizeAnchor.TopLeft ), Context );
        Assert.Equal( new Point2( 0, 0 ), new Point2( registry.WorldBounds( resized, Context )
            .Left, registry.WorldBounds( resized, Context )
            .Top ) );
    }

    [Fact]
    public void ZeroLengthSegmentsAndSinglePointInkAreSelectableWithinStrokeTolerance( )
    {
        var shape = new StrokeShape
        {
            Id = ShapeId.New( ),
            Placement = default,
            Style = Style,
            Points = [new( 10, 10 )]
        };

        var kind = KindCatalog
            .Create( )
            .For( shape );

        Assert.True( kind.HitTest( shape, new Point2( 10.9f, 10 ), 0, Context ) );
        Assert.False( kind.HitTest( shape, new Point2( 11.1f, 10 ), 0, Context ) );
        var arrow = new ArrowShape { Id = ShapeId.New( ), Placement = default, Style = Style };
        var arrowKind = KindCatalog
            .Create( )
            .For( arrow );

        Assert.Equal( default, arrowKind.LocalBounds( arrow, Context ) );
        Assert.False( arrowKind.HitTest( arrow, new Point2( -10, 0 ), 0, Context ) );
    }

    private sealed class FixedText : ITextLayoutEngine
    {
        public TextLayout Layout( string text, TextStyle style, float? wrapWidth, string? language = null ) =>
            new( new Size2( text.Length * style.Size / 2, style.Size ), ImmutableArray<TextLine>.Empty );
    }

    [Fact]
    public void SpecificPropertiesAndVertexHandlesChangeGeometryThroughTheirKind( )
    {
        var samples = Cases( )
            .Select( sample => ( Shape ) sample[0] )
            .ToArray( );

        var registry = KindCatalog.Create( );
        var callout = samples
            .OfType<CalloutShape>( )
            .Single( );

        var changed = registry
            .For( callout )
            .SetProperty( callout, new( "radius" ), new PropertyValue.Number( 12 ), Context );

        Assert.Equal( 24, registry
            .For( changed )
            .LocalBounds( changed, Context )
            .Width );

        Assert.Equal( new PropertyValue.Number( 12 ), registry
            .For( changed )
            .Properties( changed )
            .Fields.Single( field => field.Id.Value == "radius" )
            .Value );

        var arrow = samples
            .OfType<ArrowShape>( )
            .Single( );

        changed = registry
            .For( arrow )
            .SetProperty( arrow, new( "headLength" ), new PropertyValue.Number( 12 ), Context );

        Assert.InRange( registry
            .For( changed )
            .LocalBounds( changed, Context )
            .Height, 2.999f, 3.001f );

        var text = samples
            .OfType<TextShape>( )
            .Single( );

        changed = registry
            .For( text )
            .SetProperty( text, new( "fontSize" ), new PropertyValue.Number( 24 ), Context );

        Assert.Equal( 24, registry
            .For( changed )
            .LocalBounds( changed, Context )
            .Height );

        var polygon = samples
            .OfType<PolygonShape>( )
            .Single( );

        changed = registry
            .For( polygon )
            .MoveHandle( polygon, new( "vertex:2" ), new Point2( 5, 20 ), new HandleOptions( ), Context );

        Assert.Equal( 20, registry
            .For( changed )
            .LocalBounds( changed, Context )
            .Bottom );

        Assert.Equal( 10, registry
            .For( polygon )
            .LocalBounds( polygon, Context )
            .Bottom );

        Assert.Same( callout, registry
            .For( callout )
            .SetProperty( callout, new( "radius" ), new PropertyValue.Number( float.NaN ), Context ) );
    }
}
