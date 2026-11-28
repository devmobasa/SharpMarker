using System.Diagnostics;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Rendering.Painters;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

/// <summary>What rasterizing a committed pressure stroke's image costs where the output is largest.</summary>
public sealed class PressureRasterBudgetTests
{
    private const int WarmupBuilds = 5;

    private const int MeasuredBuilds = 30;

    // Measured about 0.3 ms p95; a layer for the translucent halo over the whole scratch surface made it about 4 ms.
    private const double MaximumP95Milliseconds = 2.5;

    private const double Percentile = .95;

    /// <summary>
    /// A small half-transparent stroke with a halo near the bottom-right corner of a 4K output: its scratch surface reaches from the output's
    /// corner, so anything that touches the whole surface, such as a layer, costs a full 4K pass for a few pixels.
    /// </summary>
    [Fact]
    [Trait( "Category", "Performance" )]
    public void ACornerImageOfATranslucentStrokeIsCheapToRasterize( )
    {
        FrameBudget.AssertFits( ( ) => MeasureCornerBuilds( afterWholeOutput: false ) );
    }

    /// <summary>
    /// The same corner builds, each after an image of a stroke whose bounds span the whole output. A kept image that shared the scratch's
    /// pixels would make the next fill copy the whole 4K surface first.
    /// </summary>
    [Fact]
    [Trait( "Category", "Performance" )]
    public void ACornerImageAfterAWholeOutputImageIsStillCheap( )
    {
        FrameBudget.AssertFits( ( ) => MeasureCornerBuilds( afterWholeOutput: true ) );
    }

    private static FrameBudgetRound MeasureCornerBuilds( bool afterWholeOutput )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var painter = new ShapePainter( text ) { Colors = InkColors.For( ColorProfile.Normal, StrokeHalo.On ) };
        using var output = SKSurface.Create( new SKImageInfo( 3840, 2160, SKColorType.Bgra8888, SKAlphaType.Premul ) );
        var view = new Viewport( new( 2304, 1296 ) );
        var prototype = PressurePaintingTests.Stroke( ) with { Placement = new( new( 1880, 1100 ), 0 ) };
        prototype = prototype with { Style = prototype.Style with { Opacity = .5f } };
        var across = PressurePaintingTests.Stroke( ) with { Points = [new( 0, 0 ), new( 2304, 1296 )] };

        var times = new List<double>( );
        for ( var index = 0; index < WarmupBuilds + MeasuredBuilds; index++ )
        {
            if ( afterWholeOutput )
            {
                PressureRasterTests.PaintDamaged( painter, output, PressureRasterTests.Document( across with { Id = ShapeId.New( ) } ), view );
            }

            var document = PressureRasterTests.Document( prototype with { Id = ShapeId.New( ) } );
            var started = Stopwatch.GetTimestamp( );
            PressureRasterTests.PaintDamaged( painter, output, document, view );
            if ( index >= WarmupBuilds )
            {
                times.Add( Stopwatch.GetElapsedTime( started ).TotalMilliseconds );
            }
        }

        Assert.Equal( (WarmupBuilds + MeasuredBuilds) * (afterWholeOutput ? 2 : 1), painter.PressureRasterBuilds );

        times.Sort( );
        var p95 = times[( int ) Math.Ceiling( times.Count * Percentile ) - 1];

        return new( p95 < MaximumP95Milliseconds, $"A corner image must take under {MaximumP95Milliseconds} ms p95: p95={p95:F3} ms, max={times[^1]:F3} ms" );
    }
}
