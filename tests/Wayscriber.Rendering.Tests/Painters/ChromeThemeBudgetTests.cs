using SkiaSharp;
using Wayscriber.Domain;
using Wayscriber.Rendering.Painters;

namespace Wayscriber.Rendering.Tests;

/// <summary>
/// Allocation comparisons on non-zero SkiaSharp batches run in the exclusive lane so concurrent handle-table growth on other threads does not
/// skew thread-local byte counts.
/// </summary>
[Collection( "Rendering frame budgets" )]
public sealed class ChromeThemeBudgetTests
{
    [Theory]
    [InlineData( "regions" )]
    [InlineData( "tool-preview" )]
    [InlineData( "notice-buttons" )]
    [InlineData( "toolbar-popup" )]
    public void RepaintingNewLightChromeKeepsTheDarkAllocationCost( string name )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var painter = new ChromePainter( text );
        var (frame, size) = ChromeThemePaintingTests.ThemeModel( name, text );
        using var pixels = new SKBitmap( ( int ) size.Width, ( int ) size.Height );
        using var canvas = new SKCanvas( pixels );
        DisplayNode[] nodes = [.. frame.Where( node => node.Key.Layer > NodeLayer.Document && node.Payload is not LoupeVisual )];
        Assert.NotEmpty( nodes );
        var dark = WarmedPaintBytes( painter, canvas, nodes );
        painter.Light = true;
        var light = WarmedPaintBytes( painter, canvas, nodes );

        Assert.Equal( dark, light );
        if ( name is "regions" or "tool-preview" )
        {
            Assert.Equal( 0, light );
        }
    }

    private static long WarmedPaintBytes( ChromePainter painter, SKCanvas canvas, DisplayNode[] nodes )
    {
        for ( var index = 0; index < ChromeThemePaintingTests.WarmupPaints; index++ )
        {
            ChromeThemePaintingTests.PaintAll( painter, canvas, nodes );
        }

        return AllocationMeasurement.Minimum( ( ) =>
        {
            for ( var index = 0; index < ChromeThemePaintingTests.MeasuredPaints; index++ )
            {
                ChromeThemePaintingTests.PaintAll( painter, canvas, nodes );
            }
        } );
    }
}
