using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.VisualTree;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

public sealed class PaletteGalleryTests
{
    [AvaloniaFact]
    public async Task SelectingASwatchCardWithTheKeyboardOpensItsPaletteEditor( )
    {
        await SettingsWindowTests.With( async ( window, _, _ ) =>
        {
            var choice = AboutWindowTests.Find<Button>( window, "palette_0_gallery" );
            var name = AboutWindowTests.Find<TextBox>( window, "palette_0_name" );
            choice.BringIntoView( );
            window.UpdateLayout( );

            Assert.Equal( name.Text, AutomationProperties.GetName( choice ) );
            Assert.Contains( choice.GetVisualDescendants( ).OfType<Border>( ), border => border.Name == "gallery_swatch" );

            Assert.True( choice.Focus( NavigationMethod.Tab ) );
            window.KeyPress( Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null );
            window.KeyRelease( Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null );

            Assert.Same( name, window.FocusManager!.GetFocusedElement( ) );
            Assert.True( RowSpotlight.IsShown( AboutWindowTests.Find<Border>( window, "palette_0_card" ) ) );
            await Task.CompletedTask;
        }, section: ConfiguratorSections.Presets );
    }

    [AvaloniaFact]
    public async Task TheGallerySwatchFollowsTheUnsavedColour( )
    {
        await SettingsWindowTests.With( async ( window, _, _ ) =>
        {
            var card = AboutWindowTests.Find<Button>( window, "palette_0_gallery" );
            var dots = card
                .GetVisualDescendants( )
                .OfType<Border>( )
                .Where( border => border.Name == "gallery_swatch" );
            var first = dots.First( );
            var color = AboutWindowTests.Find<ColorField>( window, PresetsNames.PaletteColor( 0, 0 ) );

            SettingsWindowTests.Type( color.HexBox, "#123456" );
            await AboutWindowTests.Settle( );

            Assert.Equal( Color.Parse( "#123456" ), Assert.IsAssignableFrom<ISolidColorBrush>( first.Background ).Color );
        }, section: ConfiguratorSections.Presets );
    }
}
