using Avalonia.Headless.XUnit;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Services.Styles;

namespace SharpMarker.Configurator.Tests;

public sealed partial class SettingsScreenshotTests
{
    [AvaloniaTheory]
    [InlineData( "drawing-preview" )]
    [InlineData( "drawing-preview-warning" )]
    [InlineData( "presets-previews" )]
    [InlineData( "presets-redaction-previews" )]
    [InlineData( "presets-redaction-previews-zh" )]
    public async Task LiveStylePreviewsRenderAtBothScales( string state )
    {
        if ( state is "presets-previews" or "presets-redaction-previews" or "presets-redaction-previews-zh" )
        {
            var text = ConfiguratorText.English;
            if ( state == "presets-redaction-previews-zh" )
            {
                text = ConfiguratorLanguages.Shipped.Resolve( UiLanguageNames.SimplifiedChinese, new( ) );
            }

            await PresetsTestHost.Run( async host =>
            {
                host.Window.Height = 2300;
                host.Window.UpdateLayout( );
                await AboutWindowTests.Settle( );
                await ScreenshotScales.CaptureAll( host.Window, state );
            }, seed: state == "presets-previews" ? PresetsTestHost.Seeded( ) : RedactionPresets( ), text: text,
                initialConfig: state == "presets-previews" ? null : new AppConfig { Drawing = new( ) { StrokeHalo = StrokeHalo.On } } );

            return;
        }

        await SettingsScreenshot.Render( state, async ( window, document ) =>
        {
            window.Width = 1100;
            if ( state == "drawing-preview-warning" )
            {
                document.Update( config => config with { Drawing = config.Drawing with { DefaultColor = "black", StrokeHalo = StrokeHalo.Off } } );
                window.Rebuild( );
            }

            EditorTests.SelectSection( window, SettingsCatalogNames.Drawing );
            await AboutWindowTests.Settle( );
        } );
    }

    private static StyleLibrary RedactionPresets( )
    {
        var slot = PresetsTestHost.Slot( Tool.Redaction, new( 255, 64, 64 ), 6, 1 );

        return PresetsTestHost.Seeded( ) with
        {
            Slots =
            [
                slot with { Redaction = new( RedactionMode.BlackOut ) },
                slot with { Redaction = new( RedactionMode.Blur ) },
                slot with { Redaction = new( RedactionMode.Pixelate, RedactionAreaKind.Ellipse ) },
                PresetsTestHost.Slot( Tool.Pen, new( 0, 0, 0 ), 6, 1 ),
                PresetsTestHost.Slot( Tool.Eraser, new( 255, 64, 64 ), 6, 1 )
            ]
        };
    }
}
