using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using SharpMarker.Domain;
using SharpMarker.Services.Styles;

namespace SharpMarker.Configurator.Tests;

public sealed class BuiltInPaletteTests
{
    [AvaloniaTheory]
    [InlineData( false, "Add built-in palette" )]
    [InlineData( true, "Add built-in palette" )]
    [InlineData( true, "添加内置调色板" )]
    public async Task AnExistingLibraryCanAddEitherBuiltInWithoutReplacingItsPalettes( bool chinese, string query )
    {
        var existing = new ColorPalette( "My colours", [new( 1, 2, 3 )] );
        var seed = StyleLibrary.BuiltIns with { Palettes = [existing] };
        await PresetsTestHost.Run( async host =>
        {
            host.Find<TextBox>( EditorNames.SettingsSearch ).Focus( );
            host.Type( EditorNames.SettingsSearch, query );
            host.Window.UpdateLayout( );
            host.Window.KeyPress( Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null );
            host.Window.UpdateLayout( );

            var button = host.Find<Button>( PresetsNames.AddBuiltInPalette );
            Assert.Same( button, host.Window.FocusManager!.GetFocusedElement( ) );
            Assert.Contains( button.GetVisualAncestors( ).OfType<Control>( ), RowSpotlight.IsShown );
            Assert.Null( FlyoutBase.GetAttachedFlyout( button ) );
            Assert.Equal( chinese ? "添加内置调色板" : "Add built-in palette", button.Content );
            host.Click( PresetsNames.AddBuiltInPalette );
            var menu = Assert.IsType<MenuFlyout>( FlyoutBase.GetAttachedFlyout( button ) );
            var choices = menu.Items.OfType<MenuItem>( ).ToArray( );
            Assert.Equal( ["Wayscriber", "Wayscriber 0.9"], choices.Select( item => item.Header ) );
            choices[1].RaiseEvent( new RoutedEventArgs( MenuItem.ClickEvent ) );
            menu.Hide( );
            Assert.Equal( existing.Name, host.Library.Palettes[0].Name );
            Assert.Equal<Rgba>( existing.Colors, host.Library.Palettes[0].Colors );
            Assert.Equal( "Wayscriber 0.9", host.Library.Palettes[1].Name );
            Assert.Equal( "Cyan", host.Text( PresetsNames.PaletteTool( 1, PaletteCard.CaptionInfix, 8 ) ) );

            host.Click( PresetsNames.AddBuiltInPalette );
            menu = Assert.IsType<MenuFlyout>( FlyoutBase.GetAttachedFlyout( button ) );
            menu.Items.OfType<MenuItem>( ).First( ).RaiseEvent( new RoutedEventArgs( MenuItem.ClickEvent ) );
            menu.Hide( );
            Assert.Equal( "Wayscriber", host.Library.Palettes[2].Name );
            host.Click( EditorNames.Save );
            await host.UntilIdleAsync( ( ) => !host.Styles.Dirty );
            var saved = host.Store.Load( ).Value!;
            Assert.Equal( 3, saved.SchemaVersion );
            Assert.Equal( 11, saved.Palettes[1].Labels!.Value.Length );
            Assert.Equal( existing.Colors[0], saved.Palettes[0].Colors[0] );
        }, seed, text: chinese ? ConfiguratorTestText.ForScenario( null ) : ConfiguratorText.English );
    }
}
