using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

public sealed class ClickHighlightSettingsTests
{
    [AvaloniaFact]
    public async Task RingControlsUseReferenceRangesAndSaveAllAppearanceChoices( )
    {
        await SettingsWindowTests.With( async ( window, document, paths ) =>
        {
            var enabled = AboutWindowTests.Find<CheckBox>( window, FieldNames.Of( "clickHighlight", "enabled" ) );
            var radius = AboutWindowTests.Find<NumericUpDown>( window, FieldNames.Of( "clickHighlight", "radius" ) );
            var outline = AboutWindowTests.Find<NumericUpDown>( window, FieldNames.Of( "clickHighlight", "outlineThickness" ) );
            var duration = AboutWindowTests.Find<NumericUpDown>( window, FieldNames.Of( "clickHighlight", "durationMs" ) );
            Assert.False( enabled.IsChecked );
            Assert.Equal( (16m, 160m, 48m), (radius.Minimum, radius.Maximum, radius.Value) );
            Assert.Equal( (1m, 12m, 4m), (outline.Minimum, outline.Maximum, outline.Value) );
            Assert.Equal( (150m, 1500m, 500m), (duration.Minimum, duration.Maximum, duration.Value) );

            enabled.Focus( );
            window.KeyPress( Key.Space, RawInputModifiers.None, PhysicalKey.Space, null );
            window.KeyRelease( Key.Space, RawInputModifiers.None, PhysicalKey.Space, null );
            radius.Value = 160;
            outline.Value = 12;
            duration.Value = 1500;
            EditColor( window, "fillColor", "#10203040" );
            EditColor( window, "outlineColor", "#abcdef" );
            AboutWindowTests.Find<CheckBox>( window, FieldNames.Of( "clickHighlight", "usePenColor" ) ).IsChecked = true;

            Assert.True( await document.SaveAsync( ) );
            var saved = new ConfigurationStore( paths ).Load( ).Config.ClickHighlight;
            Assert.True( saved.Enabled );
            Assert.Equal( 160, saved.Radius );
            Assert.Equal( 12, saved.OutlineThickness );
            Assert.Equal( 1500, saved.DurationMs );
            Assert.Equal( "#10203040", saved.FillColor );
            Assert.Equal( "#abcdef", saved.OutlineColor );
            Assert.True( saved.UsePenColor );
        }, section: "clickHighlight" );
    }

    private static void EditColor( Window window, string key, string value )
    {
        var field = AboutWindowTests.Find<ColorField>( window, FieldNames.Of( "clickHighlight", key ) );
        field.Popup.ShowAt( field );
        var box = field.HexBox;
        box.Focus( );
        window.KeyPress( Key.A, RawInputModifiers.Control, PhysicalKey.A, null );
        window.KeyRelease( Key.A, RawInputModifiers.Control, PhysicalKey.A, null );
        window.KeyTextInput( value );
        Dispatcher.UIThread.RunJobs( );
        field.Popup.Hide( );
    }
}
