using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

public sealed partial class SettingsScreenshotTests
{
    [AvaloniaTheory]
    [InlineData( false, "zoomPillPosition" )]
    [InlineData( true, "zoomPillPosition" )]
    [InlineData( false, "statusBarFontFamily" )]
    [InlineData( true, "statusBarFontFamily" )]
    public async Task ChromeStyleCardsRenderInBothLanguages( bool chinese, string key )
    {
        var text = chinese ? ConfiguratorLanguages.Shipped.Resolve( UiLanguageNames.SimplifiedChinese, new( ) ) : ConfiguratorText.English;
        await SettingsScreenshot.Render( $"settings-chrome-{key}-{text.Language}", async ( window, document ) =>
        {
            window.Width = 1100;
            window.Height = 1100;
            document.Update( config => config with
            {
                Overlay = config.Overlay with
                {
                    StatusBarFontFamily = "Monospace",
                    ZoomPillFontFamily = "Serif",
                    ZoomPillFontSize = 24,
                    ZoomPillPadding = 8,
                    ZoomPillBackground = "#123456",
                    ZoomPillText = "#ffff00"
                }
            } );
            window.Rebuild( );
            EditorTests.OpenSetting( window, ConfiguratorSections.Overlay, key );
            await AboutWindowTests.Settle( );
            var field = AboutWindowTests.Find<Avalonia.Controls.Control>( window, FieldNames.Of( ConfiguratorSections.Overlay, key ) );
            var scroll = field
                .GetVisualAncestors( )
                .OfType<ScrollViewer>( )
                .First( );

            var position = field
                .TranslatePoint( default, scroll )
                .GetValueOrDefault( );

            scroll.Offset = new( scroll.Offset.X, scroll.Offset.Y + position.Y - 100 );
            await AboutWindowTests.Settle( );
        }, text: text );
    }
}
