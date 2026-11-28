namespace SharpMarker.Config.Tests;

public sealed class HighlightPointerCommandTests
{
    [Fact]
    public void OnlyTheHighlightPointerDefaultsToCtrlAltH( )
    {
        var highlight = Assert.Single( CommandSpecifications.All, command => command.DefaultBindings.Contains( "Ctrl+Alt+H" ) );
        Assert.Equal( "present.toggle-highlight-pointer", highlight.Id.Value );
        Assert.Equal( "toggle_highlight_pointer", highlight.Name );
        Assert.Equal( ["Ctrl+Alt+H"], highlight.DefaultBindings );
        Assert.Equal( ["Ctrl+Shift+H"], CommandSpecifications.ByName[CommandNames.ToggleClickHighlights].DefaultBindings );
    }

    [Fact]
    public void ThePresentCommandHasBilingualLabelsForBothToggleStates( )
    {
        var id = new CommandId( "present.toggle-highlight-pointer" );
        var command = CommandSpecifications.ById[id];
        var english = EnglishCommandText.Instance.Entries[id];
        var chinese = new SimplifiedChineseCommandText( ).Entries[id];
        Assert.Equal( CommandGroups.Present, command.CategoryId );
        Assert.Equal( CommandVisibility.Menu | CommandVisibility.Toolbar | CommandVisibility.Palette | CommandVisibility.Help, command.Exposure );
        Assert.Equal( "Highlight pointer", english.Label );
        Assert.Equal( new ToggleLabels( "Turn on highlight pointer", "Turn off highlight pointer" ), english.Toggle );
        Assert.Equal( "高亮指针", chinese.Label );
        Assert.Equal( new ToggleLabels( "开启高亮指针", "关闭高亮指针" ), chinese.Toggle );
    }
}
