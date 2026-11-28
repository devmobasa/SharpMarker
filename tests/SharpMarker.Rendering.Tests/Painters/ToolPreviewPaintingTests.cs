using SharpMarker.Config;
using SharpMarker.Rendering.Painters;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

/// <summary>The tool preview bubble beside the pointer: its pixels at each scale, and a repaint that allocates nothing.</summary>
public sealed class ToolPreviewPaintingTests
{
    private const int OutputSize = 96;

    private const int WarmupPaints = 100;

    private const int MeasuredPaints = 200;

    [Theory]
    [InlineData( 1f, "1" )]
    [InlineData( 2f, "2" )]
    [InlineData( 5f / 3f, "fractional" )]
    public void ThePensBubbleHasStablePixels( float scale, string suffix )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var painter = new ChromePainter( text );
        using var pixels = new SKBitmap( ( int ) MathF.Ceiling( OutputSize * scale ), ( int ) MathF.Ceiling( OutputSize * scale ) );
        using var canvas = new SKCanvas( pixels );
        canvas.Clear( SKColors.White );
        canvas.Scale( scale );
        var node = Node( Hovering( CommandNames.EnterPenMode ) );
        painter.Paint( canvas, node );

        // The dot is the pen's red, ringed light, beside a light icon on the dark plate.
        var dot = At( pixels, scale, node.Bounds.Left + 6 + 12 + 4 + 3, node.Bounds.Center.Y );
        Assert.True( dot.Red > 200 && dot.Green < 100, dot.ToString( ) );
        GoldenTests.Compare( "tool-preview-" + suffix + ".png", pixels );
    }

    [Fact]
    public void TheEraserShowsANeutralDot( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var painter = new ChromePainter( text );
        using var pixels = new SKBitmap( OutputSize, OutputSize );
        using var canvas = new SKCanvas( pixels );
        canvas.Clear( SKColors.Black );
        var node = Node( Hovering( CommandNames.EnterObjectEraserMode ) );
        var visual = Assert.IsType<ToolPreviewVisual>( node.Payload );
        painter.Paint( canvas, node );

        var dot = At( pixels, 1, node.Bounds.Left + 6 + 12 + 4 + visual.DotDiameter / 2, node.Bounds.Center.Y );
        Assert.True( dot.Red > 230 && dot.Green > 230 && dot.Blue > 230, dot.ToString( ) );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void RepaintingTheBubbleDoesNotAllocate( bool light )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var painter = new ChromePainter( text ) { Light = light };
        using var pixels = new SKBitmap( OutputSize, OutputSize );
        using var canvas = new SKCanvas( pixels );
        var node = Node( Hovering( CommandNames.EnterPenMode ) );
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

    private static Scenario Hovering( string tool ) => Scenario
        .Start( new AppConfig { Toolbar = new ToolbarConfig { ShowToolPreview = true, Visible = false } }, size: new( OutputSize, OutputSize ) )
        .Command( tool )
        .Move( 10, 20 );

    private static DisplayNode Node( Scenario s ) => Assert.Single( s
        .App.Build( )
        .Where( node => node.Key.Owner == "tool-preview" ) );

    private static SKColor At( SKBitmap pixels, float scale, float x, float y ) => pixels.GetPixel( ( int ) (x * scale), ( int ) (y * scale) );
}
