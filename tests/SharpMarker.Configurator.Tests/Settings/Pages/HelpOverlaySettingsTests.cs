using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

public sealed class HelpOverlaySettingsTests
{
    [AvaloniaFact]
    public async Task HelpCardEditsAndSavesItsStyle( )
    {
        await SettingsWindowTests.With( async ( window, document, paths ) =>
        {
            EditorTests.SelectSection( window, ConfiguratorSections.Overlay );
            SettingsWindowTests.Type( AboutWindowTests.Find<TextBox>( window, FieldNames.Of( ConfiguratorSections.Overlay, "helpFontSize" ) ), "19" );
            SettingsWindowTests.Type( AboutWindowTests.Find<TextBox>( window, FieldNames.Of( ConfiguratorSections.Overlay, "helpLineHeight" ) ), "38" );
            SettingsWindowTests.Type( AboutWindowTests.Find<TextBox>( window, FieldNames.Of( ConfiguratorSections.Overlay, "helpPadding" ) ), "12" );
            SettingsWindowTests.Type( AboutWindowTests.Find<TextBox>( window, FieldNames.Of( ConfiguratorSections.Overlay, "helpBorderWidth" ) ), "3" );
            var background = AboutWindowTests.Find<ColorField>( window, FieldNames.Of( ConfiguratorSections.Overlay, "helpBackground" ) );
            var border = AboutWindowTests.Find<ColorField>( window, FieldNames.Of( ConfiguratorSections.Overlay, "helpBorderColor" ) );
            var foreground = AboutWindowTests.Find<ColorField>( window, FieldNames.Of( ConfiguratorSections.Overlay, "helpTextColor" ) );
            SettingsWindowTests.Type( background.HexBox, "#20406080" );
            SettingsWindowTests.Type( border.HexBox, "#ff00ff" );
            SettingsWindowTests.Type( foreground.HexBox, "#ffff00" );
            Assert.True( await document.SaveAsync( ) );

            var saved = new ConfigurationStore( paths ).Load( );
            Assert.Empty( saved.Issues );
            Assert.Equal( (19, 38, 12, 3),
                (saved.Config.Overlay.HelpFontSize, saved.Config.Overlay.HelpLineHeight,
                    saved.Config.Overlay.HelpPadding, saved.Config.Overlay.HelpBorderWidth) );
            Assert.Equal( ("#20406080", "#ff00ff", "#ffff00"),
                (saved.Config.Overlay.HelpBackground, saved.Config.Overlay.HelpBorderColor, saved.Config.Overlay.HelpTextColor) );
        } );
    }
}
