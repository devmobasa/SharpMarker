using System.Diagnostics;
using SkiaSharp;
using Wayscriber.Domain;

namespace Wayscriber.Rendering.Tests;

[Collection( "Rendering frame budgets" )]
public sealed class RedactionBudgetTests
{
    [Fact]
    [Trait( "Category", "Performance" )]
    public void MovingAShapeAboveABlurReusesTheProcessedPrefixAndMatchesAFreshFrame( )
    {
        FrameBudget.AssertFits( MeasureAboveBlurDrag );
    }

    private static FrameBudgetRound MeasureAboveBlurDrag( )
    {
        const double maximumP95Ms = 12;
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        using var fresh = new FrameComposer( text );
        using var target = new SKBitmap( 1200, 900, SKColorType.Bgra8888, SKAlphaType.Premul );
        using var expected = new SKBitmap( 1200, 900, SKColorType.Bgra8888, SKAlphaType.Premul );
        var viewport = new Viewport( new( 1200, 900 ) );
        var shape = RedactionPaintingTests.Shape( RedactionMode.Blur ) with { Area = new( RedactionAreaKind.Rectangle, new( 900, 700 ) ) };
        var above = RedactionPaintingTests.Box( new( 0, 255, 0 ), new( 100, 100 ), new( 20, 20 ) );
        var unchangedAbove = RedactionPaintingTests.Box( new( 255, 0, 0 ), new( 600, 500 ), new( 20, 20 ) );
        composer.Render( target, ComposerTests.Frame( [shape, above, unchangedAbove] ), viewport );
        var times = new List<double>( );
        for ( var index = 1; index <= 30; index++ )
        {
            var preview = new MoveVisual( new HashSet<ShapeId> { above.Id }, new( index, index ), null );
            var frame = ComposerTests.Frame( [shape, above, unchangedAbove], preview: preview );
            var start = Stopwatch.GetTimestamp( );
            var result = composer.Render( target, frame, viewport );
            times.Add( Stopwatch.GetElapsedTime( start )
                .TotalMilliseconds );

            Assert.Equal( 1, composer.RedactionUsage.Entries );
            Assert.True( result.DocumentRegions.Sum( box => box.Width * box.Height ) < target.Width * target.Height * .1,
                "An edit above an unchanged blur must repaint the edit, not the entire blur." );
        }

        fresh.Render( expected,
            ComposerTests.Frame( [shape, above, unchangedAbove], preview: new MoveVisual( new HashSet<ShapeId> { above.Id }, new( 30, 30 ), null ) ),
            viewport, forceFull: true );

        Assert.Equal( expected.Bytes, target.Bytes );
        var p95 = times
            .Order( )
            .ElementAt( 28 );

        return new( p95 < maximumP95Ms,
            $"Above-only blur drag: p95={p95:F3} ms, max={times.Max( ):F3} ms; budget < {maximumP95Ms} ms p95" );
    }
}
