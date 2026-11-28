using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

public sealed class MonitorSettingsTests
{
    [AvaloniaFact]
    public async Task OverlayRowsEditEveryMonitorPreference( )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            EditorTests.SelectSection( window, ConfiguratorSections.Overlay );
            var moving = AboutWindowTests.Find<CheckBox>( window, FieldNames.Of( ConfiguratorSections.Overlay, "multiMonitor" ) );
            var show = AboutWindowTests.Find<CheckBox>( window, FieldNames.Of( ConfiguratorSections.Overlay, "showActiveOutput" ) );
            var always = AboutWindowTests.Find<CheckBox>( window, FieldNames.Of( ConfiguratorSections.Overlay, "showActiveOutputAlways" ) );
            Assert.True( moving.IsChecked );
            Assert.True( show.IsChecked );
            Assert.False( always.IsChecked );
            moving.IsChecked = false;
            show.IsChecked = false;
            always.IsChecked = true;
            Assert.False( document.Config.Overlay.MultiMonitor );
            Assert.False( document.Config.Overlay.ShowActiveOutput );
            Assert.True( document.Config.Overlay.ShowActiveOutputAlways );
            await Task.CompletedTask;
        } );
    }
}
