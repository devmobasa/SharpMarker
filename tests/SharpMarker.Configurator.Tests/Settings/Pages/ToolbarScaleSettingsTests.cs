using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

public sealed class ToolbarScaleSettingsTests
{
    [AvaloniaFact]
    public async Task ToolbarScaleOffersTheReferenceRangeAndSavesTheChoice( )
    {
        await SettingsWindowTests.With( async ( window, document, paths ) =>
        {
            var scale = AboutWindowTests.Find<NumericUpDown>( window, FieldNames.Of( SettingsCatalogNames.Toolbar, "scale" ) );
            Assert.Equal( (0.5m, 3m, 1m, 0.1m), (scale.Minimum, scale.Maximum, scale.Value, scale.Increment) );
            scale.Value = 1.5m;

            Assert.True( await document.SaveAsync( ) );
            Assert.Equal( 1.5f, new ConfigurationStore( paths ).Load( ).Config.Toolbar.Scale );
        }, section: SettingsCatalogNames.Toolbar );
    }
}
