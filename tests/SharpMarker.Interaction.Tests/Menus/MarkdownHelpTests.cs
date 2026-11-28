using SharpMarker.Config;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class MarkdownHelpTests
{
    [Theory]
    [InlineData( false, false )]
    [InlineData( false, true )]
    [InlineData( true, false )]
    [InlineData( true, true )]
    public void HelpAndQuickHelpExplainSelectionScopeAndListsInBothLanguages( bool chinese, bool quick )
    {
        var ui = chinese ? UiText.SimplifiedChinese : UiText.English;
        var s = Scenario.Start( size: new( 1600, 2400 ), uiText: ui );
        s.Command( quick ? CommandNames.ToggleQuickHelp : CommandNames.ToggleHelp );
        var rows = s.App.Build( ).Select( node => node.Payload ).OfType<WidgetVisual>( );
        Assert.Contains( rows, row => row.Detail?.EndsWith( ui.CommandPanel.Markdown[MarkdownTextKey.Help], StringComparison.Ordinal ) == true );
        Assert.Contains( rows, row => row.Detail?.EndsWith( ui.CommandPanel.MarkdownExport[MarkdownExportTextKey.Help], StringComparison.Ordinal ) == true );
    }

    [Theory]
    [InlineData( false, "copy markdown" )]
    [InlineData( true, "复制 Markdown" )]
    public void CommandIsSearchableInBothLanguagesAndInBothMenusAndBindableWithoutADefaultKey( bool chinese, string query )
    {
        var ui = chinese ? UiText.SimplifiedChinese : UiText.English;
        var s = Scenario.Start( uiText: ui );
        var command = s.App.Commands.Get( CommandNames.CopyAsMarkdown );
        Assert.Empty( command.Specification.DefaultBindings );
        Assert.Contains( command, s.App.Commands.Search( query ) );
        Assert.Contains( MenuEntries.For( "selection", ui.Menus ), row => row.Command == CommandNames.CopyAsMarkdown );
        Assert.Contains( MenuEntries.For( "share", ui.Menus ), row => row.Command == CommandNames.CopyAsMarkdown );
        var config = new AppConfig { Keybindings = new AppConfig( ).Keybindings.SetItem( new( "edit.copy-as-markdown" ), ["Ctrl+Alt+Shift+M"] ) };

        s.App.ApplyConfiguration( config );
        Assert.Empty( s.App.Commands.BindingIssues );
        s.Key( "Ctrl+Alt+Shift+M" );
        Assert.Equal( ui.CommandPanel.Markdown[MarkdownTextKey.Empty], s.App.State.Notices.Text );
    }
}
