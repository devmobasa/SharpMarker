using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

public sealed class ToolbarStepSettingsTests
{
    [AvaloniaFact]
    public async Task TheToolbarPageEditsAndSavesBothStepSwitches( )
    {
        await SettingsWindowTests.With( async ( window, document, paths ) =>
        {
            var buttons = AboutWindowTests.Find<CheckBox>( window, FieldNames.Of( "toolbar", "stepSection" ) );
            var delay = AboutWindowTests.Find<CheckBox>( window, FieldNames.Of( "toolbar", "stepDelay" ) );
            Assert.False( buttons.IsChecked );
            Assert.False( delay.IsChecked );
            buttons.IsChecked = true;
            delay.IsChecked = true;

            Assert.True( await document.SaveAsync( ) );
            var saved = new ConfigurationStore( paths ).Load( ).Config.Toolbar;
            Assert.True( saved.StepSection );
            Assert.True( saved.StepDelay );
        }, section: "toolbar" );
    }
}
