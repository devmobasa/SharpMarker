using System.Diagnostics;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

/// <summary>
/// A moving magnifier repaints only the lens, never the document, within the frame budget. These time it under the JIT;
/// SharpMarker.AotChecks times the same frames in a Native AOT build (<see cref="MovingSpotlight"/>).
/// </summary>
[Collection( "Rendering frame budgets" )]
public sealed class SpotlightBudgetTests
{
    public static TheoryData<float, int, int, double, bool> Cases( ) => new( MovingSpotlight.Cases );

    [Theory]
    [MemberData( nameof( Cases ) )]
    [Trait( "Category", "Performance" )]
    public void MovingMagnificationFitsTheExistingFrameBudget( float scale, int width, int height, double budget, bool frozen )
    {
        FrameBudget.AssertFits( ( ) => MeasureMovingMagnification( scale, width, height, budget, frozen ) );
    }

    private static FrameBudgetRound MeasureMovingMagnification( float scale, int width, int height, double budget, bool frozen )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        var image = MovingSpotlight.Desktop( width, height, frozen );
        using var composer = new FrameComposer( text, _ => image );
        using var target = new SKBitmap( ( int ) MathF.Round( width * scale ), ( int ) MathF.Round( height * scale ),
            SKColorType.Bgra8888, SKAlphaType.Premul );

        var viewport = MovingSpotlight.View( width, height, frozen );
        var frames = MovingSpotlight.Frames( viewport.Size, frozen );
        var times = new double[MovingSpotlight.MeasuredFrames];
        var lastResult = string.Empty;
        for ( var index = 0; index < frames.Length; index++ )
        {
            var started = Stopwatch.GetTimestamp( );
            var result = composer.Render( target, frames[index], viewport, scale );
            if ( index >= MovingSpotlight.WarmupFrames )
            {
                times[index - MovingSpotlight.WarmupFrames] = Stopwatch.GetElapsedTime( started ).TotalMilliseconds;
                Assert.False( result.DocumentRepainted );
                var damage = Assert.NotNull( result.DeviceDamage );
                Assert.InRange( damage.Width, 0, MovingSpotlight.MaximumDamageSide( scale ) );
                Assert.InRange( damage.Height, 0, MovingSpotlight.MaximumDamageSide( scale ) );
            }

            if ( index == frames.Length - 1 )
            {
                lastResult = result.ToString( );
            }
        }

        var p95 = MovingSpotlight.P95( times );

        return new( p95 < budget,
            $"Spotlight scale={scale}, frozen={frozen}: p95={p95:F3} ms, max={times.Max( ):F3} ms; budget < {budget} ms p95; {lastResult}" );
    }
}
