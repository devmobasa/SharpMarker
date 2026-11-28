using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

public sealed class TabletSettingsTests
{
    [AvaloniaFact]
    public async Task PressureCanBePreparedWhileNativeInputIsOff( )
    {
        await SettingsWindowTests.With( async ( window, document, paths ) =>
        {
            var pressure = AboutWindowTests.Find<CheckBox>( window, FieldNames.Of( "tablet", "pressure" ) );
            var eraser = AboutWindowTests.Find<CheckBox>( window, FieldNames.Of( "tablet", "autoEraser" ) );
            var minimum = AboutWindowTests.Find<NumericUpDown>( window, FieldNames.Of( "tablet", "minimumWidth" ) );

            Assert.False( document.Config.Tablet.IsEnabled );
            Assert.True( pressure.IsEnabled );
            Assert.True( pressure.IsChecked );
            Assert.True( eraser.IsEnabled );
            Assert.True( eraser.IsChecked );
            Assert.True( minimum.IsEnabled );
            Assert.Equal( (5m, 100m, 25m), (minimum.Minimum, minimum.Maximum, minimum.Value) );
            minimum.Value = 5;
            pressure.IsChecked = false;
            eraser.IsChecked = false;

            Assert.True( await document.SaveAsync( ) );
            var saved = new ConfigurationStore( paths ).Load( ).Config.Tablet;
            Assert.Equal( 5, saved.MinimumWidth );
            Assert.False( saved.Pressure );
            Assert.False( saved.AutoEraser );
            Assert.False( saved.IsEnabled );
        }, section: "tablet" );
    }

    [AvaloniaFact]
    public async Task NativeInputStartsOffAndSavesAnExplicitOffChoiceAfterKeyboardAndPointerEdits( )
    {
        await SettingsWindowTests.With( async ( window, document, paths ) =>
        {
            var toggle = AboutWindowTests.Find<CheckBox>( window, FieldNames.Of( "tablet", "enabled" ) );

            Assert.False( toggle.IsChecked );
            Assert.Null( document.Config.Tablet.Enabled );
            Assert.False( document.Dirty );
            toggle.Focus( );
            window.KeyPress( Key.Space, RawInputModifiers.None, PhysicalKey.Space, null );
            window.KeyRelease( Key.Space, RawInputModifiers.None, PhysicalKey.Space, null );
            Assert.True( document.Config.Tablet.IsEnabled );

            var center = toggle.TranslatePoint( new Avalonia.Point( toggle.Bounds.Width / 2, toggle.Bounds.Height / 2 ), window )!.Value;
            window.MouseDown( center, MouseButton.Left );
            window.MouseUp( center, MouseButton.Left );
            Assert.False( document.Config.Tablet.Enabled );
            Assert.True( await document.SaveAsync( ) );
            Assert.False( new ConfigurationStore( paths ).Load( ).Config.Tablet.Enabled );
        }, section: "tablet" );
    }

    [Theory]
    [InlineData( "experimental" )]
    [InlineData( "opens" )]
    public void SearchExplainsExperimentalInputAndWhenItApplies( string query )
    {
        var results = SettingsSearch.Find( new AppConfig( ), query, text: ConfiguratorText.English );

        Assert.Contains( results.SelectMany( group => group.Results ), item => item.Section == "tablet" && item.Key == "enabled" );
    }
}
