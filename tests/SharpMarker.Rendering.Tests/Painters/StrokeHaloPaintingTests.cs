using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Rendering.Painters;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

/// <summary>
/// The halo around ink: off by default, so nothing changes; on, every pen stroke and shape has a contrasting rim and highlighters and text keep
/// what they had; auto, only ink hard to see over what is beneath gets one, along the stretches where it is. The ink itself never changes.
/// </summary>
public sealed class StrokeHaloPaintingTests
{
    private static readonly Rgba White = new( 250, 250, 250 );

    private static readonly Rgba Black = new( 10, 10, 10 );

    private static readonly Rgba Yellow = new( 255, 230, 40 );

    /// <summary>A pen stroke across the frame at y = 150, from x = 40 to 360.</summary>
    private static StrokeShape Stroke( Rgba color, StrokeKind kind = StrokeKind.Pen, float opacity = 1 ) => new( )
    {
        Id = ShapeId.New( ),
        Placement = new( new( 40, 150 ), 0 ),
        Points = [new( 0, 0 ), new( 160, 0 ), new( 320, 0 )],
        Kind = kind,
        Style = Session
                .Create( )
                .Tools.StyleFor( Tool.Pen ) with
        {
            Stroke = color,
            Width = 10,
            Opacity = opacity,
            Cap = LineCap.Round,
            Join = LineJoin.Round
        }
    };

    /// <summary>
    /// Off is the view the overlay always had, so nothing is rimmed: the board beside a stroke, a rectangle and an arrow is bare, and the export
    /// baselines elsewhere in these tests stay as they were.
    /// </summary>
    [Fact]
    public void OffDrawsNoRim( )
    {
        var box = ComposerTests.Box( 100, 40, Yellow ) with
        {
            Style = ComposerTests.Box( 100, 40, Yellow )
                    .Style with
            {
                Width = 10
            }
        };

        var arrow = new ArrowShape
        {
            Id = ShapeId.New( ),
            Placement = new( new( 40, 250 ), 0 ),
            Start = new( 0, 0 ),
            End = new( 300, 0 ),
            Style = Stroke( Yellow )
                .Style
        };

        var frame = ComposerTests.Frame( [Stroke( Yellow ), box, arrow], background: new BoardBackground( White ) );

        using var off = Paint( InkColors.For( ColorProfile.Normal, StrokeHalo.Off ), frame );

        Assert.Same( InkColors.AsDrawn, InkColors.For( ColorProfile.Normal, StrokeHalo.Off ) );
        foreach ( var (x, y) in new[] { (200, 157), (167, 60), (100, 257) } )
        {
            Assert.Equal( new SKColor( 250, 250, 250 ), off.GetPixel( x, y ) );
        }
    }

    [Fact]
    public void OnRimsDarkInkInWhiteAndLightInkInBlackAndKeepsTheInk( )
    {
        var dark = ComposerTests.Frame( [Stroke( Black )], background: new BoardBackground( new( 30, 30, 30 ) ) );
        var light = ComposerTests.Frame( [Stroke( Yellow )], background: new BoardBackground( White ) );

        using var rimmed = Paint( InkColors.For( ColorProfile.Normal, StrokeHalo.On ), dark );
        using var bright = Paint( InkColors.For( ColorProfile.Normal, StrokeHalo.On ), light );

        Assert.True( Brightness( rimmed.GetPixel( 200, 157 ) ) > 120, $"A white rim under black ink, found {rimmed.GetPixel( 200, 157 )}" );
        Assert.Equal( new SKColor( 10, 10, 10 ), rimmed.GetPixel( 200, 150 ) );
        Assert.True( Brightness( bright.GetPixel( 200, 157 ) ) < 120, $"A black rim under yellow ink, found {bright.GetPixel( 200, 157 )}" );
        Assert.Equal( new SKColor( 255, 230, 40 ), bright.GetPixel( 200, 150 ) );
    }

    [Fact]
    public void HighlightersAndTextKeepWhatTheyHad( )
    {
        var marker = Stroke( Yellow, StrokeKind.Highlighter, 0.4f );
        var label = new TextShape
        {
            Id = ShapeId.New( ),
            Placement = new( new( 60, 60 ), 0 ),
            Text = "Label",
            TextStyle = new( "Sans", 24 ) { Halo = true },
            Style = Stroke( Yellow )
                .Style
        };

        var frame = ComposerTests.Frame( [marker, label], background: new BoardBackground( White ) );

        using var off = Paint( InkColors.AsDrawn, frame );
        using var on = Paint( InkColors.For( ColorProfile.Normal, StrokeHalo.On ), frame );

        Assert.Equal( off.Bytes, on.Bytes );
    }

    [Fact]
    public void AutoOnABoardRimsOnlyInkHardToSeeOnIt( )
    {
        var faint = ComposerTests.Frame( [Stroke( Yellow )], background: new BoardBackground( White ) );
        var clear = ComposerTests.Frame( [Stroke( Black )], background: new BoardBackground( White ) );
        var auto = InkColors.For( ColorProfile.Normal, StrokeHalo.Auto );

        using var yellow = Paint( auto, faint );
        using var black = Paint( auto, clear );

        Assert.True( Brightness( yellow.GetPixel( 200, 157 ) ) < 120, $"Yellow on white is rimmed, found {yellow.GetPixel( 200, 157 )}" );
        Assert.Equal( new SKColor( 250, 250, 250 ), black.GetPixel( 200, 157 ) );
    }

    /// <summary>Over a picture, white on its left half and black on its right, black ink is rimmed only where it crosses the black half.</summary>
    [Fact]
    public void AutoOverAPictureRimsOnlyTheStretchesWhereTheInkIsFaint( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        var picture = ScenePngBuilder.Image( 400, 300, PngColor.Rgba, ( x, _ ) => x < 200 ? SKColors.White : SKColors.Black );
        using var composer = new FrameComposer( text, _ => picture, colors: ( ) => InkColors.For( ColorProfile.Normal, StrokeHalo.Auto ) );
        using var pixels = ComposerTests.Target( );
        var frame = ComposerTests.Frame( [Stroke( Black )], background: new ImageBackground( new( new string( 'c', 64 ) ) ) { Frame = new( 0, 0, 400, 300 ) } );

        composer.Render( pixels, frame, new( new( 400, 300 ) ) );

        Assert.Equal( SKColors.White, pixels.GetPixel( 100, 157 ) );
        Assert.True( Brightness( pixels.GetPixel( 300, 157 ) ) > 120, $"A white rim over the black half, found {pixels.GetPixel( 300, 157 )}" );
    }

    /// <summary>Over a frozen desktop, whose pixels are known, auto looks at them as over a picture.</summary>
    [Fact]
    public void AutoOverAFrozenDesktopRimsOnlyTheStretchesWhereTheInkIsFaint( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        var desktop = ScenePngBuilder.Image( 400, 300, PngColor.Rgba, ( x, _ ) => x < 200 ? SKColors.White : SKColors.Black );
        using var composer = new FrameComposer( text, _ => desktop, colors: ( ) => InkColors.For( ColorProfile.Normal, StrokeHalo.Auto ) );
        using var pixels = ComposerTests.Target( );
        var viewport = new Viewport( new( 400, 300 ) ) { Frozen = new( new( new string( 'f', 64 ) ), true ) };

        composer.Render( pixels, ComposerTests.Frame( [Stroke( Black )], backdrop: Backdrop.Live ), viewport );

        Assert.Equal( SKColors.White, pixels.GetPixel( 100, 157 ) );
        Assert.True( Brightness( pixels.GetPixel( 300, 157 ) ) > 120, $"A white rim over the black half, found {pixels.GetPixel( 300, 157 )}" );
    }

    /// <summary>The ink being drawn has the halo it will have once drawn, found point by point as it grows over a picture.</summary>
    [Fact]
    public void InkBeingDrawnOverAPictureIsRimmedWhereItIsFaint( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        var picture = ScenePngBuilder.Image( 400, 300, PngColor.Rgba, ( x, _ ) => x < 200 ? SKColors.White : SKColors.Black );
        using var composer = new FrameComposer( text, _ => picture, colors: ( ) => InkColors.For( ColorProfile.Normal, StrokeHalo.Auto ) );
        using var pixels = ComposerTests.Target( );
        var stroke = Stroke( Black );
        var points = Enumerable
            .Range( 0, 33 )
            .Select( step => new Point2( step * 10, 0 ) )
            .ToImmutableArray( );

        var ink = new DisplayNode( new( NodeLayer.Live, "ink", 0 ), new( 35, 145, 365, 155 ), NodeSpace.World,
            new InkVisual( stroke with { Points = [] }, null, points ) );

        var frame = ComposerTests.Frame( [], ink, background: new ImageBackground( new( new string( 'c', 64 ) ) ) { Frame = new( 0, 0, 400, 300 ) } );

        composer.Render( pixels, frame, new( new( 400, 300 ) ) );

        Assert.Equal( SKColors.White, pixels.GetPixel( 100, 157 ) );
        Assert.True( Brightness( pixels.GetPixel( 300, 157 ) ) > 120, $"A white rim over the black half, found {pixels.GetPixel( 300, 157 )}" );
    }

    /// <summary>Over the live desktop, whose pixels are unknown, auto rims every stroke, as on does.</summary>
    [Fact]
    public void AutoOverTheLiveDesktopRimsEverything( )
    {
        var frame = ComposerTests.Frame( [Stroke( Black )], backdrop: Backdrop.Live );

        using var auto = Paint( InkColors.For( ColorProfile.Normal, StrokeHalo.Auto ), frame );
        using var on = Paint( InkColors.For( ColorProfile.Normal, StrokeHalo.On ), frame );

        Assert.Equal( on.Bytes, auto.Bytes );
        Assert.True( auto.GetPixel( 200, 157 )
                         .Alpha >
                     100 );
    }

    /// <summary>Translucent ink shows over its rim as it shows over the board, not over the rim through it.</summary>
    [Fact]
    public void TranslucentInkDoesNotShowTheRimThroughIt( )
    {
        var frame = ComposerTests.Frame( [Stroke( Black, opacity: 0.5f )], background: new BoardBackground( White ) );

        using var off = Paint( InkColors.AsDrawn, frame );
        using var on = Paint( InkColors.For( ColorProfile.Normal, StrokeHalo.On ), frame );

        Assert.Equal( off.GetPixel( 200, 150 ), on.GetPixel( 200, 150 ) );
    }

    /// <summary>Painted bounds grow by the rim only while a halo shows, so damage covers it and nothing else changes when it is off.</summary>
    [Fact]
    public void PaintedBoundsGrowByTheRimOnlyWhileItShows( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var painter = new ShapePainter( text );
        var stroke = Stroke( Black );
        var off = painter.PaintedBounds( stroke );

        painter.Colors = InkColors.For( ColorProfile.Normal, StrokeHalo.On );
        var on = painter.PaintedBounds( stroke );
        painter.Colors = InkColors.AsDrawn;

        Assert.Equal( off.Inflate( 3 ), on );
        Assert.Equal( off, painter.PaintedBounds( stroke ) );
    }

    /// <summary>A page saved as PDF while the halo shows is drawn with the rim in its own operators, as text has its halo; off, it has none.</summary>
    [Fact]
    public void APdfFollowsTheHaloShown( )
    {
        var scene = Scene.Create( "Board", new BoardBackground( White ) ) with { Shapes = [Stroke( Yellow )] };
        var page = new PdfPage( scene, Backdrop.Of( BoardLook.Transparent, scene.Background ), new Viewport( new( 400, 300 ) ) );

        var off = PageContent( DocumentPdf.Render( [page], "Off", 1, _ => null, _ => null, DateTimeOffset.UnixEpoch,
            ComposerTests.Font( ), TestContext.Current.CancellationToken ) );

        var on = PageContent( DocumentPdf.Render( [page], "On", 1, _ => null, _ => null, DateTimeOffset.UnixEpoch,
            ComposerTests.Font( ), TestContext.Current.CancellationToken, InkColors.For( ColorProfile.Normal, StrokeHalo.On ) ) );

        Assert.Contains( "0 0 0 RG", on, StringComparison.Ordinal );
        Assert.DoesNotContain( "0 0 0 RG", off, StringComparison.Ordinal );
    }

    /// <summary>Ink whose colour is half transparent lets the board through, not its rim, and invisible ink has no rim at all.</summary>
    [Fact]
    public void InkOfATranslucentColourDoesNotShowTheRimThroughIt( )
    {
        var half = Stroke( Black with { A = 128 } );
        var clear = Stroke( Black with { A = 0 } );

        using var off = Paint( InkColors.AsDrawn, ComposerTests.Frame( [half], background: new BoardBackground( White ) ) );
        using var on = Paint( InkColors.For( ColorProfile.Normal, StrokeHalo.On ), ComposerTests.Frame( [half], background: new BoardBackground( White ) ) );
        using var invisible = Paint( InkColors.For( ColorProfile.Normal, StrokeHalo.On ),
            ComposerTests.Frame( [clear], background: new BoardBackground( new( 30, 30, 30 ) ) ) );

        Assert.Equal( off.GetPixel( 200, 150 ), on.GetPixel( 200, 150 ) );
        Assert.Equal( new SKColor( 30, 30, 30 ), invisible.GetPixel( 200, 157 ) );
    }

    /// <summary>
    /// Translucent square-capped ink rimmed by stretches over a picture shows its square corners over the picture as without a rim: the rim is
    /// cut out by the ink's own caps, not by the round caps of its stretches.
    /// </summary>
    [Fact]
    public void TranslucentSquareCapsCutTheirRimOut( )
    {
        var picture = ScenePngBuilder.Image( 400, 300, PngColor.Rgba, ( _, _ ) => SKColors.Black );
        var line = Stroke( new Rgba( 20, 20, 20 ), opacity: 0.5f ) with
        {
            Placement = new( new( 250, 150 ), 0 ),
            Points = [new( 0, 0 ), new( 100, 0 )],
            Style = Stroke( Black )
                    .Style with
            {
                Width = 20,
                Opacity = 0.5f,
                Stroke = new( 20, 20, 20 ),
                Cap = LineCap.Square
            }
        };

        var background = new ImageBackground( new( new string( 'c', 64 ) ) ) { Frame = new( 0, 0, 400, 300 ) };

        using var off = Render( InkColors.AsDrawn, picture, line, background );
        using var auto = Render( InkColors.For( ColorProfile.Normal, StrokeHalo.Auto ), picture, line, background );

        Assert.Equal( off.GetPixel( 358, 142 ), auto.GetPixel( 358, 142 ) );
        Assert.True( Brightness( auto.GetPixel( 300, 163 ) ) > 60, $"The rim, as translucent as the ink, shows beside it, found {auto.GetPixel( 300, 163 )}" );
    }

    /// <summary>Live ink with a rim, cancelled after it grew, leaves the frame as a fresh one: its damage takes in a square cap's rim at 45°.</summary>
    [Fact]
    public void CancelledLiveInkLeavesNoRimBehind( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        var colors = InkColors.For( ColorProfile.Normal, StrokeHalo.On );
        using var composer = new FrameComposer( text, colors: ( ) => colors );
        using var pixels = ComposerTests.Target( );
        var prototype = Stroke( Black ) with
        {
            Placement = new( new( 100, 60 ), 0 ),
            Points = [],
            Style = Stroke( Black )
                    .Style with
            {
                Width = 11,
                Cap = LineCap.Square
            }
        };

        DisplayNode Ink( params Point2[] points ) => new( new( NodeLayer.Live, "ink", 0 ), Rect2
            .FromPoints( points[0], points[^1] )
            .Translate( new( 100, 60 ) )
            .Inflate( 5.5f ), NodeSpace.World, new InkVisual( prototype, null, [.. points] ) );

        var viewport = new Viewport( new( 400, 300 ) );
        var board = new BoardBackground( White );

        composer.Render( pixels, ComposerTests.Frame( [], Ink( new( 0, 0 ), new( 50, 50 ) ), background: board ), viewport );
        composer.Render( pixels, ComposerTests.Frame( [], Ink( new( 0, 0 ), new( 50, 50 ), new( 100, 100 ) ), background: board ), viewport );
        composer.Render( pixels, ComposerTests.Frame( [], background: board ), viewport );
        using var fresh = Render( colors, null, null, board );

        Assert.Equal( fresh.Bytes, pixels.Bytes );
    }

    /// <summary>A square-capped stroke at 45° reaches further with its rim than with its cap alone; its painted bounds take the rim in.</summary>
    [Fact]
    public void PaintedBoundsTakeInARimOnASquareCapAtAnAngle( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var painter = new ShapePainter( text ) { Colors = InkColors.For( ColorProfile.Normal, StrokeHalo.On ) };
        var line = Stroke( Black ) with
        {
            Points = [new( 0, 0 ), new( 100, 100 )],
            Style = Stroke( Black )
                    .Style with
            {
                Cap = LineCap.Square
            }
        };

        var bounds = painter.PaintedBounds( line );

        // The rim is the stroke widened to 16, whose square cap at 45° reaches 16 × 0.7072 past each end along each axis.
        Assert.True( bounds.Left <= line.Placement.Origin.X - 11.3f, $"Left {bounds.Left}" );
        Assert.True( bounds.Bottom >= line.Placement.Origin.Y + 100 + 11.3f, $"Bottom {bounds.Bottom}" );
    }

    /// <summary>A shape being moved over a picture is rimmed by what lies beneath where it goes, not where it was.</summary>
    [Fact]
    public void AShapeBeingMovedIsRimmedWhereItGoes( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        var picture = ScenePngBuilder.Image( 400, 300, PngColor.Rgba, ( x, _ ) => x < 200 ? SKColors.White : SKColors.Black );
        using var composer = new FrameComposer( text, _ => picture, colors: ( ) => InkColors.For( ColorProfile.Normal, StrokeHalo.Auto ) );
        using var pixels = ComposerTests.Target( );
        var dot = Stroke( Black ) with { Placement = new( new( 100, 150 ), 0 ), Points = [new( 0, 0 ), new( 20, 0 )] };
        var background = new ImageBackground( new( new string( 'c', 64 ) ) ) { Frame = new( 0, 0, 400, 300 ) };
        var viewport = new Viewport( new( 400, 300 ) );
        composer.Render( pixels, ComposerTests.Frame( [dot], background: background ), viewport );
        Assert.Equal( SKColors.White, pixels.GetPixel( 110, 157 ) );

        var moving = new MoveVisual( new HashSet<ShapeId> { dot.Id }, new( 200, 0 ), null );
        composer.Render( pixels, ComposerTests.Frame( [dot], preview: moving, background: background ), viewport );

        Assert.True( Brightness( pixels.GetPixel( 310, 157 ) ) > 120, $"A white rim over the black half, found {pixels.GetPixel( 310, 157 )}" );
    }

    /// <summary>
    /// Ink drawn fast leaves its points far apart: one from the white half to the black half and back has its faint stretch over black rimmed
    /// as it is drawn, as it is once drawn.
    /// </summary>
    [Fact]
    public void InkDrawnFastIsRimmedBetweenItsPoints( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        var picture = ScenePngBuilder.Image( 400, 300, PngColor.Rgba, ( x, _ ) => x is > 150 and < 250 ? SKColors.Black : SKColors.White );
        using var composer = new FrameComposer( text, _ => picture, colors: ( ) => InkColors.For( ColorProfile.Normal, StrokeHalo.Auto ) );
        using var pixels = ComposerTests.Target( );
        var stroke = Stroke( Black );
        var ink = new DisplayNode( new( NodeLayer.Live, "ink", 0 ), new( 35, 145, 365, 155 ), NodeSpace.World,
            new InkVisual( stroke with { Points = [] }, null, [new( 0, 0 ), new( 320, 0 )] ) );

        var frame = ComposerTests.Frame( [], ink, background: new ImageBackground( new( new string( 'c', 64 ) ) ) { Frame = new( 0, 0, 400, 300 ) } );

        composer.Render( pixels, frame, new( new( 400, 300 ) ) );

        Assert.True( Brightness( pixels.GetPixel( 200, 157 ) ) > 120, $"A white rim over the black band, found {pixels.GetPixel( 200, 157 )}" );
        Assert.Equal( SKColors.White, pixels.GetPixel( 100, 157 ) );
    }

    /// <summary>
    /// A translucent black picture over a white underlay shows a mid grey, which black ink is seen against: no rim, where taking the picture's
    /// pixels for opaque black would rim it.
    /// </summary>
    [Fact]
    public void ATranslucentPictureIsJudgedAsItShowsOverItsUnderlay( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        var picture = ScenePngBuilder.Image( 400, 300, PngColor.Rgba, ( _, _ ) => new SKColor( 0, 0, 0, 160 ) );
        using var composer = new FrameComposer( text, _ => picture, colors: ( ) => InkColors.For( ColorProfile.Normal, StrokeHalo.Auto ) );
        using var pixels = ComposerTests.Target( );
        var background = new ImageBackground( new( new string( 'c', 64 ) ) ) { Frame = new( 0, 0, 400, 300 ), Underlay = White };

        composer.Render( pixels, ComposerTests.Frame( [Stroke( Black )], background: background ), new( new( 400, 300 ) ) );

        Assert.InRange( Brightness( pixels.GetPixel( 200, 157 ) ), 80, 110 );
    }

    /// <summary>A frame of one shape, or none, over a background, with a picture if one is given, rendered by a fresh composer.</summary>
    private static SKBitmap Render( InkColors colors, byte[]? picture, Shape? shape, Background background )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text, picture is null ? null : _ => picture, colors: ( ) => colors );
        var pixels = ComposerTests.Target( );
        composer.Render( pixels, ComposerTests.Frame( shape is null ? [] : [shape], background: background ), new( new( 400, 300 ) ) );

        return pixels;
    }

    private static SKBitmap Paint( InkColors colors, ImmutableArray<DisplayNode> frame )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text, colors: ( ) => colors );
        var pixels = ComposerTests.Target( );
        composer.Render( pixels, frame, new( new( 400, 300 ) ) );

        return pixels;
    }

    /// <summary>The first content stream of a PDF, inflated: the page's drawing operators.</summary>
    private static string PageContent( byte[] pdf )
    {
        var text = System.Text.Encoding.Latin1.GetString( pdf );
        var start = text.IndexOf( "stream\n", StringComparison.Ordinal ) + "stream\n".Length;
        var end = text.IndexOf( "endstream", start, StringComparison.Ordinal );
        using var input = new MemoryStream( pdf[start..end] );
        using var inflated = new System.IO.Compression.ZLibStream( input, System.IO.Compression.CompressionMode.Decompress );
        using var reader = new StreamReader( inflated, System.Text.Encoding.Latin1 );

        return reader.ReadToEnd( );
    }

    private static int Brightness( SKColor color ) => (color.Red + color.Green + color.Blue) / 3;
}
