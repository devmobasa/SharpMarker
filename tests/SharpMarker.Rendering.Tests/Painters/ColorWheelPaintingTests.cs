using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Rendering.Painters;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

/// <summary>
/// The colour picker's wheel images are kept per lightness step and pixel size, so dragging hue or chroma reuses one; repainting the picker
/// while they change allocates little; and a colour hard to see on the board shows its warning dot and the picker's hint. With
/// WAYSCRIBER_SCREENSHOT_OUTPUT set the hint's frame is also written.
/// </summary>
public sealed class ColorWheelPaintingTests
{
    private const int Side = 160;

    private const int WarmupPaints = 10;

    private const int MeasuredPaints = 30;

    /// <summary>Thirty repaints of the picker: shaders and text, nowhere near a wheel image's pixels (100 KB at this size).</summary>
    private const long RepaintBudgetBytes = 64 * 1024;

    [Fact]
    public void OneImageServesALightnessStepAndASize( )
    {
        using var wheels = new ChromaWheelImages( );

        var first = wheels.Image( 0.6, Side );

        Assert.Same( first, wheels.Image( 0.6, Side ) );
        Assert.Same( first, wheels.Image( 0.6 + 0.4 / ChromaWheel.LightnessSteps, Side ) );
        Assert.NotSame( first, wheels.Image( 0.7, Side ) );
        Assert.NotSame( first, wheels.Image( 0.6, Side * 2 ) );
        Assert.Equal( Side, first.Width );
    }

    [Fact]
    public void ARecentStepIsKeptAndAnOldOneIsPaintedAgain( )
    {
        using var wheels = new ChromaWheelImages( );
        var first = wheels.Image( 0.1, Side );
        var second = wheels.Image( 0.2, Side );

        Assert.Same( first, wheels.Image( 0.1, Side ) );
        foreach ( var lightness in new[] { 0.3, 0.4, 0.5, 0.6 } )
        {
            wheels.Image( lightness, Side );
        }

        Assert.NotSame( second, wheels.Image( 0.2, Side ) );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void RepaintingThePickerAsHueAndChromaChangeAllocatesLittle( bool light )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var painter = new ChromePainter( text ) { Light = light };
        using var pixels = new SKBitmap( 800, 800 );
        using var canvas = new SKCanvas( pixels );
        var nodes = Enumerable
            .Range( 0, MeasuredPaints )
            .Select( index => PickerNode( new Oklch( 0.6, 0.02 + index * 0.004, index * 12 ) ) )
            .ToArray( );

        for ( var index = 0; index < WarmupPaints; index++ )
        {
            painter.Paint( canvas, nodes[index] );
        }

        var bytes = AllocationMeasurement.Minimum( ( ) =>
        {
            foreach ( var node in nodes )
            {
                painter.Paint( canvas, node );
            }
        } );

        Assert.True( bytes < RepaintBudgetBytes, $"{MeasuredPaints} picker repaints allocated {bytes} bytes." );
    }

    /// <summary>The button's dot follows the colour kept; while the picker is open again, its hint says the same under the preview.</summary>
    [Fact]
    public void YellowPenOnTheWhiteboardShowsTheWarningDotAndThePickersHint( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        var s = Scenario
            .Start( size: new( 960, 720 ) )
            .Command( CommandNames.ToggleWhiteboard )
            .Command( CommandNames.EnterPenMode );

        var chip = s
            .App.Build( )
            .Single( node => node.Key.Owner == "toolbar:picker" ).Bounds;

        s
            .Press( chip.Center.X, chip.Center.Y )
            .Release( )
            .Key( TestKeys.CtrlA )
            .Text( "#FFD60A" )
            .Key( TestKeys.Enter )
            .Press( chip.Center.X, chip.Center.Y )
            .Release( );

        var nodes = s.App.Build( );
        using var target = new SKBitmap( 960, 720, SKColorType.Bgra8888, SKAlphaType.Premul );
        composer.Render( target, nodes, s.App.State.Viewport, 1 );
        Save( target );

        var hint = nodes
            .Single( node => node.Key.Owner == "picker:warning" ).Bounds;

        Assert.True( HasWarningDot( target, chip ), "The colour button shows no warning dot." );
        Assert.True( HasWarningDot( target, hint ), "The picker's hint shows no warning dot." );
    }

    internal static DisplayNode PickerNode( Oklch shade ) => new( new( NodeLayer.Overlay, "picker", 0 ), new( 100, 100, 400, 600 ), NodeSpace.Screen,
        new ColorPickerVisual( new( 200, 20, 80 ), shade.ToRgba( ), "#000000" )
        {
            Shade = shade,
            Labels = new( "Color", "Original", "Preview", "Lightness", "Chroma", "Hue", "Opacity" ),
            Readouts = new( "60%", "0.100", "120°", "100%" )
        } );

    private static bool HasWarningDot( SKBitmap pixels, Rect2 area )
    {
        for ( var y = ( int ) area.Top; y < ( int ) area.Bottom; y++ )
        {
            for ( var x = ( int ) area.Left; x < ( int ) area.Right; x++ )
            {
                if ( pixels.GetPixel( x, y ) is { Red: > 230, Green: > 100 and < 160, Blue: < 70 } )
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static void Save( SKBitmap target )
    {
        if ( Environment.GetEnvironmentVariable( "WAYSCRIBER_SCREENSHOT_OUTPUT" ) is not { } folder )
        {
            return;
        }

        Directory.CreateDirectory( folder );
        using var encoded = target.Encode( SKEncodedImageFormat.Png, 100 );
        File.WriteAllBytes( Path.Combine( folder, "picker-readable-hint.png" ), encoded.ToArray( ) );
    }
}
