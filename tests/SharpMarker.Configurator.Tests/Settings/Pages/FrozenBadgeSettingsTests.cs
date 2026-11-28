using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

public sealed class FrozenBadgeSettingsTests
{
    [AvaloniaFact]
    public async Task OverlayFrozenChipEditsAndSaves( )
    {
        await SettingsWindowTests.With( async ( window, document, paths ) =>
        {
            EditorTests.SelectSection( window, ConfiguratorSections.Overlay );
            var control = AboutWindowTests.Find<CheckBox>( window, FieldNames.Of( ConfiguratorSections.Overlay, "showFrozenBadge" ) );
            Assert.True( control.IsChecked );
            control.IsChecked = false;
            Assert.True( await document.SaveAsync( ) );
            Assert.False( new ConfigurationStore( paths ).Load( ).Config.Overlay.ShowFrozenBadge );
        } );
    }
}
