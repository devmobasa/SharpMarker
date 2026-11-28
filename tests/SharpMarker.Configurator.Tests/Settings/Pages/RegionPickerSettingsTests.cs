using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

public sealed class RegionPickerSettingsTests
{
    /// <summary>Settings › Capture edits the region picker's size readout, legend and loupe, starting from wayscriber's defaults.</summary>
    [AvaloniaFact]
    public async Task CaptureRegionPickerSwitchesEditAndSave( )
    {
        await SettingsWindowTests.With( async ( window, document, paths ) =>
        {
            EditorTests.SelectSection( window, "capture" );
            var readout = AboutWindowTests.Find<CheckBox>( window, FieldNames.Of( "capture", "showRegionSizeReadout" ) );
            var legend = AboutWindowTests.Find<CheckBox>( window, FieldNames.Of( "capture", "showRegionLegend" ) );
            var loupe = AboutWindowTests.Find<CheckBox>( window, FieldNames.Of( "capture", "showRegionLoupe" ) );
            Assert.Equal( (true, true, false), (readout.IsChecked, legend.IsChecked, loupe.IsChecked) );

            readout.IsChecked = false;
            legend.IsChecked = false;
            loupe.IsChecked = true;
            Assert.True( await document.SaveAsync( ) );

            var capture = new ConfigurationStore( paths )
                .Load( ).Config.Capture;

            Assert.Equal( (false, false, true), (capture.ShowRegionSizeReadout, capture.ShowRegionLegend, capture.ShowRegionLoupe) );
        } );
    }
}
