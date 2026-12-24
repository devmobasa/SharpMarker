using System.Diagnostics;
using SharpMarker.Rendering;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.AotChecks;

/// <summary>
/// The Rendering tests' moving-spotlight frame budgets, timed in this Native AOT build over the same frames and window
/// (<see cref="MovingSpotlight"/>, compiled into both). The tests run under the JIT, which uses every instruction set the machine has; the
/// release binary is compiled for the default baseline, so only an AOT build times what users run.
/// </summary>
internal static class FrameBudgets
{
    private const int Rounds = 3;

    /// <summary>Measures every case, retrying a timing miss up to three rounds as the tests do; returns 0 when every case fits.</summary>
    internal static int Verify( string font )
    {
        var failures = 0;
        foreach ( var (scale, width, height, budget, frozen) in MovingSpotlight.Cases )
        {
            if ( !Fits( font, scale, width, height, budget, frozen ) )
            {
                failures++;
            }
        }

        return failures == 0 ? 0 : 1;
    }

    private static bool Fits( string font, float scale, int width, int height, double budget, bool frozen )
    {
        for ( var round = 1; round <= Rounds; round++ )
        {
            var p95 = MovingSpotlightP95( font, scale, width, height, frozen );
            var fits = p95 < budget;
            Console.WriteLine( $"Native spotlight scale={scale:0.###} {width}x{height} frozen={frozen}: p95 {p95:F3} ms, budget < {budget} ms, " +
                               $"round {round}{(fits ? "" : " missed")}" );

            if ( fits )
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Times the measured window. A frame that repaints more than the lens is a failure, not a timing miss, and so is a window the sampler
    /// crossed without its vector columns after the warm-up: scalar sampling gives the same pixels and could still fit the budget on a fast
    /// machine.
    /// </summary>
    private static double MovingSpotlightP95( string font, float scale, int width, int height, bool frozen )
    {
        using var text = new SkiaTextLayoutEngine( File.ReadAllBytes( font ) );
        var image = MovingSpotlight.Desktop( width, height, frozen );
        using var composer = new FrameComposer( text, _ => image );
        using var target = new SKBitmap( ( int ) MathF.Round( width * scale ), ( int ) MathF.Round( height * scale ), SKColorType.Bgra8888,
            SKAlphaType.Premul );

        var viewport = MovingSpotlight.View( width, height, frozen );
        var frames = MovingSpotlight.Frames( viewport.Size, frozen );
        var times = new double[MovingSpotlight.MeasuredFrames];
        var vectorPixels = 0L;
        for ( var index = 0; index < frames.Length; index++ )
        {
            // Counted from the first timed frame: vector work during the warm-up proves nothing about the frames that are timed.
            if ( index == MovingSpotlight.WarmupFrames )
            {
                vectorPixels = VectorWork.SpotlightPixels;
            }

            var started = Stopwatch.GetTimestamp( );
            var result = composer.Render( target, frames[index], viewport, scale );
            if ( index < MovingSpotlight.WarmupFrames )
            {
                continue;
            }

            times[index - MovingSpotlight.WarmupFrames] = Stopwatch.GetElapsedTime( started ).TotalMilliseconds;
            if ( !IsWithinTheLens( result, scale ) )
            {
                throw new InvalidOperationException( $"A moving spotlight frame repainted beyond its lens: {result}" );
            }
        }

        if ( VectorWork.SpotlightPixels == vectorPixels )
        {
            throw new InvalidOperationException( "The spotlight sampler took its scalar path: no timed frame sampled pixels with vector columns." );
        }

        return MovingSpotlight.P95( times );
    }

    /// <summary>Whether the frame repainted the lens and nothing else: no document repaint, damage no wider or taller than the lens.</summary>
    private static bool IsWithinTheLens( FrameResult result, float scale )
    {
        var side = MovingSpotlight.MaximumDamageSide( scale );

        return !result.DocumentRepainted && result.DeviceDamage is { } damage && damage.Width <= side && damage.Height <= side;
    }
}
