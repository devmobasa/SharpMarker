using System.Diagnostics;
using SkiaSharp;
using Wayscriber.Domain;
using Wayscriber.TestSupport;

namespace Wayscriber.Rendering.Tests;

[Collection( "Rendering frame budgets" )]
public sealed class ShapePenBudgetTests
{
    [Theory]
    [InlineData( 2f )]
    [InlineData( 5f / 3f )]
    [Trait( "Category", "Performance" )]
    public void ShapePenFirstFrameIsMeasuredAndLaterStrokesReuseItsNativeRaster( float scale )
    {
        FrameBudget.AssertFits( ( ) => MeasurePooledFirstFrames( scale ) );
    }

    private static FrameBudgetRound MeasurePooledFirstFrames( float scale )
    {
        const double maximumP95Ms = 12;
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        using var target = new SKBitmap( ( int ) MathF.Round( 2304 * scale ), ( int ) MathF.Round( 1296 * scale ), SKColorType.Bgra8888, SKAlphaType.Premul );
        var s = Scenario
            .Start( size: new( 2304, 1296 ) )
            .Key( TestKeys.S );

        composer.Render( target, s.App.Build( ), s.App.State.Viewport, scale );
        var times = new List<double>( );
        long firstBytes = 0;
        for ( var stroke = 0; stroke < 25; stroke++ )
        {
            s
                .Press( 300, 500 )
                .Move( 300.8f, 501 );

            var started = Stopwatch.GetTimestamp( );
            composer.Render( target, s.App.Build( ), s.App.State.Viewport, scale );
            times.Add( Stopwatch.GetElapsedTime( started )
                .TotalMilliseconds );

            if ( stroke == 0 )
            {
                firstBytes = composer.LiveRasterAllocatedBytes;
                Assert.InRange( firstBytes, 1, 64L * 1024 * 1024 );
            }

            Assert.Equal( firstBytes, composer.LiveRasterAllocatedBytes );
            s
                .Key( TestKeys.Escape )
                .Release( );

            composer.Render( target, s.App.Build( ), s.App.State.Viewport, scale );
        }

        var pooled = times
            .Skip( 1 )
            .Order( )
            .ToArray( );

        var p95 = pooled[( int ) Math.Ceiling( pooled.Length * .95 ) - 1];

        return new( p95 < maximumP95Ms,
            $"Shape Pen scale={scale}; first live raster: {firstBytes} bytes, {times[0]:F3} ms; " +
            $"{pooled.Length} reused frames: p95={p95:F3} ms, max={pooled[^1]:F3} ms; budget < {maximumP95Ms} ms p95" );
    }

    [Theory]
    [InlineData( 2f )]
    [InlineData( 5f / 3f )]
    [Trait( "Category", "Performance" )]
    public void TwoThousandPointShapePenStrokeKeepsTailDamageAndMeetsTheFrameBudget( float scale )
    {
        FrameBudget.AssertFits( ( ) => MeasureLongStroke( scale ) );
    }

    private static FrameBudgetRound MeasureLongStroke( float scale )
    {
        const double maximumP95Ms = 12;
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        using var target = new SKBitmap( ( int ) MathF.Round( 2304 * scale ), ( int ) MathF.Round( 1296 * scale ), SKColorType.Bgra8888, SKAlphaType.Premul );
        var s = Scenario
            .Start( size: new( 2304, 1296 ) )
            .Key( TestKeys.S )
            .Press( 300, 500 );

        Point2 Point( int index ) => new( 300 + index * 0.8f, 500 + 200 * MathF.Sin( index / 20f ) );

        for ( var index = 1; index <= 1960; index++ )
        {
            var point = Point( index );
            s.Move( point.X, point.Y );
        }

        composer.Render( target, s.App.Build( ), s.App.State.Viewport, scale );
        var times = new List<double>( );
        var builds = new List<double>( );
        var renders = new List<double>( );
        for ( var index = 1961; index <= 2000; index++ )
        {
            var point = Point( index );
            var started = Stopwatch.GetTimestamp( );
            s.Move( point.X, point.Y );
            s.App.Tell( "Drawing " + index );
            var frame = s.App.Build( );
            var built = Stopwatch.GetTimestamp( );
            builds.Add( Stopwatch.GetElapsedTime( started, built )
                .TotalMilliseconds );

            var result = composer.Render( target, frame, s.App.State.Viewport, scale );
            renders.Add( Stopwatch.GetElapsedTime( built )
                .TotalMilliseconds );

            Assert.False( result.DocumentRepainted );
            times.Add( Stopwatch.GetElapsedTime( started )
                .TotalMilliseconds );

            var area = result.Regions.Sum( region => region.Width * region.Height );
            Assert.True( area < target.Width * ( double ) target.Height * .1, $"Live tail damaged {area} pixels" );
        }

        times.Sort( );
        builds.Sort( );
        renders.Sort( );

        return new( times[37] < maximumP95Ms,
            $"Shape Pen scale={scale}; 40 changing-chrome frames: p95={times[37]:F3} ms, max={times[^1]:F3} ms; " +
            $"build p95={builds[37]:F3}, render p95={renders[37]:F3}; budget < {maximumP95Ms} ms p95" );
    }
}
