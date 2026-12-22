using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

public sealed partial class ChangedSettingsTests
{
    [AvaloniaTheory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task PersonalContentDoesNotCountAndShortcutChangesLinkToTheModifiedFilter( bool chinese )
    {
        var text = chinese ? ConfiguratorLanguages.Shipped.Resolve( UiLanguageNames.SimplifiedChinese, new( ) ) : ConfiguratorText.English;
        await PresetsTestHost.Run( async host =>
        {
            host.Document.Update( config => config with
            {
                Boards = config.Boards with { Templates = [new( ) { Id = "mine", Name = "My board", Color = "#123456" }] },
                Keybindings = config.Keybindings.SetItem( new( CommandIds.ToolPen ), ["Ctrl+K"] )
            } );
            host.Window.Rebuild( );
            Assert.Equal( chinese ? "画板，0 项已更改" : "Boards, 0 changed",
                AutomationProperties.GetName( host.Find<ListBoxItem>( "section_boards" ) ) );
            host.Click( "changed_settings" );
            Assert.Equal( chinese ? "1 个快捷键已更改 › 快捷键" : "1 shortcut changed › Keybindings",
                host.Find<Button>( "changed_shortcuts" ).Content );
            host.Click( "changed_shortcuts" );
            await AboutWindowTests.Settle( );
            Assert.True( host.Find<Avalonia.Controls.Primitives.ToggleButton>( KeybindingNames.Filter( KeybindingFilter.Modified ) ).IsChecked );
        }, text: text );
    }

    /// <summary>A right-click in a text box keeps its Cut, Copy and Paste; on the row's label it opens the setting's menu.</summary>
    [AvaloniaTheory]
    [InlineData( SettingsCatalogNames.Capture, "capture_ocrLanguages" )]
    [InlineData( SettingsCatalogNames.Drawing, "drawing_defaultThickness" )]
    public async Task ARightClickInATextBoxOpensItsOwnMenu( string section, string name )
    {
        await PresetsTestHost.Run( async host =>
        {
            var field = host.Find<Control>( name );
            var editor = field as TextBox ?? field.GetVisualDescendants( ).OfType<TextBox>( ).First( );
            var row = field.GetVisualAncestors( ).OfType<Border>( ).First( item => item.ContextMenu is not null );
            row.BringIntoView( );
            host.Window.UpdateLayout( );

            RightClick( host.Window, editor );
            Assert.False( row.ContextMenu!.IsOpen );
            Assert.True( editor.ContextFlyout!.IsOpen );

            editor.ContextFlyout.Hide( );
            RightClick( host.Window, row.GetVisualDescendants( ).OfType<TextBlock>( ).First( ) );
            Assert.True( row.ContextMenu.IsOpen );

            row.ContextMenu.Close( );
            await AboutWindowTests.Settle( );
        }, section: section );
    }

    private static void RightClick( Window window, Control control )
    {
        var point = control.TranslatePoint( new Point( 6, control.Bounds.Height / 2 ), window )!.Value;
        window.MouseDown( point, MouseButton.Right );
        window.MouseUp( point, MouseButton.Right );
    }

    [AvaloniaFact]
    public async Task ShiftF10AndMenuOpenTheSettingMenuFromItsControl( )
    {
        await PresetsTestHost.Run( async host =>
        {
            var field = host.Find<NumericUpDown>( "drawing_defaultThickness" );
            var editor = field.GetVisualDescendants( ).OfType<TextBox>( ).First( );
            Assert.True( editor.Focus( ) );
            var menu = field.GetVisualAncestors( ).OfType<Border>( ).First( row => row.ContextMenu is not null ).ContextMenu!;
            host.Window.KeyPress( Key.F10, RawInputModifiers.Shift, PhysicalKey.F10, null );
            Assert.True( menu.IsOpen );
            menu.Close( );
            editor.Focus( );
            field.RaiseEvent( new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Apps } );
            Assert.True( menu.IsOpen );
            menu.Close( );
            await AboutWindowTests.Settle( );
        }, section: SettingsCatalogNames.Drawing );
    }
}
