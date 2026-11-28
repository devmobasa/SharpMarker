using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

/// <summary>
/// The colour picker's footer paints Revert and Done as buttons: Revert dark red with red text, Done green. With
/// WAYSCRIBER_SCREENSHOT_OUTPUT set it also writes the frame.
/// </summary>
public sealed class PickerFooterScreenshots
{
    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void RevertBecomesRedOnlyAfterAChangeAndDoneStaysGreen( bool changed )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        var s = Scenario.Start( size: new( 960, 720 ) );
        s.App.OpenColorPicker( );
        if ( changed )
        {
            s.Text( "#126CB2" );
        }

        var nodes = s.App.Build( );
        using var target = new SKBitmap( 960, 720, SKColorType.Bgra8888, SKAlphaType.Premul );
        composer.Render( target, nodes, s.App.State.Viewport, 1 );
        if ( Environment.GetEnvironmentVariable( "WAYSCRIBER_SCREENSHOT_OUTPUT" ) is { } folder )
        {
            Directory.CreateDirectory( folder );
            using var encoded = target.Encode( SKEncodedImageFormat.Png, 100 );
            File.WriteAllBytes( Path.Combine( folder, changed ? "picker-footer-changed.png" : "picker-footer-unchanged.png" ), encoded.ToArray( ) );
        }

        var revert = nodes.Single( node => node.Key.Owner == "picker:revert" ).Bounds;

        var done = nodes.Single( node => node.Key.Owner == "picker:done" ).Bounds;

        var plate = target.GetPixel( ( int ) revert.Left + 4, ( int ) revert.Center.Y );
        if ( changed )
        {
            Assert.True( plate.Red > plate.Green + 20 && plate.Red > plate.Blue + 10, $"Changed Revert should be reddish, not {plate}" );
        }
        else
        {
            Assert.True( plate.Red < plate.Green + 20, $"Unchanged Revert should be dim, not {plate}" );
        }

        var green = target.GetPixel( ( int ) done.Left + 4, ( int ) done.Center.Y );
        Assert.True( green.Green > green.Red + 50 && green.Green > green.Blue + 30, $"Done's plate is green, not {green}" );
    }
}
