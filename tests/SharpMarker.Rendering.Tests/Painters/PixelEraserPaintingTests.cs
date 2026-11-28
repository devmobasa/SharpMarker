using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

public sealed class PixelEraserPaintingTests
{
    private static readonly Rgba Board = new( 248, 249, 252 );

    private static Session Scene( )
    {
        var session = Session.Create( );
        var pen = session.Tools.StyleFor( Tool.Pen ) with { Width = 8 };
        var highlighter = session.Tools.StyleFor( Tool.Highlighter ) with { Width = 24 };

        StrokeShape Ink( Point2 origin, Style style, float rotation = 0, StrokeKind kind = StrokeKind.Pen ) => new( )
        {
            Id = ShapeId.New( ),
            Placement = new( origin, rotation ),
            Style = style,
            Points =
            [
                .. Enumerable
                    .Range( 0, 31 )
                    .Select( index => new Point2( index * 20, index % 2 * 2 ) )
            ],
            Pressure =
            [
                .. Enumerable
                    .Range( 0, 31 )
                    .Select( index => index / 30f )
            ],
            Kind = kind
        };

        ImmutableArray<Shape> shapes =
        [
            Ink( new( 100, 200 ), pen ),
            Ink( new( 100, 260 ), highlighter, kind: StrokeKind.Highlighter ),
            new RedactionShape
            {
                Id = ShapeId.New( ),
                Placement = new( new( 370, 245 ), 0 ),
                Style = pen,
                Area = new( RedactionAreaKind.Rectangle, new( 80, 30 ) ),
                Mode = RedactionMode.Blur,
                Strength = 6
            },
            Ink( new( 300, 250 ), pen with { Stroke = new( 30, 110, 200 ) } ) with { Points = [new( 0, 0 ), new( 200, 10 )], Pressure = null },
            Ink( new( 250, 330 ), pen with { Stroke = new( 40, 150, 90 ) }, 0.6f ) with
            {
                Points = [new( 0, 0 ), new( 150, 6 ), new( 300, 0 )], Pressure = null
            },
            new RectangleShape
            {
                Id = ShapeId.New( ),
                Placement = new( new( 370, 390 ), 0 ),
                Style = pen with { Fill = new( 90, 90, 200 ) },
                Size = new( 60, 40 )
            },
            new TextShape
            {
                Id = ShapeId.New( ),
                Placement = new( new( 360, 450 ), 0 ),
                Style = pen,
                Text = "Keep",
                TextStyle = new( "Sans", 28 )
            }
        ];

        return session with
        {
            Document = session.Document with { Scenes = [session.Document.Scenes[0] with { Shapes = shapes, Background = new BoardBackground( Board ) }] }
        };
    }

    private static InteractionController Eraser( SkiaTextLayoutEngine text )
    {
        var app = new InteractionController( new AppConfig( ), new ManualTimeProvider( ), text, new( 800, 600 ), Scene( ) );
        app.Execute( CommandNames.EraserModePixel );
        app.Execute( CommandNames.SetDrawingThickness, 30f );

        return app;
    }

    private static readonly Point2[] Sweep = [new( 400, 150 ), new( 404, 230 ), new( 398, 300 ), new( 402, 380 ), new( 400, 480 )];

    [Theory]
    [InlineData( 1f )]
    [InlineData( 2f )]
    public void PaintedPixelErasePreviewEqualsTheCommittedDocument( float scale )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var painter = new SharpMarker.Rendering.Painters.ShapePainter( text );
        var app = Eraser( text );
        var original = app.State.Scene.Shapes;
        using var before = Paint( painter, Document( app ), app.State.Viewport, scale );
        app.Handle( new PointerButton( 0, Sweep[0], MouseButton.Left, true, Modifiers.None ) );
        foreach ( var point in Sweep.Skip( 1 ) )
        {
            app.Handle( new PointerMoved( 1, point, PointerButtons.Left, Modifiers.None ) );
        }

        var preview = Document( app );
        var instruction = Assert.IsType<StrokeEraseVisual>( preview.Preview );
        Assert.Equal( 4, instruction.Pieces.Count );
        using var painted = Paint( painter, preview, app.State.Viewport, scale );
        app.Handle( new PointerButton( 2, Sweep[^1], MouseButton.Left, false, Modifiers.None ) );
        var committed = Document( app );
        Assert.Null( committed.Preview );
        using var after = Paint( painter, committed, app.State.Viewport, scale );

        Assert.True( painted
            .Bytes.AsSpan( )
            .SequenceEqual( after.Bytes ), "The pixel-erase preview must exactly match the committed pixels." );

        var erased = Pixel( after, 400, 201, scale );
        Assert.Equal( RenderPrimitives.Color( Board ), erased );
        Assert.NotEqual( erased, Pixel( before, 400, 201, scale ) );
        Assert.Equal( Pixel( before, 200, 201, scale ), Pixel( after, 200, 201, scale ) );
        Assert.Equal( Pixel( before, 400, 410, scale ), Pixel( after, 400, 410, scale ) );
        Assert.Equal( original[2], app.State.Scene.Shapes[4] );
        Assert.Equal( original[5..], app.State.Scene.Shapes[^2..] );
    }

    [Theory]
    [InlineData( 1f )]
    [InlineData( 5f / 3f )]
    public void PartialFramesDuringAPixelEraseMatchAFullRepaint( float scale )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        var app = Eraser( text );
        var size = (( int ) MathF.Round( 800 * scale ), ( int ) MathF.Round( 600 * scale ));
        using var target = new SKBitmap( size.Item1, size.Item2, SKColorType.Bgra8888, SKAlphaType.Premul );
        app.Handle( new PointerMoved( 0, Sweep[0], PointerButtons.None, Modifiers.None ) );
        composer.Render( target, app.Build( ), app.State.Viewport, scale );
        app.Handle( new PointerButton( 0, Sweep[0], MouseButton.Left, true, Modifiers.None ) );
        var partial = 0;
        foreach ( var point in Sweep
                     .Skip( 1 )
                     .Concat( [new( 600, 470 )] ) )
        {
            app.Handle( new PointerMoved( 1, point, PointerButtons.Left, Modifiers.None ) );
            var nodes = app.Build( );
            var result = composer.Render( target, nodes, app.State.Viewport, scale );
            partial += result.DeviceDamage is { } damage && damage.Width * damage.Height < target.Width * target.Height ? 1 : 0;
            AssertFullRepaint( text, target, nodes, app.State.Viewport, scale );
            if ( point == Sweep[2] )
            {
                Save( target, "live-preview", scale );
            }
        }

        app.Handle( new PointerButton( 2, new( 600, 470 ), MouseButton.Left, false, Modifiers.None ) );
        app.Handle( new PointerMoved( 3, new( 640, 160 ), PointerButtons.None, Modifiers.None ) );
        var committed = app.Build( );
        composer.Render( target, committed, app.State.Viewport, scale );
        AssertFullRepaint( text, target, committed, app.State.Viewport, scale );
        Save( target, "committed", scale );
        Assert.True( partial > 0, "Pixel-erase motion must repaint only damaged regions." );
        Assert.Contains( committed, node => node.Payload is EraserBrushVisual );
    }

    private static void AssertFullRepaint( SkiaTextLayoutEngine text, SKBitmap target, ImmutableArray<DisplayNode> nodes, Viewport viewport, float scale )
    {
        using var fresh = new FrameComposer( text );
        using var full = new SKBitmap( target.Info );
        fresh.Render( full, nodes, viewport, scale );
        Assert.True( full
            .Bytes.AsSpan( )
            .SequenceEqual( target.Bytes ), "A damaged pixel-erase frame must equal a full repaint." );
    }

    private static DocumentVisual Document( InteractionController app ) =>
        app
            .Build( )
            .Select( node => node.Payload )
            .OfType<DocumentVisual>( )
            .Single( );

    private static SKBitmap Paint( SharpMarker.Rendering.Painters.ShapePainter painter, DocumentVisual document, Viewport viewport, float scale )
    {
        var bitmap = new SKBitmap( ( int ) (800 * scale), ( int ) (600 * scale), SKColorType.Bgra8888, SKAlphaType.Premul );
        using var canvas = new SKCanvas( bitmap );
        canvas.Clear( RenderPrimitives.Color( Board ) );
        painter.PaintDocument( canvas, document, viewport, scale: scale );

        return bitmap;
    }

    private static SKColor Pixel( SKBitmap bitmap, float x, float y, float scale ) => bitmap.GetPixel( ( int ) (x * scale), ( int ) (y * scale) );

    private static void Save( SKBitmap pixels, string name, float scale )
    {
        if ( scale != 1 || Environment.GetEnvironmentVariable( "WAYSCRIBER_SCREENSHOT_OUTPUT" ) is not { } folder )
        {
            return;
        }

        Directory.CreateDirectory( folder );
        using var png = pixels.Encode( SKEncodedImageFormat.Png, 100 );
        File.WriteAllBytes( Path.Combine( folder, name + ".png" ), png.ToArray( ) );
    }
}
