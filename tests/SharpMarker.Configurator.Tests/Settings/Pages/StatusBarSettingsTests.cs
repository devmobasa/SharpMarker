using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

public sealed class StatusBarSettingsTests
{
    [AvaloniaFact]
    public async Task OverlayStatusControlsEditAuthoredConfigAndSaveStyleWithoutRuntimeState( )
    {
        await SettingsWindowTests.With( async ( window, document, paths ) =>
        {
            EditorTests.SelectSection( window, ConfiguratorSections.Overlay );
            foreach ( var item in StatusBarNames.Items )
            {
                var control = AboutWindowTests.Find<CheckBox>( window, FieldNames.Of( ConfiguratorSections.Overlay, item.Key ) );
                Assert.Equal( item.Item != StatusBarItem.About, control.IsChecked );
                control.IsChecked = item.Item == StatusBarItem.About;
            }

            AboutWindowTests.Find<CheckBox>( window, FieldNames.Of( ConfiguratorSections.Overlay, "statusBarInteractive" ) ).IsChecked = false;
            var corner = FieldNames.Of( ConfiguratorSections.Overlay, "statusBarPosition" ) + PositionPicker.PlaceInfix + "TopRight";
            AboutWindowTests.Click( AboutWindowTests.Find<RadioButton>( window, corner ) );
            SettingsWindowTests.Type( AboutWindowTests.Find<TextBox>( window, FieldNames.Of( ConfiguratorSections.Overlay, "statusBarFontSize" ) ), "21" );
            SettingsWindowTests.Type( AboutWindowTests.Find<TextBox>( window, FieldNames.Of( ConfiguratorSections.Overlay, "statusBarPadding" ) ), "14" );
            SettingsWindowTests.Type( AboutWindowTests.Find<TextBox>( window, FieldNames.Of( ConfiguratorSections.Overlay, "statusBarDotRadius" ) ), "7" );
            var background = AboutWindowTests.Find<ColorField>( window, FieldNames.Of( ConfiguratorSections.Overlay, "statusBarBackground" ) );
            var foreground = AboutWindowTests.Find<ColorField>( window, FieldNames.Of( ConfiguratorSections.Overlay, "statusBarText" ) );
            SettingsWindowTests.Type( background.HexBox, "#20406080" );
            SettingsWindowTests.Type( foreground.HexBox, "#ffffcc" );
            Assert.True( await document.SaveAsync( ) );

            var saved = new ConfigurationStore( paths ).Load( );
            Assert.Empty( saved.Issues );
            Assert.All( StatusBarNames.Items, item => Assert.Equal( item.Item == StatusBarItem.About, item.Read( saved.Config.Overlay ) ) );
            Assert.False( saved.Config.Overlay.StatusBarInteractive );
            Assert.Equal( BadgePosition.TopRight, saved.Config.Overlay.StatusBarPosition );
            Assert.Equal( ("#20406080", "#ffffcc"), (saved.Config.Overlay.StatusBarBackground, saved.Config.Overlay.StatusBarText) );
            Assert.Equal( (21f, 14f, 7f),
                (saved.Config.Overlay.StatusBarFontSize, saved.Config.Overlay.StatusBarPadding, saved.Config.Overlay.StatusBarDotRadius) );
            Assert.False( File.Exists( paths.Ui ) );
        } );
    }
}
