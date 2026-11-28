using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

public sealed class PresenterSettingsTests
{
    [AvaloniaFact]
    public async Task ThePresenterCardSavesPreviewHidingWithoutChangingTheToolbarPreference( )
    {
        await SettingsWindowTests.With( async ( window, document, paths ) =>
        {
            EditorTests.OpenSetting( window, ConfiguratorSections.Overlay, "presenterHideToolPreview" );
            var hide = AboutWindowTests.Find<CheckBox>( window, FieldNames.Of( ConfiguratorSections.Overlay, "presenterHideToolPreview" ) );
            Assert.True( hide.IsChecked );
            Assert.Equal( "Hide tool preview", AutomationProperties.GetName( hide ) );

            hide.Focus( );
            window.KeyPress( Key.Space, RawInputModifiers.None, PhysicalKey.Space, null );
            window.KeyRelease( Key.Space, RawInputModifiers.None, PhysicalKey.Space, null );

            Assert.True( await document.SaveAsync( ) );
            var saved = new ConfigurationStore( paths ).Load( ).Config;
            Assert.False( saved.Overlay.PresenterHideToolPreview );
            Assert.False( saved.Toolbar.ShowToolPreview );
        }, section: ConfiguratorSections.Overlay );
    }
}
