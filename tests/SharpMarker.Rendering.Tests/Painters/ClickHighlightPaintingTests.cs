using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Rendering.Painters;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

public sealed class ClickHighlightPaintingTests
{
    private const int OutputSize = 400;

    private const int WarmupPaints = 100;

    private const int MeasuredPaints = 200;

    [Theory]
    [InlineData( 1f, "1" )]
    [InlineData( 2f, "2" )]
    [InlineData( 5f / 3f, "fractional" )]
    public void ConfiguredRingsHaveStablePixelsAndFadeBothColors( float scale, string suffix )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var painter = new ChromePainter( text );
        using var pixels = new SKBitmap( ( int ) MathF.Ceiling( OutputSize * scale ), ( int ) MathF.Ceiling( OutputSize * scale ) );
        using var canvas = new SKCanvas( pixels );
        canvas.Clear( );
        canvas.Scale( scale );
        var s = Ring( );
        s.Advance( 500 );
        painter.Paint( canvas, Node( s ) );

        // At half life the 128-alpha fill becomes 64, and the opaque outline becomes 128.
        Assert.InRange( At( pixels, scale, 200, 200 ).Alpha, ( byte ) 63, ( byte ) 65 );
        var outline = At( pixels, scale, 252, 200 );
        Assert.InRange( outline.Alpha, ( byte ) 127, ( byte ) 129 );
        Assert.InRange( outline.Red, ( byte ) 254, byte.MaxValue );
        Assert.Equal( 0, At( pixels, scale, 257, 200 ).Alpha );
        GoldenTests.Compare( "click-highlight-" + suffix + ".png", pixels );
    }

    [Fact]
    public void RepaintingConfiguredClickRingsDoesNotAllocate( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var painter = new ChromePainter( text );
        using var pixels = new SKBitmap( OutputSize, OutputSize );
        using var canvas = new SKCanvas( pixels );
        var node = Node( Ring( ) );
        for ( var index = 0; index < WarmupPaints; index++ )
        {
            painter.Paint( canvas, node );
        }

        var bytes = AllocationMeasurement.Minimum( ( ) =>
        {
            for ( var index = 0; index < MeasuredPaints; index++ )
            {
                painter.Paint( canvas, node );
            }
        } );

        Assert.Equal( 0, bytes );
    }

    private static Scenario Ring( ) => Scenario
        .Start( new( )
        {
            ClickHighlight = new( )
            {
                Enabled = true,
                Radius = 80,
                OutlineThickness = 12,
                DurationMs = 1000,
                FillColor = "#0080ff80",
                OutlineColor = "#ff4000ff"
            }
        } )
        .Press( 200, 200 )
        .Release( );

    private static DisplayNode Node( Scenario s ) => Assert.Single( s
        .App.Build( )
        .Where( node => node.Key.Owner == "click" ) );

    private static SKColor At( SKBitmap pixels, float scale, int x, int y ) => pixels.GetPixel( ( int ) (x * scale), ( int ) (y * scale) );
}
