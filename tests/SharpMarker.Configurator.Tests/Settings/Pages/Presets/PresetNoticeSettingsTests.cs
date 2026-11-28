using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

public sealed class PresetNoticeSettingsTests
{
    [AvaloniaFact]
    public async Task ToolbarPresetNoticeSeedEditsAndSaves( )
    {
        await SettingsWindowTests.With( async ( window, document, paths ) =>
        {
            EditorTests.SelectSection( window, SettingsCatalogNames.Toolbar );
            var control = AboutWindowTests.Find<CheckBox>( window, FieldNames.Of( SettingsCatalogNames.Toolbar, "showPresetToasts" ) );
            Assert.True( control.IsChecked );
            control.IsChecked = false;
            Assert.True( await document.SaveAsync( ) );
            Assert.False( new ConfigurationStore( paths ).Load( ).Config.Toolbar.ShowPresetToasts );
            Assert.False( File.Exists( paths.Ui ) );
        } );
    }
}
