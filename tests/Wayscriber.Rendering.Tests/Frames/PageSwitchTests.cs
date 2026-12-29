using System.Collections.Immutable;
using CsCheck;
using SkiaSharp;
using Wayscriber.Config;
using Wayscriber.Domain;
using Wayscriber.Interaction.Canvas;
using Wayscriber.TestSupport;

namespace Wayscriber.Rendering.Tests;

/// <summary>
/// The frames of a page switch, whose two pages come from the pixels the composer keeps: each has the pixels of the two pages painted afresh and
/// put together, whatever the composer showed before, and the first of them takes little longer than painting the new page.
/// </summary>
public sealed class PageSwitchTests
{
    private const int Iterations = 25;

    private const string DumpName = "page-switch";

    private const string TransitionNode = "page-transition";

    private static readonly RenderColorProfile Mapping = new( new( )
    {
        Mappings = [new( ) { From = "#FAFAF5", To = "#C0E0FF" }]
    } );

    /// <summary>What a generated page lies on: a board, a picture on a board, or a frozen desktop.</summary>
    private static readonly Backdrop[] Grounds =
    [
        Backdrop.Of( BoardLook.Solid( new( 250, 250, 245 ) ), new InheritBackground( ) ),
        Backdrop.Of( BoardLook.Solid( new( 30, 60, 50 ) ), new ImageBackground( RedactedPage.Picture ) { Frame = new( 20, 15, 380, 285 ) } ),
        Backdrop.Live
    ];

    /// <summary>What the composer showed last, compared with the page a switch leaves.</summary>
    private enum Shown
    {
        /// <summary>The page, so its kept pixels are used.</summary>
        ThePage,

        /// <summary>The page at another view, so it is painted for the motion.</summary>
        AnotherView,

        /// <summary>The page before a last edit that no frame showed.</summary>
        BeforeAnEdit
    }

    /// <summary>One switch to a page: what it holds, where it is shown, and how and how far the frame has moved to it.</summary>
    private readonly record struct Switch( RedactedPiece[] Pieces, int Ground, float Zoom, int Pan, Shown Shown, bool Fade, bool Forward, float Progress );

    private readonly record struct Page( Scene Scene, Backdrop Backdrop, Viewport View );

    private static Gen<Switch[]> Switches( bool fades ) => Gen
        .Select( RedactedStacks.Pages, Gen.Int[0, Grounds.Length - 1], Gen.Select( Gen.Float[0.5f, 2], Gen.Int[-40, 40] ), Gen.Int[0, 2],
            Gen.Select( Gen.Bool, Gen.Bool, Gen.Float[0, 1] ),
            ( pieces, ground, view, shown, motion ) => new Switch( pieces, ground, view.Item1, view.Item2, ( Shown ) shown, fades && motion.Item1, motion.Item2,
                motion.Item3 ) )
        .Array[2, 4];

    [Theory]
    [InlineData( 1f )]
    [InlineData( 1.25f )]
    [InlineData( 2f )]
    public void EveryFrameOfASwitchShowsBothPagesAsPaintedAfresh( float scale )
    {
        Switches( fades: true )
            .Sample( switches => Exercise( switches, scale, RedactedPage.Halos ), iter: Iterations, threads: 1 );
    }

    /// <summary>A custom mapping changes the finished canvas, so a page in motion is mapped once, as it is at rest.</summary>
    [Fact]
    public void ACustomColourMappingAppliesOnceToAPageInMotion( )
    {
        Switches( fades: false )
            .Sample( switches => Exercise( switches, 1, InkColors.Custom( Mapping, StrokeHalo.Off ) ), iter: Iterations, threads: 1 );
    }

    /// <summary>
    /// A picture still being decoded when its page opens is not there yet, as on the page at rest, never shown as a missing one, and is there in
    /// the first frame after it has come. That holds for the composer's own pixels and for a page painted for the motion.
    /// </summary>
    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void APictureThatComesDuringASwitchJoinsTheMotion( bool repainted )
    {
        var come = false;
        var green = ScenePngBuilder.Image( RedactedPage.Width, RedactedPage.Height, PngColor.Rgb, ( _, _ ) => SKColors.Green );
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text, backgroundPending: _ => !come,
            decodedAssets: _ => come ? RasterDecoder.Decode( green, CancellationToken.None ) : null );

        using var target = ComposerTests.Target( );
        var view = new Viewport( new( RedactedPage.Width, RedactedPage.Height ) );
        var left = new Page( Scene.Create( "Left" ), Grounds[0], view );
        var opened = new Page( Scene.Create( "Opened" ) with { Shapes = [RedactedShapes.Image( new( 0, 0 ), new( 60, 60 ) )] }, Grounds[1], view );
        var motion = Motion( left, opened, new Switch( ) with { Forward = true }, 0.9f );
        var shown = repainted ? opened with { View = view.PanBy( new( 5, 0 ) ) } : opened;
        composer.Render( target, Nodes( left ), view );

        composer.Render( target, Nodes( shown, motion ), shown.View );
        Assert.Equal( new SKColor( 30, 60, 50 ), target.GetPixel( 60, 20 ) );
        Assert.Equal( new SKColor( 30, 60, 50 ), target.GetPixel( 200, 150 ) );

        come = true;
        composer.InvalidateImages( RedactedPage.Picture );
        composer.InvalidateImages( RedactedPage.TilePicture );
        composer.Render( target, Nodes( shown, motion ), shown.View );
        Assert.Equal( SKColors.Green, target.GetPixel( 60, 20 ) );
        Assert.Equal( SKColors.Green, target.GetPixel( 200, 150 ) );
    }

    private static void Exercise( Switch[] switches, float scale, InkColors colors )
    {
        var content = RedactedPage.Content( RedactionMode.Secure, RedactedMarks.None, Beneath.Original );
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text, id => content.Asset( id ), new( PressureRasters: 0 ), antialiasing: ( ) => false, colors: ( ) => colors );
        var size = TargetPixelSize.For( new( RedactedPage.Width, RedactedPage.Height ), scale );
        using var target = new SKBitmap( size.Width, size.Height, SKColorType.Bgra8888, SKAlphaType.Premul );

        // A page painted for the motion borrows its pictures, so the composer has to have shown them once.
        var pictures = new Page( Scene.Create( "Pictures" ) with { Shapes = [RedactedShapes.Image( new( 0, 0 ), new( 60, 60 ) )] }, Grounds[1],
            new( new( RedactedPage.Width, RedactedPage.Height ) ) );

        composer.Render( target, Nodes( pictures ), pictures.View, scale );
        var left = PageOf( switches[0] );
        foreach ( var step in switches.AsSpan( 1 ) )
        {
            var last = LastShown( left, step.Shown );
            composer.Render( target, Nodes( last ), last.View, scale );

            var opened = PageOf( step );
            foreach ( var progress in new[] { 0, step.Progress } )
            {
                composer.Render( target, Nodes( opened, Motion( left, opened, step, progress ) ), opened.View, scale );

                using var expected = Expected( left, opened, step with { Progress = progress }, scale, colors, content );
                FramePixels.AssertSame( expected, target, $"{step.Shown}, fade {step.Fade}, at {progress}", DumpName );
            }

            left = opened;
        }
    }

    private static Page PageOf( Switch step )
    {
        var scene = Scene.Create( "Page" ) with { Shapes = RedactedStacks.Content( step.Pieces, changed: false ).Shapes };
        var backdrop = Grounds[step.Ground];
        var view = new Viewport( new( RedactedPage.Width, RedactedPage.Height ) )
        {
            Zoom = step.Zoom,
            Pan = new( step.Pan, -step.Pan ),
            Frozen = backdrop.IsLive ? new( RedactedPage.Picture, true ) : null
        };

        return new( scene, backdrop, view );
    }

    private static Page LastShown( Page page, Shown shown ) => shown switch
    {
        Shown.AnotherView => page with { View = page.View with { Pan = new( page.View.Pan.X + 7.5f, page.View.Pan.Y ) } },
        Shown.BeforeAnEdit => page with { Scene = page.Scene with { Shapes = RedactedStacks.BeforeMove( page.Scene.Shapes ) } },
        _ => page
    };

    private static ImmutableArray<DisplayNode> Nodes( Page page, DisplayNode? motion = null ) =>
        ComposerTests.Frame( page.Scene.Shapes, motion, backdrop: page.Backdrop );

    private static DisplayNode Motion( Page left, Page opened, Switch step, float progress )
    {
        var visual = new PageTransitionVisual( left.Scene, left.Backdrop, left.View, opened.Scene, opened.Backdrop, opened.View, progress,
            step.Forward ? 1 : -1, step.Fade );

        return new( new( NodeLayer.Presentation, TransitionNode, 0 ), new( 0, 0, opened.View.Size.Width, opened.View.Size.Height ), NodeSpace.Screen, visual );
    }

    /// <summary>Both pages painted once each from nothing, side by side at a whole pixel, or one over the other.</summary>
    private static SKBitmap Expected( Page left, Page opened, Switch step, float scale, InkColors colors, RedactedContent content )
    {
        using var before = Fresh( left, scale, colors, content );
        using var after = Fresh( opened, scale, colors, content );
        var expected = new SKBitmap( before.Info );
        using var canvas = new SKCanvas( expected );
        if ( step.Fade )
        {
            Fade( canvas, (before, left.Backdrop.IsLive), (after, opened.Backdrop.IsLive), step.Progress );

            return expected;
        }

        var travelled = MathF.Round( step.Progress * before.Width );
        var direction = step.Forward ? 1 : -1;
        Draw( canvas, before, -direction * travelled, SKBlendMode.Src );
        Draw( canvas, after, direction * (before.Width - travelled), SKBlendMode.Src );

        return expected;
    }

    /// <summary>A page on a board lies over the other at its share; two pages without one are added up.</summary>
    private static void Fade( SKCanvas canvas, (SKBitmap Pixels, bool Live) before, (SKBitmap Pixels, bool Live) after, float progress )
    {
        if ( !after.Live )
        {
            Draw( canvas, before.Pixels, 0, SKBlendMode.Src );
            Draw( canvas, after.Pixels, 0, SKBlendMode.SrcOver, progress );
        }
        else if ( !before.Live )
        {
            Draw( canvas, after.Pixels, 0, SKBlendMode.Src );
            Draw( canvas, before.Pixels, 0, SKBlendMode.SrcOver, 1 - progress );
        }
        else
        {
            canvas.Clear( SKColors.Transparent );
            Draw( canvas, before.Pixels, 0, SKBlendMode.Plus, 1 - progress );
            Draw( canvas, after.Pixels, 0, SKBlendMode.Plus, progress );
        }
    }

    private static void Draw( SKCanvas canvas, SKBitmap page, float left, SKBlendMode blend, float share = 1 )
    {
        using var paint = new SKPaint { BlendMode = blend, Color = SKColors.White.WithAlpha( ( byte ) MathF.Round( share * byte.MaxValue ) ) };
        canvas.DrawBitmap( page, left, 0, new SKSamplingOptions( ), paint );
    }

    private static SKBitmap Fresh( Page page, float scale, InkColors colors, RedactedContent content )
    {
        var size = TargetPixelSize.For( page.View.Size, scale );
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );

        return DocumentRaster.Bitmap( page.Scene, page.Backdrop, page.View, size.Width, size.Height, id => content.Asset( id ), content.Info, text,
            antialiasing: false, CancellationToken.None, colors.OverScreen( page.View ), pixelScale: scale );
    }
}
