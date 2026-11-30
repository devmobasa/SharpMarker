using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

public sealed partial class SettingsWindowTests
{
    [AvaloniaTheory]
    [InlineData( KeyModifiers.Control, RawInputModifiers.Control, "Search settings (Ctrl+F)", "搜索设置（Ctrl+F）" )]
    [InlineData( KeyModifiers.Meta, RawInputModifiers.Meta, "Search settings (Cmd+F)", "搜索设置（Cmd+F）" )]
    public async Task SearchAndSaveFollowThePlatformCommandModifier( KeyModifiers command, RawInputModifiers raw, string english, string chinese )
    {
        var hotkeys = Application.Current!.PlatformSettings!.HotkeyConfiguration;
        var original = hotkeys.CommandModifiers;
        hotkeys.CommandModifiers = command;
        try
        {
            await With( async ( window, document, paths ) =>
            {
                EndFrame( );
                var search = AboutWindowTests.Find<TextBox>( window, EditorNames.SettingsSearch );
                var section = Assert.IsType<ListBoxItem>( EditorTests.Sections( window ).SelectedItem );

                var focused = section.Focus( NavigationMethod.Tab );

                Assert.True( focused );
                Assert.Same( section, window.FocusManager!.GetFocusedElement( ) );

                window.KeyPress( Key.F, raw, PhysicalKey.F, null );

                Assert.Same( search, window.FocusManager!.GetFocusedElement( ) );
                Assert.Equal( english, search.PlaceholderText );

                document.Update( config => config with { Drawing = config.Drawing with { DefaultThickness = 18 } } );

                window.KeyPress( Key.S, raw, PhysicalKey.S, null );

                await Until( ( ) => !document.Dirty );
                Assert.Equal( 18, new ConfigurationStore( paths ).Load( ).Config.Drawing.DefaultThickness );
            }, section: SettingsCatalogNames.Drawing );

            await WithText( ConfiguratorLanguage.Resolve( UiLanguageNames.SimplifiedChinese ), ( window, _, _ ) =>
            {
                var search = AboutWindowTests.Find<TextBox>( window, EditorNames.SettingsSearch );

                Assert.Equal( chinese, search.PlaceholderText );

                return Task.CompletedTask;
            } );
        }
        finally
        {
            hotkeys.CommandModifiers = original;
        }
    }
}
