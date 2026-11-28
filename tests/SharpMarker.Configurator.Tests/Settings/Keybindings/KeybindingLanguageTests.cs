using System.Globalization;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using SharpMarker.Config;
using SharpMarker.TestSupport;

namespace SharpMarker.Configurator.Tests;

/// <summary>Exercises the selected snapshot through the Settings window and its real inline editors.</summary>
public sealed class KeybindingLanguageTests
{
    [AvaloniaFact]
    public async Task EveryBindingSurfaceUsesSelectedTextWithStableControlIdentities( )
    {
        await SettingsWindowTests.WithText( ConfiguratorTestText.Pseudo( ), async ( window, document, _ ) =>
        {
            ProbePage( window );
            var add = Find<Button>( window, KeybindingNames.Of( KeybindingNames.Add, CommandIds.ToolPen ) );
            Assert.Equal( "add_tool_pen", add.Name );
            Assert.Equal( "add_tool_pen", ControlAutomationPeer.CreatePeerForElement( add )!.GetAutomationId( ) );
            Assert.Equal( "[!! Add a shortcut for [!! Pen tool !!] !!]", AutomationProperties.GetName( add ) );
            Click( window, KeybindingNames.Of( KeybindingNames.Chip, CommandIds.ToolPen, 0 ) );
            ProbePage( window );
            window.KeyPress( Key.OemSemicolon, RawInputModifiers.Shift, PhysicalKey.Semicolon, null );
            ProbePage( window );
            Assert.Equal( "[!! [!! Shift turns ; into another character, so the shortcut would never trigger !!]. " +
                          "Try another key, or press Esc to cancel. !!]", Find<TextBlock>( window,
                KeybindingNames.Of( KeybindingNames.RecorderError, CommandIds.ToolPen ) ).Text );
            window.KeyRelease( Key.OemSemicolon, RawInputModifiers.None, PhysicalKey.Semicolon, null );
            window.KeyPress( Key.K, RawInputModifiers.Control, PhysicalKey.K, null );
            ProbePage( window );
            Assert.Equal( "conflict_replace_tool_pen", Find<Button>( window,
                KeybindingNames.Of( KeybindingNames.ConflictReplace, CommandIds.ToolPen ) ).Name );
            Click( window, KeybindingNames.Of( KeybindingNames.ConflictCancel, CommandIds.ToolPen ) );
            Click( window, KeybindingNames.Of( KeybindingNames.EditText, CommandIds.ToolPen ) );
            ProbePage( window );
            foreach ( var input in new[] { "Ctrl+Nonsense", "Ctrl+A+B", "Ctrl", "MouseLeft" } )
            {
                SettingsWindowTests.Type( Find<TextBox>( window, KeybindingNames.Of( KeybindingNames.TextEditor, CommandIds.ToolPen ) ), input );
                ProbePage( window );
                Assert.False( Find<Button>( window, KeybindingNames.Of( KeybindingNames.TextApply, CommandIds.ToolPen ) ).IsEnabled );
            }

            SettingsWindowTests.Type( Find<TextBox>( window, KeybindingNames.Of( KeybindingNames.TextEditor, CommandIds.ToolPen ) ), "Ctrl+K, Ctrl+W" );
            Click( window, KeybindingNames.Of( KeybindingNames.TextApply, CommandIds.ToolPen ) );
            ProbePage( window );
            Click( window, KeybindingNames.Of( KeybindingNames.ConflictCancel, CommandIds.ToolPen ) );
            Click( window, KeybindingNames.Find );
            ProbePage( window );
            window.KeyPress( Key.D9, RawInputModifiers.Control | RawInputModifiers.Alt | RawInputModifiers.Shift, PhysicalKey.Digit9, null );
            ProbePage( window );
            Click( window, KeybindingNames.FindClear );
            document.Update( config => config with
            {
                Keybindings = config.Keybindings
                    .SetItem( new CommandId( CommandIds.ToolPen ), ["Ctrl+K"] )
                    .SetItem( new CommandId( CommandIds.ToolShapePen ), ["Ctrl+Nonsense"] )
                    .SetItem( new CommandId( "unknown.command" ), ["F"] )
            } );
            window.Rebuild( );
            ProbePage( window );
            Selected( Find<TextBlock>( window, EditorNames.SaveDetail ).Text );
            Click( window, KeybindingNames.Filter( KeybindingFilter.Conflicts ) );
            ProbePage( window );
            Click( window, KeybindingNames.ResetAll );
            ProbePage( window );
            Click( window, KeybindingNames.ResetCancel );
            SettingsWindowTests.Type( Find<TextBox>( window, KeybindingNames.Search ), "unmatched query" );
            ProbePage( window );
            await Task.CompletedTask;
        }, section: ConfiguratorSections.Keybindings );
    }

    [AvaloniaFact]
    public async Task ToolbarLayoutsUseSelectedCaptionsHelpSearchAndStableIds( )
    {
        var text = ConfiguratorTestText.Pseudo( );
        await SettingsWindowTests.WithText( text, async ( window, document, _ ) =>
        {
            ProbePage( window );
            var id = ToolbarNames.Cell( ToolbarNames.LayoutRow( "presets" ), ToolbarLayout.Simple );
            var cell = Find<CheckBox>( window, id );
            Assert.Equal( id, cell.Name );
            Assert.Equal( id, ControlAutomationPeer.CreatePeerForElement( cell )!.GetAutomationId( ) );
            Assert.Equal( "[!! [!! Show presets !!] in [!! Simple !!] !!]", AutomationProperties.GetName( cell ) );
            var layout = Find<ComboBox>( window, "toolbar_layout" );
            Assert.True( layout.IsEffectivelyVisible );
            Assert.Contains( layout.GetVisualDescendants( ).OfType<TextBlock>( ), block =>
                block.IsEffectivelyVisible && block.Text == "[!! Regular !!]" );
            cell.IsChecked = false;
            ProbePage( window );
            document.Update( config => config with
            {
                Toolbar = config.Toolbar.WithItemShownIn( ToolbarLayout.Simple, CommandIds.ToolPen, false ) with
                {
                    ItemOrder = [CommandIds.ToolPen, "future_item"]
                }
            } );
            window.Rebuild( );
            ProbePage( window );
            document.Update( config => config with
            {
                Toolbar = config.Toolbar.WithItemShownIn( ToolbarLayout.Regular, CommandIds.ToolPen, false )
            } );
            window.Rebuild( );
            ProbePage( window );
            foreach ( var result in ToolbarLayoutsSearch.Items( text ) )
            {
                Selected( result.Label );
                Selected( result.Description );
            }

            var row = Find<Button>( window, ToolbarNames.LayoutRow( "presets" ) );
            Selected( AutomationProperties.GetHelpText( row ) );
            await Task.CompletedTask;
        }, section: SettingsCatalogNames.Toolbar );
    }

    [Fact]
    public void LayoutCaptionTablesCoverEveryIdAndNumbersStayInvariant( )
    {
        var text = ConfiguratorText.English;
        Assert.Equal( Enum.GetValues<ToolbarLayoutSetting>( ).Order( ), text.ToolbarLayouts.Settings.Keys.Order( ) );
        Assert.Equal( ToolbarCatalog.EveryLayoutGroups( new ToolbarConfig( ) ).Select( group => group.Id ).Order( ),
            text.ToolbarLayouts.Groups.Keys.Order( ) );
        var previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo( "de-DE" );
            Assert.Equal( "Reset 1000 shortcuts?", text.Keybindings.ResetQuestion( 1000, [] ) );
            Assert.Equal( "Reset shown (1000)", text.Keybindings.ShownCount( 1000 ) );
            Assert.Equal( "Modified, 1000", text.Keybindings.FilterCount( "Modified", 1000 ) );
            Assert.Equal( "1000 hidden in Simple", text.ToolbarLayouts.HiddenIn( 1000, "Simple" ) );
            Assert.True( KeybindingSyntax.TryParse( "Ctrl+F12", out var parsed, out _ ) );
            Assert.Equal( "Ctrl+F12", parsed.Display );
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    [AvaloniaFact]
    public async Task BindingSearchMatchesSelectedLabelsCategoriesDescriptionsKeywordsAndEnglish( )
    {
        var text = ConfiguratorTestText.Pseudo( ) with { Commands = new SearchLanguageFixture( ) };
        await SettingsWindowTests.WithText( text, async ( window, _, _ ) =>
        {
            foreach ( var query in new[] { "选择画笔", "图工具", "通墨迹", "𠀀说明", "pen 画笔" } )
            {
                SettingsWindowTests.Type( Find<TextBox>( window, KeybindingNames.Search ), query );
                var rows = window.GetVisualDescendants( ).OfType<Border>( )
                    .Where( row => row.IsEffectivelyVisible && row.Name?.StartsWith( KeybindingNames.Row, StringComparison.Ordinal ) == true )
                    .ToArray( );
                Assert.Equal( "row_tool_pen", Assert.Single( rows ).Name );
            }

            await Task.CompletedTask;
        }, section: ConfiguratorSections.Keybindings );
    }

    private static void ProbePage( Window window )
    {
        window.UpdateLayout( );
        var page = Assert.IsAssignableFrom<Control>( Find<ScrollViewer>( window, EditorNames.SettingsPage ).Content );
        var values = page.GetSelfAndVisualDescendants( ).OfType<Control>( )
            .Where( control => control.IsEffectivelyVisible )
            .SelectMany( control => TextOf( control ).Select( value => (Control: control, Value: value) ) )
            .Where( pair => !string.IsNullOrWhiteSpace( pair.Value ) )
            .ToArray( );
        Assert.NotEmpty( values );
        Assert.All( values.Where( pair => !IsInvariant( pair.Control, pair.Value! ) ), pair =>
            Assert.True( pair.Value!.StartsWith( "[!! ", StringComparison.Ordinal ),
                pair.Control.GetType( ).Name + ":" + pair.Control.Name + ": " + pair.Value ) );
    }

    private static bool IsInvariant( Control control, string value )
    {
        if ( control is TextBlock && control.FindAncestorOfType<Button>( )?.Name?.StartsWith( KeybindingNames.Chip, StringComparison.Ordinal ) == true )
        {
            return true;
        }

        if ( double.TryParse( value, NumberStyles.Float, CultureInfo.InvariantCulture, out _ ) || value is "+" or "…" or "/" )
        {
            return true;
        }

        return value.Split( '+' ).All( IsKeyToken );
    }

    private static bool IsKeyToken( string value ) =>
        value is "…" or "Ctrl" or "Shift" or "Alt" or "Super" || KeybindingSyntax.TryParse( value, out _, out _ ) ||
        MouseButtonNames.All.Any( token => MouseButtonNames.ToLabel( token ) == value );

    private static IEnumerable<string?> TextOf( Control control ) =>
    [
        control is TextBlock block ? block.Text : null,
        control is ContentControl { Content: string content, ContentTemplate: null } ? content : null,
        control is TextBox box ? box.PlaceholderText : null,
        ToolTip.GetTip( control ) as string,
        AutomationProperties.GetName( control ),
        AutomationProperties.GetHelpText( control )
    ];

    private static void Selected( string? text ) => Assert.StartsWith( "[!! ", text, StringComparison.Ordinal );

    private static T Find<T>( Window window, string name ) where T : Control => AboutWindowTests.Find<T>( window, name );

    private static void Click( Window window, string name )
    {
        if ( name == KeybindingNames.ResetAll )
        {
            KeybindingMenuTestActions.ResetAll( window );

            return;
        }

        AboutWindowTests.Click( Find<Button>( window, name ) );
    }
}
