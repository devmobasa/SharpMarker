using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

public sealed class LanguageSaveFailureTests
{
    [AvaloniaTheory]
    [InlineData( true )]
    [InlineData( false )]
    public async Task IoFailureKeepsTheOldLanguageAndRawDrafts( bool configuration )
    {
        await PresetsTestHost.Run( async host =>
        {
            host.Type( PresetsNames.PaletteName( 0, PaletteCard.NameSuffix ), "Mine" );
            host.Document.Update( config => config with { Ui = new UiConfig { Language = UiLanguageNames.SimplifiedChinese } } );
            var blocked = configuration ? host.Document.WritePath : host.Paths.Styles;
            File.Delete( blocked );
            Directory.CreateDirectory( blocked );
            try
            {
                var shell = host.Window.Content;
                var draft = host.Find<TextBox>( PresetsNames.PaletteName( 0, PaletteCard.NameSuffix ) );
                host.Click( EditorNames.Save );
                await host.UntilIdleAsync( ( ) => host.Document.StatusInfo.IsFailure || host.Styles.StatusInfo.IsFailure );
                Assert.Equal( "Wayscriber · Settings", host.Window.Title );
                Assert.Same( shell, host.Window.Content );
                Assert.Same( draft, host.Find<TextBox>( draft.Name! ) );
                Assert.Equal( "Mine", draft.Text );
                Assert.Equal( "zh-CN", host.Document.Config.Ui.Language );
            }
            finally
            {
                Directory.Delete( blocked );
            }
        }, PresetsTestHost.Seeded( ), section: ConfiguratorSections.Presets,
            languages: SettingsPseudoLocaleTests.SwitchLanguages( ConfiguratorTestText.Pseudo( ) ) );
    }
}
