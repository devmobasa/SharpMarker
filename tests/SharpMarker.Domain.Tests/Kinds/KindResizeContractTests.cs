using System.Collections.Immutable;
using CsCheck;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.TestSupport;

namespace SharpMarker.Domain.Tests;

public sealed class KindResizeContractTests
{
    private static readonly ShapeKindRegistry Kinds = KindCatalog.Create( );

    private static readonly ShapeContext Context = new( new TextMeasure( ), _ => null );

    private sealed class TextMeasure : ITextLayoutEngine
    {
        public TextLayout Layout( string text, TextStyle style, float? wrapWidth, string? language = null ) =>
            new( new( text.Length * style.Size / 2, style.Size ), [] );
    }

    private static Point2 Anchor( Rect2 bounds, int handle ) => handle switch
    {
        0 => new( bounds.Left, bounds.Top ),
        1 => new( bounds.Right, bounds.Top ),
        2 => new( bounds.Right, bounds.Bottom ),
        3 => new( bounds.Left, bounds.Bottom ),
        4 => new( bounds.Center.X, bounds.Top ),
        5 => new( bounds.Right, bounds.Center.Y ),
        6 => new( bounds.Center.X, bounds.Bottom ),
        _ => new( bounds.Left, bounds.Center.Y )
    };

    [Fact]
    public void RandomRotationsAndAllHandlesKeepTheirOppositeAnchorWithAndWithoutAspect( )
    {
        Gen
            .Select( Gen.Int[-300, 300], Gen.Int[1, 300], Gen.Int[1, 300], Gen.Int[0, 7], Gen.Int[0, 1] )
            .Sample( sample =>
            {
                var (angle, width, height, handle, keepAspect) = sample;
                foreach ( var original in KindContractTests
                             .Cases( )
                             .Select( item => ( Shape ) item[0] ) )
                {
                    var shape = original with { Placement = new( new( 123, -48 ), angle / 100f ) };
                    var kind = Kinds.For( shape );
                    var before = kind.LocalBounds( shape, Context );
                    var fixedLocal = Anchor( before, handle );
                    var fixedWorld = shape
                        .Placement.Transform( before )
                        .Transform( fixedLocal );

                    var unit = Anchor( new( 0, 0, 1, 1 ), handle );
                    var left = fixedLocal.X - width * unit.X;
                    var top = fixedLocal.Y - height * unit.Y;
                    var resized = kind.Resize( shape, before, new( left, top, left + width, top + height ), new( ( ResizeAnchor ) handle, keepAspect != 0 ),
                        Context );

                    var after = kind.LocalBounds( resized, Context );
                    var requestedWidth = ( float ) width;
                    var requestedHeight = ( float ) height;
                    if ( keepAspect != 0 && before is { Width: > 0, Height: > 0 } )
                    {
                        var scale = Math.Min( width / ( double ) before.Width, height / ( double ) before.Height );
                        requestedWidth = ( float ) (before.Width * scale);
                        requestedHeight = ( float ) (before.Height * scale);
                    }

                    if ( shape is RectangleShape or EllipseShape or ImageShape or PolygonShape or RedactionShape )
                    {
                        Assert.InRange( MathF.Abs( requestedWidth - after.Width ), 0, 0.001f );
                        Assert.InRange( MathF.Abs( requestedHeight - after.Height ), 0, 0.001f );
                    }
                    else if ( shape is CalloutShape )
                    {
                        var diameter = Math.Clamp( Math.Max( requestedWidth, requestedHeight ), 4, 1000 );
                        Assert.InRange( MathF.Abs( diameter - after.Width ), 0, 0.001f );
                        Assert.InRange( MathF.Abs( diameter - after.Height ), 0, 0.001f );
                    }
                    else if ( shape is TextShape text )
                    {
                        var font = Math.Clamp( text.TextStyle.Size * requestedHeight / before.Height, 8, 200 );
                        Assert.InRange( MathF.Abs( font - after.Height ), 0, 0.001f );
                        Assert.InRange( MathF.Abs( font * text.Text.Length / 2 - after.Width ), 0, 0.001f );
                    }
                    else if ( resized is ArrowShape arrow )
                    {
                        Assert.InRange( MathF.Abs( requestedWidth - (arrow.End.X - arrow.Start.X) ), 0, 0.001f );
                        Assert.Equal( (( ArrowShape ) shape).HeadLength, arrow.HeadLength );
                    }
                    else
                    {
                        Assert.InRange( MathF.Abs( requestedWidth - after.Width ), 0, 0.001f );
                    }

                    var actual = resized
                        .Placement.Transform( after )
                        .Transform( Anchor( after, handle ) );

                    Assert.InRange( MathF.Abs( fixedWorld.X - actual.X ), 0, 0.001f );
                    Assert.InRange( MathF.Abs( fixedWorld.Y - actual.Y ), 0, 0.001f );
                }
            }, iter: 2000 );
    }

    [Fact]
    public void EveryKindResizeAndSupportedPropertyAndHandleProducesValidGeometry( )
    {
        var shapes = KindContractTests
            .Cases( )
            .Select( sample => ( Shape ) sample[0] )
            .ToArray( );

        Gen
            .Select( Gen.Int[0, 1200], Gen.Int[0, 1200], Gen.Int[-300, 300] )
            .Sample( sample =>
            {
                foreach ( var original in shapes )
                {
                    var shape = original with { Placement = new( new( 15, 28 ), sample.Item3 / 100f ) };
                    var kind = Kinds.For( shape );
                    Validate( kind.Resize( shape, kind.LocalBounds( shape, Context ), new( -12, 4, sample.Item1 - 12, sample.Item2 + 4 ),
                        new( ResizeAnchor.TopLeft ), Context ) );

                    foreach ( var field in kind.Properties( shape )
                                 .Fields )
                    {
                        var value = field.Value is PropertyValue.Number number ? new PropertyValue.Number( field.Maximum ?? number.Value ) : field.Value;
                        Validate( kind.SetProperty( shape, field.Id, value, Context ) );
                    }

                    foreach ( var handle in kind.Handles( shape, Context ) )
                    {
                        Validate( kind.MoveHandle( shape, handle.Id, new( sample.Item1, sample.Item2 ), default, Context ) );
                    }
                }
            }, iter: 200 );
    }

    private static void Validate( Shape shape )
    {
        var asset = new AssetId( new string( 'a', 64 ) );
        var scene = Scene.Create( "Scene" ) with { Shapes = [shape], NextCallout = 2 };
        var assets = ImmutableDictionary<AssetId, AssetInfo>.Empty.Add( asset, new( asset, "image/png", 10, 10, 4 ) );
        Assert.Empty( DocumentValidator.ValidatePage( scene, assets, Kinds ) );
    }

    private static readonly Style S = new( new Rgba( 255, 0, 0 ), 2, null, 1, LineCap.Round, LineJoin.Round );

    private sealed class BaselineText : ITextLayoutEngine
    {
        public TextLayout Layout( string text, TextStyle style, float? wrapWidth, string? language = null ) =>
            new( new Size2( text.Length * style.Size / 2, style.Size ), [new TextLine( text, 0, style.Size * 0.8f, [] )] );
    }

    private static readonly ShapeContext Ctx = new( new BaselineText( ), _ => null );

    private static Point2 World( Shape shape, Point2 local ) => shape
        .Placement.Transform( Kinds
            .For( shape )
            .LocalBounds( shape, Ctx ) )
        .Transform( local );

    private static void Near( Point2 e, Point2 a ) =>
        Assert.True( MathF.Abs( e.X - a.X ) <= 1e-3f && MathF.Abs( e.Y - a.Y ) <= 1e-3f, $"expected {e} got {a}" );

    // An explicit fixed anchor keeps the opposite edge handle stationary during an aspect-preserving drag.
    [Fact]
    public void N1_ExplicitAnchorEdgeDragKeepAspect( )
    {
        var r = new RectangleShape
        {
            Id = ShapeId.New( ),
            Placement = default,
            Style = S,
            Size = new( 10, 10 )
        };

        var resized = Kinds
            .For( r )
            .Resize( r, new Rect2( 0, 0, 10, 10 ), new Rect2( 0, 0, 5, 10 ), new ResizeOptions( ResizeAnchor.Left, KeepAspect: true ), Ctx );

        var wb = Kinds.WorldBounds( resized, Ctx );
        Near( new Point2( 0, 5 ), new Point2( wb.Left, wb.Center.Y ) );
    }

    // Every kind preserves explicit corner anchors under rotation, with and without aspect preservation.
    [Fact]
    public void N1_ExplicitCornerAnchorsRotated( )
    {
        Gen
            .Select( Gen.Int[-300, 300], Gen.Int[1, 300], Gen.Int[1, 300], Gen.Int[0, 3], Gen.Int[0, 1] )
            .Sample( s =>
            {
                var (angle, w, h, corner, aspect) = s;
                foreach ( var original in KindContractTests
                             .Cases( )
                             .Select( item => ( Shape ) item[0] ) )
                {
                    var shape = original with { Placement = new( new( 7, 9 ), angle / 100f ) };
                    var kind = Kinds.For( shape );
                    var from = kind.LocalBounds( shape, Ctx );
                    if ( from.Width == 0 || from.Height == 0 )
                    {
                        continue;
                    }

                    var ax = corner is 1 or 2 ? from.Right : from.Left;
                    var ay = corner is 2 or 3 ? from.Bottom : from.Top;
                    var left = corner is 1 or 2 ? ax - w : ax;
                    var top = corner is 2 or 3 ? ay - h : ay;
                    var resized = kind.Resize( shape, from, new Rect2( left, top, left + w, top + h ),
                        new ResizeOptions( ( ResizeAnchor ) corner, aspect == 1 ), Ctx );

                    var after = kind.LocalBounds( resized, Ctx );
                    var ex = corner is 1 or 2 ? after.Right : after.Left;
                    var ey = corner is 2 or 3 ? after.Bottom : after.Top;
                    var e = World( shape, new Point2( ax, ay ) );
                    var a = World( resized, new Point2( ex, ey ) );
                    Assert.True( MathF.Abs( e.X - a.X ) <= 1e-3f && MathF.Abs( e.Y - a.Y ) <= 1e-3f, $"{shape.GetType( ).Name}: expected {e} got {a}" );
                }
            }, iter: 1000 );
    }

    [Theory]
    [InlineData( "resize" )]
    [InlineData( "handle" )]
    [InlineData( "property" )]
    public void KindEntryPointsRefuseOutOfRangeArgumentsWithoutThrowing( string edit )
    {
        var shape = new LineShape
        {
            Id = ShapeId.New( ),
            Placement = default,
            Style = Session
                .Create( )
                .Tools.StyleFor( Tool.Pen ),
            End = new( 20, 10 )
        };

        var kind = Kinds.For( shape );
        var context = new ShapeContext( new TestTextLayout( ), _ => null );
        var result = edit switch
        {
            "resize" => kind.Resize( shape, new( 0, 0, 20, 10 ), new( 0, 0, 2_000_000_000, 10 ), new( ResizeAnchor.TopLeft ), context ),
            "handle" => kind.MoveHandle( shape, new( "end" ), new( 2_000_000_000, 0 ), new( ), context ),
            _ => kind.SetProperty( shape, new( "width" ), new PropertyValue.Number( 2_000_000_000 ), context )
        };

        Assert.Same( shape, result );
    }
}
