using System.Collections.Immutable;
using CsCheck;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;

namespace SharpMarker.Domain.Tests;

public sealed class ShapeEditingGeometryTests
{
    private static readonly ShapeKindRegistry Kinds = KindCatalog.Create( );

    private static readonly Style S = new( new Rgba( 255, 0, 0 ), 2, null, 1, LineCap.Round, LineJoin.Round );

    private sealed class FixedText : ITextLayoutEngine
    {
        public TextLayout Layout( string text, TextStyle style, float? wrapWidth, string? language = null ) =>
            new( new Size2( text.Length * style.Size / 2, style.Size ), ImmutableArray<TextLine>.Empty );
    }

    private static readonly ShapeContext Ctx = new( new FixedText( ), _ => null );

    private static Point2 World( Shape shape, Point2 local ) => shape
        .Placement.Transform( Kinds
            .For( shape )
            .LocalBounds( shape, Ctx ) )
        .Transform( local );

    private static void Near( Point2 expected, Point2 actual, float tol = 1e-3f )
    {
        Assert.True( MathF.Abs( expected.X - actual.X ) <= tol && MathF.Abs( expected.Y - actual.Y ) <= tol, $"expected {expected} got {actual}" );
    }

    [Fact]
    public void P1_KeepAspectTopLeftHandleKeepsOppositeAnchor( )
    {
        var r = new RectangleShape
        {
            Id = ShapeId.New( ),
            Placement = new( new Point2( 0, 0 ), 0 ),
            Style = S,
            Size = new( 10, 10 )
        };

        var from = new Rect2( 0, 0, 10, 10 );
        var to = new Rect2( -10, -30, 10, 10 ); // dragged top-left handle; anchor is (10,10)
        var resized = Kinds
            .For( r )
            .Resize( r, from, to, new ResizeOptions( ResizeAnchor.BottomRight, KeepAspect: true ), Ctx );

        var wb = Kinds.WorldBounds( resized, Ctx );
        Near( new Point2( 10, 10 ), new Point2( wb.Right, wb.Bottom ) );
    }

    [Fact]
    public void P2_TextResizeAtFontClampKeepsAnchor( )
    {
        var t = new TextShape
        {
            Id = ShapeId.New( ),
            Placement = default,
            Style = S,
            Text = "ab",
            TextStyle = new( "Sans", 100 )
        };

        var kind = Kinds.For( t );
        var from = kind.LocalBounds( t, Ctx ); // 100x100
        var resized = kind.Resize( t, from, new Rect2( 0, 0, 300, 300 ), new ResizeOptions( ResizeAnchor.TopLeft, true ), Ctx );
        var wb = Kinds.WorldBounds( resized, Ctx );
        Near( new Point2( 0, 0 ), new Point2( wb.Left, wb.Top ) );
    }

    [Fact]
    public void P3_SetTextOnRotatedTextKeepsStart( )
    {
        var t = new TextShape
        {
            Id = ShapeId.New( ),
            Placement = new( new Point2( 100, 100 ), MathF.PI / 2 ),
            Style = S,
            Text = "ab",
            TextStyle = new( "Sans", 10 )
        };

        var scene = Scene.Create( "s" ) with { Shapes = [t] };
        var edited = SceneEdits
            .SetText( scene, t.Id, "abcdef", Kinds, Ctx )
            .Value.Shapes[0];

        Near( World( t, new Point2( 0, 0 ) ), World( edited, new Point2( 0, 0 ) ) );
    }

    [Fact]
    public void P4_RotatedPolygonVertexMoveKeepsOtherVertices( )
    {
        var p = new PolygonShape
        {
            Id = ShapeId.New( ),
            Placement = new( new Point2( 50, 50 ), MathF.PI / 2 ),
            Style = S,
            Vertices = [new( 0, 0 ), new( 10, 0 ), new( 5, 10 )]
        };

        var moved = Kinds
            .For( p )
            .MoveHandle( p, new( "vertex:2" ), new Point2( 5, 30 ), default, Ctx );

        Near( World( p, new Point2( 0, 0 ) ), World( moved, new Point2( 0, 0 ) ) );
    }

    [Fact]
    public void P5_RotatedArrowHeadLengthKeepsEndpoints( )
    {
        var a = new ArrowShape
        {
            Id = ShapeId.New( ),
            Placement = new( new Point2( 50, 50 ), 0.8f ),
            Style = S,
            Start = new( 0, 0 ),
            End = new( 40, 0 ),
            HeadLength = 4
        };

        var changed = ( ArrowShape ) Kinds
            .For( a )
            .SetProperty( a, new( "headLength" ), new PropertyValue.Number( 60 ), Ctx );

        Near( World( a, a.Start ), World( changed, changed.Start ) );
    }

    [Fact]
    public void P6_CalloutResizeStaysWithinSchema( )
    {
        var c = new CalloutShape
        {
            Id = ShapeId.New( ),
            Placement = default,
            Style = S,
            Number = 1,
            Radius = 18
        };

        var resized = Kinds
            .For( c )
            .Resize( c, new Rect2( -18, -18, 18, 18 ), new Rect2( 0, 0, 1200, 1200 ), new ResizeOptions( ResizeAnchor.TopLeft ), Ctx );

        var session = Session.Create( );
        var doc = session.Document with { Scenes = [session.Document.Scenes[0] with { Shapes = [resized], NextCallout = 2 }] };
        var errs = DocumentValidator.Validate( doc, Kinds );
        Assert.True( errs.IsEmpty, string.Join( ",", errs.Select( e => e.Code ) ) + " radius=" + (( CalloutShape ) resized).Radius );
    }

    [Fact]
    public void P13_ZeroWidthResizeOfImageAndWrappedTextStaysValid( )
    {
        var asset = new AssetId( new string( 'a', 64 ) );
        var style = DocumentContractTests.Box( ).Style;

        var img = new ImageShape
        {
            Id = ShapeId.New( ),
            Placement = default,
            Style = style,
            Asset = asset,
            Size = new( 10, 10 )
        };

        var txt = new TextShape
        {
            Id = ShapeId.New( ),
            Placement = default,
            Style = style,
            Text = "ab",
            TextStyle = new( "Sans", 10 ),
            WrapWidth = 10
        };

        var img2 = Kinds
            .For( img )
            .Resize( img, new Rect2( 0, 0, 10, 10 ), new Rect2( 0, 0, 0, 10 ), new ResizeOptions( ResizeAnchor.TopLeft ), Ctx );

        var txt2 = Kinds
            .For( txt )
            .Resize( txt, new Rect2( 0, 0, 10, 10 ), new Rect2( 0, 0, 0, 10 ), new ResizeOptions( ResizeAnchor.TopLeft ), Ctx );

        var session = Session.Create( );
        var doc = session.Document with
        {
            Scenes = [session.Document.Scenes[0] with { Shapes = [img2, txt2] }],
            Assets = session.Document.Assets.Add( asset, new( asset, "image/png", 10, 10, 1 ) )
        };

        var errs = DocumentValidator.Validate( doc, Kinds );
        Assert.True( errs.IsEmpty, string.Join( ",", errs.Select( e => e.Code + ":" + (e.Shape == img.Id ? "image" : "text") ) ) );
    }
}
