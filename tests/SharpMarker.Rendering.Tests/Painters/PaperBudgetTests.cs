using System.Diagnostics;
using SharpMarker.Domain;
using SharpMarker.Rendering.Painters;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

/// <summary>
/// The plan's paper budgets, in Release on the development machine: the densest paper, isometric dots at the smallest spacing, over a
/// 3840×2160 repaint, a fractional pan step, a redaction's backdrop, twelve thumbnails and an enlarged PDF page.
/// </summary>
[Collection( "Rendering frame budgets" )]
public sealed class PaperBudgetTests
{
    private const double Percentile = .95;

    private const double FullRepaintBudgetMs = 8;

    private const double ThumbnailsBudgetMs = 10;

    private const double PdfBudgetMs = 60;

    private static readonly Backdrop Densest =
        Backdrop.Of( BoardLook.Solid( new( 250, 250, 245 ) ) with { Paper = new( PaperKind.IsometricDots, Paper.MinSpacing ) }, new InheritBackground( ) );

    private static readonly Size2 Screen = new( 3840, 2160 );

    [Fact]
    [Trait( "Category", "Performance" )]
    public void AFullRepaintOfTheDensestPaperFitsItsBudget( )
    {
        FrameBudget.AssertFits( MeasureFullRepaint );
    }

    private static FrameBudgetRound MeasureFullRepaint( )
    {
        using var target = new SKBitmap( 3840, 2160, SKColorType.Bgra8888, SKAlphaType.Premul );
        using var canvas = new SKCanvas( target );

        var timing = MeasurePaints( ( ) => BoardPainter.Paint( canvas, Densest ) );

        return BudgetRound( "full repaint", timing, FullRepaintBudgetMs );
    }

    /// <summary>
    /// A pan by a fraction of a pixel repaints the whole board, which takes about 3 ms at this size with no paper; paper adds at most 4 ms to
    /// it.
    /// </summary>
    [Fact]
    [Trait( "Category", "Performance" )]
    public void AFractionalPanStepOverTheDensestPaperFitsItsBudget( )
    {
        FrameBudget.AssertFits( MeasureFractionalPan );
    }

    private static FrameBudgetRound MeasureFractionalPan( )
    {
        const double maximumPaperCostMs = 4;
        var plain = PanStep( Backdrop.Of( BoardLook.Solid( new( 250, 250, 245 ) ), new InheritBackground( ) ) );
        var paper = PanStep( Densest );
        var difference = paper.Median - plain.Median;

        return new( difference <= maximumPaperCostMs,
            $"fractional pan step, {plain.Median:F3} ms with no paper: {paper}; no paper: {plain}; " +
            $"added median={difference:F3} ms, budget <= {maximumPaperCostMs} ms" );
    }

    /// <summary>
    /// A large redaction, 600 by 400, samples the board below it at twice its size, as at output scale 2. Turned, its paper is drawn dot by
    /// dot, as a tile would have to be resampled over every pixel, which takes longer still.
    /// </summary>
    [Theory]
    [InlineData( 0, 4 )]
    [InlineData( 12, 8 )]
    [Trait( "Category", "Performance" )]
    public void ARedactionsBackdropOverTheDensestPaperFitsItsBudget( float degrees, double budget )
    {
        FrameBudget.AssertFits( ( ) => MeasureRedactionBackdrop( degrees, budget ) );
    }

    private static FrameBudgetRound MeasureRedactionBackdrop( float degrees, double budget )
    {
        using var scratch = new SKBitmap( 1200, 800, SKColorType.Bgra8888, SKAlphaType.Premul );
        using var canvas = new SKCanvas( scratch );
        canvas.Scale( 2 );
        canvas.RotateDegrees( degrees );

        var timing = MeasurePaints( ( ) => BoardPainter.Paint( canvas, Densest ) );

        return BudgetRound( $"redaction backdrop turned {degrees}°", timing, budget );
    }

    /// <summary>
    /// Twelve thumbnails of 4K pages, each 192 pixels wide, on the densest paper that still shows at that size: isometric lines 80 apart, four
    /// thumbnail pixels.
    /// </summary>
    [Fact]
    [Trait( "Category", "Performance" )]
    public void TwelveThumbnailsOfTheDensestPaperFitTheirBudget( )
    {
        FrameBudget.AssertFits( MeasureThumbnails );
    }

    private static FrameBudgetRound MeasureThumbnails( )
    {
        var visible = Backdrop.Of( BoardLook.Solid( new( 250, 250, 245 ) ) with { Paper = new( PaperKind.IsometricLines, 80 ) }, new InheritBackground( ) );
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var thumbnails = new SceneThumbnails( text, _ => null );
        var scenes = Enumerable
            .Range( 0, 12 )
            .Select( _ => Scene.Create( "Page" ) with { Shapes = [ComposerTests.Box( 400, 300 )] } )
            .ToArray( );

        using var target = new SKBitmap( 192, 108, SKColorType.Bgra8888, SKAlphaType.Premul );
        using var canvas = new SKCanvas( target );

        // Each run shows changed pages, which a thumbnail is drawn again for.
        var timing = MeasurePaints( ( ) =>
        {
            foreach ( var scene in scenes )
            {
                thumbnails.Paint( canvas, SKRect.Create( 192, 108 ), new SceneThumbnailVisual( scene with { }, visible, Screen ) );
            }
        } );

        // Away from the drawn box and the thumbnail's edge, only the paper can darken the board.
        Assert.Contains( Enumerable
            .Range( 100, 80 )
            .SelectMany( x => Enumerable
                .Range( 50, 45 )
                .Select( y => target.GetPixel( x, y ) ) ), pixel => pixel.Red < 240 );

        return BudgetRound( "12 thumbnails", timing, ThumbnailsBudgetMs );
    }

    /// <summary>A board page grown by a drawing far beyond the screen, so its paper covers four screens.</summary>
    [Fact]
    [Trait( "Category", "Performance" )]
    public void AnEnlargedPdfPageOfTheDensestPaperFitsItsBudget( )
    {
        FrameBudget.AssertFits( MeasureEnlargedPdf );
    }

    private static FrameBudgetRound MeasureEnlargedPdf( )
    {
        var page = Scene.Create( "Board" ) with { Shapes = [ComposerTests.Box( 6000, 3600 )] };
        var pages = new[] { new PdfPage( page, Densest, new Viewport( Screen ) ) };
        byte[] bytes = [];

        var timing = MeasurePaints( ( ) => bytes = DocumentPdf.Render( pages, "Paper", 1, _ => null, _ => null, DateTimeOffset.UnixEpoch,
            ComposerTests.Font( ), TestContext.Current.CancellationToken ), runs: 5 );

        return BudgetRound( $"enlarged PDF page ({bytes.Length} bytes)", timing, PdfBudgetMs );
    }

    private static PaperTiming PanStep( Backdrop board )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        using var target = new SKBitmap( 3840, 2160, SKColorType.Bgra8888, SKAlphaType.Premul );
        var frame = ComposerTests.Frame( [ComposerTests.Box( 500, 400 )], backdrop: board );
        var viewport = new Viewport( Screen );
        composer.Render( target, frame, viewport );

        return MeasurePaints( ( ) =>
        {
            viewport = viewport.MoveBoard( new( 0.6f, 0.35f ) );
            composer.Render( target, frame, viewport );
        } );
    }

    /// <summary>All samples after a first paint that warms caches; the budget still uses their median.</summary>
    private static PaperTiming MeasurePaints( Action run, int runs = 15 )
    {
        run( );
        var times = new double[runs];
        for ( var index = 0; index < runs; index++ )
        {
            var started = Stopwatch.GetTimestamp( );
            run( );
            times[index] = Stopwatch.GetElapsedTime( started ).TotalMilliseconds;
        }

        Array.Sort( times );

        return new( times[runs / 2], times[( int ) Math.Ceiling( times.Length * Percentile ) - 1], times[^1] );
    }

    private static FrameBudgetRound BudgetRound( string what, PaperTiming timing, double budget ) =>
        new( timing.Median >= 0 && timing.Median <= budget, $"{what}: {timing}; median budget <= {budget} ms" );

    private readonly record struct PaperTiming( double Median, double P95, double Max )
    {
        public override string ToString( ) => $"median {Median:F3} ms; p95={P95:F3} ms, max={Max:F3} ms";
    }
}
