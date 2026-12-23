using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using SharpMarker.Config;
using static SharpMarker.Configurator.Tests.KeybindingsPageTests;

namespace SharpMarker.Configurator.Tests;

public sealed class DragShortcutSettingsTests
{
    [AvaloniaFact]
    public async Task DefaultToolDragLinkRevealsItsInheritedDrawingField( )
    {
        await SettingsWindowTests.With( async ( window, _, _ ) =>
        {
            EditorTests.SelectSection( window, ConfiguratorSections.Keybindings );
            var link = AboutWindowTests.Find<Button>( window, KeybindingNames.Of( DragKeybindingNames.EditDrags, CommandIds.ToolArrow ) );
            AboutWindowTests.Click( link );
            await AboutWindowTests.Settle( );
            var field = AboutWindowTests.Find<ComboBox>( window, FieldNames.Of( SettingsCatalogNames.Drawing, "ctrlShiftDragTool" ) );
            Assert.True( field.IsKeyboardFocusWithin );
        } );
    }

    [Fact]
    public void SuggestionsCheckAllCommandsIncludingPaletteAndHoldBindingsAndNeverStealAKey( )
    {
        var config = new AppConfig( );
        config = config with
        {
            Keybindings = config.Keybindings
                .SetItem( new( CommandIds.InputOpenCommandPalette ), ["A"] )
                .SetItem( new( CommandIds.ToolHoldEraser ), ["L"] )
        };
        var model = new KeybindingEditor( config );
        var suggestions = model.SuggestShapeKeys( );
        Assert.Contains( suggestions, row => row.Command.Value == "tool.arrow" && row.Owners.Any( id => id.Value == "input.open-command-palette" ) );
        Assert.Contains( suggestions, row => row.Command.Value == "tool.line" && row.Owners.Any( id => id.Value == "tool.hold-eraser" ) );
        Assert.All( suggestions, row => Assert.False( row.CanAssign ) );
        Assert.Same( config, model.ApplyShapeKeys( ) );
    }

    [Fact]
    public void SuggestionsOnlyFillUnboundToolsWhenTheirProposedKeyIsFree( )
    {
        var config = new AppConfig( );
        config = config with
        {
            Keybindings = config.Keybindings
                .SetItem( new( CommandIds.ToolLine ), ["F7"] )
                .SetItem( new( CommandIds.StyleSetColorRed ), [] )
        };
        var model = new KeybindingEditor( config );
        var result = model.ApplyShapeKeys( );
        Assert.Equal( ["F7"], result.Keybindings[new( "tool.line" )] );
        Assert.Equal( ["A"], result.Keybindings[new( "tool.arrow" )] );
        Assert.Equal( ["R"], result.Keybindings[new( "tool.rectangle" )] );
        Assert.False( result.Keybindings.ContainsKey( new( "tool.ellipse" ) ) );
        Assert.False( result.Keybindings.ContainsKey( new( "tool.polygon" ) ) );
        Assert.Empty( BindingValidation.Diagnose( result ) );
    }

    [AvaloniaFact]
    public async Task PreviewIsReadOnlyApplyEditsTheDraftAndDiscardUndoesIt( )
    {
        await Run( async host =>
        {
            var original = host.Config;
            host.Click( DragKeybindingNames.Suggest );
            Assert.Same( original, host.Config );
            host.Click( DragKeybindingNames.Apply );
            Assert.Equal( ["A"], host.Config.Keybindings[new( "tool.arrow" )] );
            Assert.Equal( 1, host.Changes );
            Assert.True( host.Find<Button>( DragKeybindingNames.Suggest ).IsFocused );
            await host.Document.ReloadAsync( discard: true );
            Assert.False( host.Document.Config.Keybindings.ContainsKey( new( "tool.arrow" ) ) );
        } );
    }

    [AvaloniaFact]
    public async Task PreviewNamesTheFreeKeysAndTheCommandsThatHoldTheOthers( )
    {
        await Run( async host =>
        {
            host.Click( DragKeybindingNames.Suggest );

            var apply = host.Find<Button>( DragKeybindingNames.Apply );
            var preview = Assert.IsType<StackPanel>( Assert.IsType<StackPanel>( apply.Parent ).Parent );
            var lines = preview.Children
                .OfType<TextBlock>( )
                .Select( line => line.Text );

            Assert.Equal( "Apply suggested keys", apply.Content );
            Assert.Equal(
            [
                "Line tool: skip L (used by Laser pointer)",
                "Arrow tool: assign A",
                "Rectangle tool: skip R (used by Colour: Red)",
                "Ellipse tool: skip O (used by Colour: Orange)",
                "Polygon: skip P (used by Colour: Pink)"
            ], lines );
            await Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task DrawingHintSettingCanBeFoundEditedAndDiscarded( )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            EditorTests.SelectSection( window, SettingsCatalogNames.Drawing );
            var field = AboutWindowTests.Find<CheckBox>( window, FieldNames.Of( SettingsCatalogNames.Drawing, "dragToolHints" ) );
            Assert.True( field.IsChecked );
            field.IsChecked = false;
            Assert.False( document.Config.Drawing.DragToolHints );
            Assert.Contains( SettingsSearch.Find( document.Config, "drag tool hints", ConfiguratorText.English ).SelectMany( group => group.Results ),
                result => result.Key == "dragToolHints" );
            await document.ReloadAsync( discard: true );
            Assert.True( document.Config.Drawing.DragToolHints );
        } );
    }

    [Fact]
    public void SuggestionActionIsSearchableInBothLanguages( )
    {
        foreach ( var text in new[] { ConfiguratorText.English, SimplifiedChineseEditorTests.Text( ) } )
        {
            var result = Assert.Single( SettingsSearch.Index( new( ), text ).Where( result => result.Kind == SearchKind.Action ) );
            Assert.Equal( "keybindings-suggest-shapes", result.Key );
            Assert.True( SettingsSearch.Matches( result.Text, SettingsSearch.Words( text.Keybindings.Drags.SuggestKeys ) ) );
        }
    }
}
