using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

public sealed class InputHudSettingsTests
{
    [AvaloniaFact]
    public async Task HudDisplayControlsUseTheirOwnRangesAndSaveTheChoices( )
    {
        await SettingsWindowTests.With( async ( window, document, paths ) =>
        {
            var modifiers = AboutWindowTests.Find<CheckBox>( window, FieldNames.Of( "inputHud", "showBareModifiers" ) );
            var fade = AboutWindowTests.Find<NumericUpDown>( window, FieldNames.Of( "inputHud", "fadeMs" ) );
            var size = AboutWindowTests.Find<NumericUpDown>( window, FieldNames.Of( "inputHud", "fontSize" ) );

            Assert.False( modifiers.IsChecked );
            Assert.Equal( (0m, 5000m, 350m), (fade.Minimum, fade.Maximum, fade.Value) );
            Assert.Equal( (6m, 72m, 13m), (size.Minimum, size.Maximum, size.Value) );
            modifiers.Focus( );
            window.KeyPress( Key.Space, RawInputModifiers.None, PhysicalKey.Space, null );
            window.KeyRelease( Key.Space, RawInputModifiers.None, PhysicalKey.Space, null );
            fade.Value = 0;
            size.Value = 72;

            Assert.True( await document.SaveAsync( ) );
            var saved = new ConfigurationStore( paths ).Load( ).Config.InputHud;
            Assert.True( saved.ShowBareModifiers );
            Assert.Equal( 0, saved.FadeMs );
            Assert.Equal( 72, saved.FontSize );
        }, section: "inputHud" );
    }
}
