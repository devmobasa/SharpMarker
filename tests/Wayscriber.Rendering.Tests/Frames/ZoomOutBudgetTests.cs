using System.Collections.Immutable;
using System.Diagnostics;
using SkiaSharp;
using Wayscriber.Domain;
using Wayscriber.TestSupport;

namespace Wayscriber.Rendering.Tests;

[Collection( "Rendering frame budgets" )]
public sealed class ZoomOutBudgetTests
{
    private const int LargeWidth = 1920;

    private const int LargeHeight = 1080;

    private const int StrokesPerPage = 2000;

    private const int GestureFrames = 20;

    // Measured 0.22 to 0.30; 0.53 when every frame paints all that the first kept pixels leave uncovered, and up to 0.73 with every shape.
    private const double MostOfAPage = 0.45;

    /// <summary>
    /// A frame of a zoom out takes less than painting the page whole, which is what the gesture is transformed to avoid, on a page that is as full
    /// around the kept pixels as within them.
    /// </summary>
    [Fact]
    [Trait( "Category", "Performance" )]
    public void AZoomOutPaintsLittleOfTheDocument( )
    {
        FrameBudget.AssertFits( MeasureZoomOut );
    }

    private static FrameBudgetRound MeasureZoomOut( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        using var target = new SKBitmap( LargeWidth, LargeHeight, SKColorType.Bgra8888, SKAlphaType.Premul );
        var frame = ComposerTests.Frame( ManyStrokes( ) );
        var centre = new Point2( LargeWidth / 2f, LargeHeight / 2f );
        var settled = new Viewport( new( LargeWidth, LargeHeight ) );

        double Time( Viewport view, bool zooming )
        {
            var started = Stopwatch.GetTimestamp( );
            composer.Render( target, frame, view, transientView: zooming, forceFull: !zooming );

            return Stopwatch.GetElapsedTime( started ).TotalMilliseconds;
        }

        Time( settled, zooming: false );
        var whole = Median( [.. Enumerable.Range( 0, 5 ).Select( _ => Time( settled, zooming: false ) )] );
        Time( settled.ZoomAt( 2, centre ), zooming: false );
        var gesture = new List<double>( );
        for ( var step = 1; step <= GestureFrames; step++ )
        {
            gesture.Add( Time( settled.ZoomAt( 2 - step / ( float ) GestureFrames, centre ), zooming: true ) );
        }

        var frameTime = Median( gesture );
        var ratio = frameTime / whole;

        return new( ratio < MostOfAPage, $"a zoom frame {frameTime:F1} ms, a page {whole:F1} ms, ratio {ratio:F2}, budget < {MostOfAPage}" );
    }

    private static double Median( List<double> times ) => times
        .Order( )
        .ElementAt( times.Count / 2 );

    private static ImmutableArray<Shape> ManyStrokes( )
    {
        var random = new Random( 1 );

        return
        [
            .. Enumerable
                .Range( 0, StrokesPerPage )
                .Select( _ => new Point2( random.Next( LargeWidth ), random.Next( LargeHeight ) ) )
                .Select( from => RedactedShapes.Stroke( from, new( from.X + 200, from.Y + 40 ), RedactedShapes.Dark ) )
        ];
    }
}
