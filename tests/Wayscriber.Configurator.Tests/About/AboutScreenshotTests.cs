using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Wayscriber.Config;

namespace Wayscriber.Configurator.Tests;

/// <summary>
/// Renders the About window's states with Skia at whole and fractional scales. With <c>WAYSCRIBER_SCREENSHOT_OUTPUT</c> set,
/// each frame is also saved there as a PNG for the demo gallery.
/// </summary>
public sealed class AboutScreenshotTests
{
    [AvaloniaTheory]
    [InlineData( "normal", 1.0 )]
    [InlineData( "normal", 2.0 )]
    [InlineData( "normal", 5.0 / 3 )]
    [InlineData( "copied", 1.0 )]
    [InlineData( "copied", 2.0 )]
    [InlineData( "unavailable", 1.0 )]
    [InlineData( "unavailable", 2.0 )]
    [InlineData( "focus", 1.0 )]
    [InlineData( "focus", 2.0 )]
    public async Task EachStateRendersTheWholeCardAtTheScale( string state, double scale )
    {
        var build = state == "unavailable" ? BuildInfo.Parse( "0.1.0" ) : AboutWindowTests.Build;
        var window = new AboutWindow( build, null, TimeSpan.FromMinutes( 1 ), text: ConfiguratorText.English );
        window.SetRenderScaling( scale );
        AboutWindowTests.Open( window );
        try
        {
            if ( state == "copied" )
            {
                AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, AboutNames.CopyDetails ) );
            }

            if ( state == "focus" )
            {
                window.KeyPress( Key.Tab, RawInputModifiers.None, PhysicalKey.Tab, null );
                window.KeyPress( Key.Tab, RawInputModifiers.None, PhysicalKey.Tab, null );
                var focused = AboutWindowTests.Find<Button>( window, AboutNames.CopyVersion );
                Assert.True( focused.IsFocused );
                Assert.Contains( ":focus-visible", focused.Classes );
                var ring = focused
                    .GetVisualDescendants( )
                    .OfType<Border>( )
                    .Single( child => child.Name == "PART_FocusRing" );

                Assert.Equal( CompanionTheme.Brushes.Focus, ring.BorderBrush );
            }

            await AboutWindowTests.Settle( );
            if ( state == "copied" )
            {
                await Task.Delay( 300, TestContext.Current.CancellationToken );
            }

            AvaloniaHeadlessPlatform.ForceRenderTimerTick( 3 );
            using var frame = window.CaptureRenderedFrame( )!;

            Assert.Equal( AboutWindow.WindowWidth * scale, frame.PixelSize.Width, 1.0 );
            Assert.Equal( window.Bounds.Height * scale, frame.PixelSize.Height, 1.0 );
            Save( frame, state, scale );
        }
        finally
        {
            window.Close( );
        }
    }

    [AvaloniaFact]
    public async Task SettingsShowsItsAboutButton( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-next-settings-about-shot-" );
        try
        {
            var paths = new AppPaths( root.FullName, root.FullName, root.FullName, root.FullName );
            var document = new ConfigurationDocument( new( paths ) );
            await document.LoadAsync( );
            var window = new EditorWindow( document, text: ConfiguratorText.English );
            window.Show( );
            window.UpdateLayout( );
            try
            {
                var about = AboutWindowTests.Find<Button>( window, EditorNames.About );
                Assert.Equal( "About Wayscriber", about.Content );
                Assert.True( about.IsEffectivelyVisible );
                await AboutWindowTests.Settle( );
                AvaloniaHeadlessPlatform.ForceRenderTimerTick( 3 );
                using var frame = window.CaptureRenderedFrame( )!;
                Save( frame, "settings-about-button", 1 );
            }
            finally
            {
                window.Close( );
            }
        }
        finally
        {
            root.Delete( true );
        }
    }

    internal static void Save( Bitmap frame, string state, double scale )
    {
        if ( Environment.GetEnvironmentVariable( "WAYSCRIBER_SCREENSHOT_OUTPUT" ) is not { Length: > 0 } folder )
        {
            return;
        }

        Directory.CreateDirectory( folder );
        frame.Save( Path.Combine( folder, FileName( state, scale ) ), PngBitmapEncoderOptions.Default );
    }

    internal static string FileName( string state, double scale )
    {
        var suffix = scale switch
        {
            1 => "1x",
            2 => "2x",
            _ => "5-3x"
        };

        return (state.StartsWith( "settings", StringComparison.Ordinal ) ? state : "about-" + state) + "-" + suffix + ".png";
    }
}
