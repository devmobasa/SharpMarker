using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

public partial class SettingsPseudoLocaleTests
{
    [AvaloniaFact]
    [Trait( "Category", "WindowsKnownFailure" )]
    public async Task BindingRecorderConflictsFiltersAndResetPromptsUseTheSelectedSnapshot( )
    {
        await WithWindow( host =>
        {
            Probe( host, "All binding rows" );
            host.Click( KeybindingNames.Of( KeybindingNames.Chip, CommandIds.ToolPen, 0 ) );
            Probe( host, "Recorder" );
            Press( host, Key.LeftCtrl, RawInputModifiers.Control, PhysicalKey.ControlLeft );
            Probe( host, "Held modifier preview" );
            Release( host, Key.LeftCtrl, RawInputModifiers.None, PhysicalKey.ControlLeft );
            Press( host, Key.OemSemicolon, RawInputModifiers.Shift, PhysicalKey.Semicolon );
            Probe( host, "Shifted symbol refusal" );
            Release( host, Key.OemSemicolon, RawInputModifiers.None, PhysicalKey.Semicolon );
            Press( host, Key.A, RawInputModifiers.Meta, PhysicalKey.A );
            Probe( host, "Super refusal" );
            Release( host, Key.A, RawInputModifiers.None, PhysicalKey.A );
            Press( host, Key.K, RawInputModifiers.Control, PhysicalKey.K );
            Probe( host, "Replace or swap conflict" );
            host.Click( KeybindingNames.Of( KeybindingNames.ConflictCancel, CommandIds.ToolPen ) );
            host.Click( KeybindingNames.Of( KeybindingNames.EditText, CommandIds.ToolPen ) );
            Probe( host, "Shortcut text editor" );
            foreach ( var input in new[] { "Ctrl+Nonsense", "Ctrl+A+B", "Ctrl", "MouseLeft", "NotAKey" } )
            {
                host.Type( KeybindingNames.Of( KeybindingNames.TextEditor, CommandIds.ToolPen ), input );
                Probe( host, "Text error " + input );
            }

            host.Type( KeybindingNames.Of( KeybindingNames.TextEditor, CommandIds.ToolPen ), "Ctrl+K, Ctrl+W" );
            host.Click( KeybindingNames.Of( KeybindingNames.TextApply, CommandIds.ToolPen ) );
            Probe( host, "Multiple conflicts" );
            host.Click( KeybindingNames.Of( KeybindingNames.ConflictCancel, CommandIds.ToolPen ) );
            host.Click( KeybindingNames.Find );
            Probe( host, "Find prompt" );
            Press( host, Key.D7, RawInputModifiers.Control | RawInputModifiers.Shift | RawInputModifiers.Alt, PhysicalKey.Digit7 );
            Probe( host, "Find token and no match" );
            host.Click( KeybindingNames.FindClear );
            foreach ( var filter in new[] { KeybindingFilter.Modified, KeybindingFilter.Conflicts, KeybindingFilter.Unbound } )
            {
                host.Click( KeybindingNames.Filter( filter ) );
                Probe( host, "Binding filter " + filter );
            }

            host.Type( KeybindingNames.Search, "unmatched query" );
            Probe( host, "No binding search match" );

            return Task.CompletedTask;
        }, "keybindings" );
        await BindingProblems( );
        Verify( );
    }

    private async Task BindingProblems( )
    {
        await WithWindow( host =>
        {
            host.Document.Update( config => config with
            {
                Keybindings = config.Keybindings
                    .SetItem( new CommandId( CommandIds.ToolPen ), ["Ctrl+K"] )
                    .SetItem( new CommandId( CommandIds.ToolShapePen ), ["Ctrl+Nonsense"] )
                    .SetItem( new CommandId( "unknown.command" ), ["A"] )
                    .SetItem( CommandSpecifications.All.First( command => !command.Bindable ).Id, ["B"] )
            } );
            host.Window.Rebuild( );
            Probe( host, "Invalid collision and unsupported rows" );
            host.Click( KeybindingNames.Filter( KeybindingFilter.Conflicts ) );
            Probe( host, "Keep shared shortcut" );
            host.Click( KeybindingNames.ResetAll );
            Probe( host, "Reset several" );
            host.Click( KeybindingNames.ResetCancel );
            host.Type( KeybindingNames.Search, "Pen tool" );
            host.Click( KeybindingNames.ResetShown );
            Probe( host, "Reset shown" );

            host.Document.Update( config => config with
            {
                Keybindings = new AppConfig( ).Keybindings
                    .SetItem( new CommandId( CommandIds.ToolPen ), ["Ctrl+Shift+Alt+8"] )
                    .SetItem( new CommandId( CommandIds.ToolShapePen ), ["F"] )
            } );
            host.Window.Rebuild( );
            host.Type( KeybindingNames.Search, CommandIds.ToolPen );
            host.Click( KeybindingNames.ResetShown );
            Probe( host, "Reset takes another shortcut" );

            host.Document.Update( config => config with
            {
                Keybindings = new AppConfig( ).Keybindings.SetItem( new CommandId( CommandIds.ToolShapePen ), ["Ctrl+K"] )
            } );
            host.Window.Rebuild( );
            host.Type( KeybindingNames.Search, "" );
            host.Click( KeybindingNames.Of( KeybindingNames.Chip, CommandIds.ToolPen, 0 ) );
            Press( host, Key.K, RawInputModifiers.Control, PhysicalKey.K );
            Probe( host, "Several owners of one chord" );

            return Task.CompletedTask;
        }, "keybindings" );
    }

    [AvaloniaFact]
    [Trait( "Category", "WindowsKnownFailure" )]
    public async Task ToolbarLayoutsAndUnknownItemsUseTheSelectedSnapshot( )
    {
        await WithWindow( host =>
        {
            Probe( host, "Layout grid defaults" );
            host.Find<CheckBox>( ToolbarNames.Cell( ToolbarNames.LayoutRow( "presets" ), ToolbarLayout.Simple ) ).IsChecked = false;
            host.Document.Update( config => config with
            {
                Toolbar = config.Toolbar.WithItemShownIn( ToolbarLayout.Simple, CommandIds.ToolPen, false ) with
                {
                    ItemOrder = [CommandIds.ToolPen, "future_item", "another_item"]
                }
            } );
            host.Window.Rebuild( );
            Probe( host, "Layout modified and unknown items" );
            host.Document.Update( config => config with
            {
                Toolbar = config.Toolbar.WithItemShownIn( ToolbarLayout.Regular, CommandIds.ToolPen, false )
            } );
            host.Window.Rebuild( );
            Probe( host, "Several layouts hidden" );
            host.Click( EditorNames.ResetAll );
            Probe( host, "All-settings reset confirmation" );

            return Task.CompletedTask;
        }, "toolbar" );
        Verify( );
    }

    private static void Press( PresetsTestHost host, Key key, RawInputModifiers modifiers, PhysicalKey physical ) =>
        host.Window.KeyPress( key, modifiers, physical, null );

    private static void Release( PresetsTestHost host, Key key, RawInputModifiers modifiers, PhysicalKey physical ) =>
        host.Window.KeyRelease( key, modifiers, physical, null );
}
