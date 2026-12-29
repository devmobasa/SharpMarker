using SkiaSharp;
using Wayscriber.Config;
using Wayscriber.Rendering.Painters;
using Wayscriber.TestSupport;

namespace Wayscriber.Rendering.Tests;

[Collection( "Rendering frame budgets" )]
public sealed class ToolbarScaleBudgetTests
{
    private const int WarmupPaints = 100;

    private const int MeasuredPaints = 200;

    [Theory]
    [InlineData( 0.5f )]
    [InlineData( 1.5f )]
    [InlineData( 2f )]
    public void ScalingAddsNoPaintAllocationsToAWarmedStyleStrip( float scale )
    {
        // Compare in the same exclusive lane as the frame budgets. A paint object made per node and frame would add far more than
        // the 2% allowed here.
        var baseline = PaintAllocations( 1 );
        var scaled = PaintAllocations( scale );
        Assert.True( scaled <= baseline + baseline / 50, $"Scaled painting allocated {scaled} bytes; unscaled painting allocated {baseline} bytes." );
    }

    private static long PaintAllocations( float scale )
    {
        var output = ToolbarScalePaintingTests.Output;
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var painter = new ChromePainter( text );
        using var pixels = new SKBitmap( ( int ) output.Width, ( int ) output.Height );
        using var canvas = new SKCanvas( pixels );
        canvas.Scale( scale );
        var app = new InteractionController( new AppConfig { Toolbar = new( ) { Scale = scale, IdleFade = false } },
            new ManualTimeProvider( ), text, new( 3840, 2160 ) );
        var nodes = app.Build( ).Where( node => node.Key.Owner.StartsWith( "toolbar:", StringComparison.Ordinal ) ).ToArray( );
        for ( var index = 0; index < WarmupPaints; index++ )
        {
            foreach ( var node in nodes )
            {
                painter.Paint( canvas, node );
            }
        }

        return AllocationMeasurement.Minimum( ( ) =>
        {
            for ( var index = 0; index < MeasuredPaints; index++ )
            {
                foreach ( var node in nodes )
                {
                    painter.Paint( canvas, node );
                }
            }
        } );
    }
}
