using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Media.Imaging;
using Avalonia.VisualTree;

namespace SharpMarker.Configurator.Tests;

/// <summary>
/// Shared scale handling for the Settings screenshot tests. Every state renders at 1x and 2x. A few key states also render at the
/// fractional 5/3 scale: a page, the search results, the Keybindings page and the Presets and colours page.
/// </summary>
internal static class ScreenshotScales
{
    private const double Whole = 1.0;

    private const double Double = 2.0;

    private const double Fractional = 5.0 / 3;

    private const double WrapToleranceDips = 0.5;

    private const double FrameToleranceDips = 1.0;

    private static readonly HashSet<string> FractionalStates =
    [
        "settings-interface",
        "settings-drawing",
        "settings-state-search",
        "settings-keybindings",
        "settings-presets-page"
    ];

    /// <summary>The scales a named state renders at, in order.</summary>
    internal static IReadOnlyList<double> For( string name ) => FractionalStates.Contains( name ) ? [Whole, Double, Fractional] : [Whole, Double];

    /// <summary>
    /// Renders at each scale, checks both the frame and preview bitmap sizes, and checks that wrapped text fits.
    /// Saves each frame when <c>WAYSCRIBER_SCREENSHOT_OUTPUT</c> is set.
    /// </summary>
    internal static async Task CaptureAll( Window window, string name, List<string>? exportNames = null )
    {
        foreach ( var scale in For( name ) )
        {
            window.SetRenderScaling( scale );
            window.UpdateLayout( );
            await AboutWindowTests.Settle( );
            AvaloniaHeadlessPlatform.ForceRenderTimerTick( 3 );
            using var frame = window.CaptureRenderedFrame( )!;

            Assert.Equal( window.Bounds.Width * scale, frame.PixelSize.Width, FrameToleranceDips );
            Assert.Equal( window.Bounds.Height * scale, frame.PixelSize.Height, FrameToleranceDips );
            AssertPreviewSizes( window, scale );
            Assert.DoesNotContain( window
                    .GetVisualDescendants( )
                    .OfType<TextBlock>( ),
                text => IsClipped( text ) );

            if ( exportNames is not null )
            {
                exportNames.Add( AboutScreenshotTests.FileName( name, scale ) );
            }
            else
            {
                AboutScreenshotTests.Save( frame, name, scale );
            }
        }
    }

    private static void AssertPreviewSizes( Window window, double scale )
    {
        var previews = window
            .GetVisualDescendants( )
            .OfType<StylePreviewImage>( );
        foreach ( var image in previews )
        {
            if ( !image.IsInViewport )
            {
                continue;
            }

            var bitmap = Assert.IsType<WriteableBitmap>( image.Source );
            Assert.Equal( Math.Ceiling( image.Bounds.Width ) * scale, bitmap.PixelSize.Width, FrameToleranceDips );
            Assert.Equal( Math.Ceiling( image.Bounds.Height ) * scale, bitmap.PixelSize.Height, FrameToleranceDips );
        }
    }

    /// <summary>A wrapping text given less height than it asked for; the size it asks for includes its margin, which is not clipped.</summary>
    private static bool IsClipped( TextBlock text ) =>
        text is { IsEffectivelyVisible: true, TextWrapping: Avalonia.Media.TextWrapping.Wrap } &&
        text.DesiredSize.Height - text.Margin.Top - text.Margin.Bottom > text.Bounds.Height + WrapToleranceDips;
}
