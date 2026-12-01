using System.Text;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

public sealed partial class SettingsEnglishGoldenTests
{
    [AvaloniaFact]
    [Trait( "Category", "WindowsKnownFailure" )]
    public async Task KeybindingAndLayoutEnglishRemainsUnchanged( )
    {
        var rows = new StringBuilder( );
        await BindingSurfaces( rows );
        await BindingProblems( rows );
        await LayoutSurfaces( rows );
        Verify( rows.ToString( ) );
    }

    private static async Task BindingSurfaces( StringBuilder rows )
    {
        await KeybindingsPageTests.Run( async host =>
        {
            BindingCapture( rows, "All binding rows and toolbar", host );
            host.Click( DragKeybindingNames.Suggest );
            BindingCapture( rows, "Suggested shape keys preview", host );
            host.Press( Key.Escape, RawInputModifiers.None, PhysicalKey.Escape );
            host.Release( Key.Escape, RawInputModifiers.None, PhysicalKey.Escape );
            host.Click( KeybindingNames.Of( KeybindingNames.Chip, CommandIds.ToolPen, 0 ) );
            BindingCapture( rows, "Recorder", host );
            host.Press( Key.OemSemicolon, RawInputModifiers.Shift, PhysicalKey.Semicolon );
            BindingCapture( rows, "Recorder shifted symbol refusal", host );
            host.Release( Key.OemSemicolon, RawInputModifiers.None, PhysicalKey.Semicolon );
            host.Press( Key.A, RawInputModifiers.Meta, PhysicalKey.A );
            BindingCapture( rows, "Recorder Super refusal", host );
            host.Release( Key.A, RawInputModifiers.None, PhysicalKey.A );
            host.Press( Key.K, RawInputModifiers.Control, PhysicalKey.K );
            BindingCapture( rows, "Conflict with swap", host );
            host.Click( KeybindingNames.Of( KeybindingNames.ConflictCancel, CommandIds.ToolPen ) );
            host.Click( KeybindingNames.Of( KeybindingNames.EditText, CommandIds.ToolPen ) );
            BindingCapture( rows, "Text editor", host );
            foreach ( var input in new[] { "Ctrl+Nonsense", "Ctrl+A+B", "Ctrl", "MouseLeft" } )
            {
                SettingsWindowTests.Type( host.Find<TextBox>( KeybindingNames.Of( KeybindingNames.TextEditor, CommandIds.ToolPen ) ), input );
                BindingCapture( rows, "Text error " + input, host );
            }

            SettingsWindowTests.Type( host.Find<TextBox>( KeybindingNames.Of( KeybindingNames.TextEditor, CommandIds.ToolPen ) ), "Ctrl+K, Ctrl+W" );
            host.Click( KeybindingNames.Of( KeybindingNames.TextApply, CommandIds.ToolPen ) );
            BindingCapture( rows, "Multiple conflicts", host );
            host.Click( KeybindingNames.Of( KeybindingNames.ConflictCancel, CommandIds.ToolPen ) );
            host.Click( KeybindingNames.Find );
            BindingCapture( rows, "Find prompt", host );
            host.Press( Key.D7, RawInputModifiers.Control | RawInputModifiers.Shift | RawInputModifiers.Alt, PhysicalKey.Digit7 );
            BindingCapture( rows, "Find token and no match", host );
            host.Click( KeybindingNames.FindClear );
            foreach ( var filter in new[] { KeybindingFilter.Modified, KeybindingFilter.Conflicts, KeybindingFilter.Unbound } )
            {
                host.Click( KeybindingNames.Filter( filter ) );
                BindingCapture( rows, "Filter " + filter, host );
            }

            SettingsWindowTests.Type( host.Find<TextBox>( KeybindingNames.Search ), "unmatched query" );
            BindingCapture( rows, "No search match", host );

            SettingsWindowTests.Type( host.Find<TextBox>( KeybindingNames.Search ), "Paste as notes" );
            BindingCapture( rows, "Paste as notes", host );

            SettingsWindowTests.Type( host.Find<TextBox>( KeybindingNames.Search ), "Copy as Markdown" );
            BindingCapture( rows, "Copy as Markdown", host );
            ExtraControl( rows, "Copy as Markdown", host.Find<Border>( KeybindingNames.Of( KeybindingNames.Row, CommandIds.EditCopyAsMarkdown ) ), "" );
            SettingsWindowTests.Type( host.Find<TextBox>( KeybindingNames.Search ), "Save board as Markdown" );
            BindingCapture( rows, "Save board as Markdown", host );
            var markdown = host.Find<Border>( KeybindingNames.Of( KeybindingNames.Row, CommandIds.ShareSaveBoardMarkdown ) );
            ExtraControl( rows, "Save board as Markdown", markdown, "" );
            await Task.CompletedTask;
        } );
    }

    private static async Task BindingProblems( StringBuilder rows )
    {
        var config = new AppConfig
        {
            Keybindings = new AppConfig( ).Keybindings
                .SetItem( new CommandId( CommandIds.ToolPen ), ["Ctrl+K"] )
                .SetItem( new CommandId( CommandIds.ToolShapePen ), ["Ctrl+Nonsense"] )
                .SetItem( new CommandId( "unknown.command" ), ["A"] )
                .SetItem( CommandSpecifications.All.First( command => !command.Bindable ).Id, ["B"] )
        };

        await KeybindingsPageTests.Run( async host =>
        {
            BindingCapture( rows, "Invalid collision and unsupported rows", host );
            host.Click( KeybindingNames.Filter( KeybindingFilter.Conflicts ) );
            BindingCapture( rows, "Keep shared shortcut", host );
            host.Click( KeybindingNames.ResetAll );
            BindingCapture( rows, "Reset several", host );
            host.Click( KeybindingNames.ResetCancel );
            SettingsWindowTests.Type( host.Find<TextBox>( KeybindingNames.Search ), "Pen tool" );
            host.Click( KeybindingNames.ResetShown );
            BindingCapture( rows, "Reset shown", host );
            await Task.CompletedTask;
        }, config );

        var resetConfig = new AppConfig
        {
            Keybindings = new AppConfig( ).Keybindings
                .SetItem( new CommandId( CommandIds.ToolPen ), ["Ctrl+Shift+Alt+8"] )
                .SetItem( new CommandId( CommandIds.ToolShapePen ), ["F"] )
        };

        await KeybindingsPageTests.Run( async host =>
        {
            SettingsWindowTests.Type( host.Find<TextBox>( KeybindingNames.Search ), CommandIds.ToolPen );
            host.Click( KeybindingNames.ResetShown );
            BindingCapture( rows, "Reset takes another shortcut", host );
            await Task.CompletedTask;
        }, resetConfig );

        var shared = new AppConfig
        {
            Keybindings = new AppConfig( ).Keybindings.SetItem( new CommandId( CommandIds.ToolShapePen ), ["Ctrl+K"] )
        };

        await KeybindingsPageTests.Run( async host =>
        {
            host.Click( KeybindingNames.Of( KeybindingNames.Chip, CommandIds.ToolPen, 0 ) );
            host.Press( Key.K, RawInputModifiers.Control, PhysicalKey.K );
            BindingCapture( rows, "Several owners of one chord", host );
            await Task.CompletedTask;
        }, shared );
    }

    private static void BindingCapture( StringBuilder rows, string scope, KeybindingsPageTests.Host host )
    {
        host.Window.UpdateLayout( );
        var toolbar = host.Page.View.Children.OfType<StackPanel>( ).Single( panel => ContainsNamedControl( panel, KeybindingNames.Search ) );
        ExtraControl( rows, scope, toolbar, "" );
        ExtraControl( rows, scope, host.Find<Button>( DragKeybindingNames.Suggest ), "" );
        ExtraControl( rows, scope, host.Find<Border>( KeybindingNames.Of( KeybindingNames.Row, CommandIds.ToolPen ) ), "" );
        ExtraControl( rows, scope, host.Find<Border>( KeybindingNames.Of( KeybindingNames.Row, CommandIds.ToolShapePen ) ), "" );
        if ( scope == "Suggested shape keys preview" )
        {
            var preview = host.Page.View.Children.OfType<StackPanel>( ).Single( panel => ContainsNamedControl( panel, DragKeybindingNames.Apply ) );
            ExtraControl( rows, scope, preview, "" );
        }

        if ( scope == "Invalid collision and unsupported rows" )
        {
            var unsupported = host.Page.View.Children.OfType<Border>( ).Single( HasUnsupportedEntry );
            ExtraControl( rows, scope, unsupported, "" );
        }
    }

    private static bool ContainsNamedControl( Control root, string name ) => root
        .GetVisualDescendants( )
        .OfType<Control>( )
        .Any( control => control.Name == name );

    private static bool HasUnsupportedEntry( Border card ) => card
        .GetVisualDescendants( )
        .OfType<Button>( )
        .Any( button => button.Name?.StartsWith( KeybindingNames.Remove, StringComparison.Ordinal ) == true );

    private static async Task LayoutSurfaces( StringBuilder rows )
    {
        await SettingsWindowTests.With( async ( window, document, paths ) =>
        {
            EditorTests.SelectSection( window, SettingsCatalogNames.Toolbar );
            ExtraPage( rows, "Layout grid defaults", window, paths );
            var cell = ToolbarNames.Cell( ToolbarNames.LayoutRow( "presets" ), ToolbarLayout.Simple );
            AboutWindowTests.Find<CheckBox>( window, cell ).IsChecked = false;
            document.Update( config => config with
            {
                Toolbar = config.Toolbar
                    .WithItemShownIn( ToolbarLayout.Simple, CommandIds.ToolPen, false ) with
                {
                    ItemOrder = [CommandIds.ToolPen, "future_item"]
                }
            } );
            window.Rebuild( );
            ExtraPage( rows, "Layout modified and unknown item", window, paths );
            document.Update( config => config with
            {
                Toolbar = config.Toolbar.WithItemShownIn( ToolbarLayout.Regular, CommandIds.ToolPen, false )
            } );
            window.Rebuild( );
            ExtraPage( rows, "Several layouts hidden", window, paths );
            foreach ( var result in ToolbarLayoutsSearch.Items( ConfiguratorText.English ) )
            {
                rows.AppendLine( $"Layout search | {result.Key} | {result.Label} | {result.Description}".TrimEnd( ) );
            }

            await Task.CompletedTask;
        } );
    }
}
