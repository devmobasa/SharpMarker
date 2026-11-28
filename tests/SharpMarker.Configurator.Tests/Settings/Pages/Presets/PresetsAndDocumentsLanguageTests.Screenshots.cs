using Avalonia.Controls;
using Avalonia.Headless.XUnit;

namespace SharpMarker.Configurator.Tests;

public sealed partial class PresetsAndDocumentsLanguageTests
{
    [AvaloniaTheory]
    [InlineData( false )]
    [InlineData( true )]
    [InlineData( null )]
    public async Task PresetEditorsAndPromptsRenderAtNormalAndMinimumWindowSizes( bool? pseudo )
    {
        var text = ConfiguratorTestText.ForScenario( pseudo );
        await PresetsTestHost.Run( async host =>
        {
            foreach ( var minimum in new[] { false, true } )
            {
                host.Window.Width = minimum ? host.Window.MinWidth : 960;
                host.Window.Height = minimum ? host.Window.MinHeight : 872;
                host.Window.UpdateLayout( );
                var locale = pseudo switch
                {
                    null => "chinese",
                    true => "pseudo",
                    false => "english"
                };
                var suffix = locale + (minimum ? "-minimum" : "-normal");
                await ScreenshotScales.CaptureAll( host.Window, "rest-presets-" + suffix );
                var slot = host.Find<Border>( "slot_1_card" );
                PageScroll.BringIntoView( slot );
                await ScreenshotScales.CaptureAll( host.Window, "rest-slots-" + suffix );
                host.Click( PresetsNames.SlotName( 1, SlotCard.ClearSuffix ) );
                await ScreenshotScales.CaptureAll( host.Window, "rest-confirm-" + suffix );
                host.Click( PresetsNames.SlotName( 1, SlotCard.ClearSuffix ) + ConfirmAction.CancelSuffix );
            }
        }, PresetsTestHost.Seeded( ), text: text );
    }
}
