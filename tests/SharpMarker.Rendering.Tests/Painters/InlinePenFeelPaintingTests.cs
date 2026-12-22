using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Rendering.Painters;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

[Collection( "Rendering frame budgets" )]
[Trait( "Category", "WindowsKnownFailure" )]
public sealed class InlinePenFeelPaintingTests
{
    private const int WarmupPaints = 100;

    private const int MeasuredPaints = 200;

    /// <summary>
    /// The pixels that may differ on macOS and Windows. A thousandth of the picture (921) was enough on macOS before the button that saves a
    /// style brought its words. They lie in three tiles, and the worst tile of the picture has 129 such pixels there.
    /// </summary>
    private const int ForeignPixels = 1400;

    [Theory]
    [InlineData( ToolbarStrokeControls.Meter, false )]
    [InlineData( ToolbarStrokeControls.Meter, true )]
    [InlineData( ToolbarStrokeControls.Stepper, false )]
    [InlineData( ToolbarStrokeControls.Stepper, true )]
    public void BothInlineModesHaveStablePixelsInBothThemesAndWarmedRepaintingDoesNotAllocate( ToolbarStrokeControls mode, bool light )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text, lightChrome: ( ) => light );
        var size = new Size2( 1920, 480 );
        var s = Scenario.Start( new AppConfig { Toolbar = new( ) { StrokeControls = mode, Scale = 1 } }, size: size )
            .Command( CommandNames.ToggleShapePen );

        var frame = s.App.Build( );
        var controls = frame.Where( node => node.Payload is WidgetVisual { Slider.Presentation: not SliderPresentation.Track } ).ToArray( );
        Assert.Equal( 2, controls.Length );
        using var pixels = new SKBitmap( ( int ) size.Width, ( int ) size.Height, SKColorType.Rgba8888, SKAlphaType.Premul );
        composer.Render( pixels, frame, new( size ) );
        GoldenTests.Compare( "pen-feel-inline-" + mode + "-" + light + ".png", pixels, ForeignPixels );

        using var painter = new ChromePainter( text ) { Light = light };
        using var canvas = new SKCanvas( pixels );
        for ( var index = 0; index < WarmupPaints; index++ )
        {
            Paint( painter, canvas, controls );
        }

        var allocated = AllocationMeasurement.Minimum( ( ) =>
        {
            for ( var index = 0; index < MeasuredPaints; index++ )
            {
                Paint( painter, canvas, controls );
            }
        } );

        Assert.Equal( 0, allocated );
    }

    private static void Paint( ChromePainter painter, SKCanvas canvas, DisplayNode[] nodes )
    {
        foreach ( var node in nodes )
        {
            painter.Paint( canvas, node );
        }
    }
}
