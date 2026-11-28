using SharpMarker.Config;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class SimplifiedChineseCommandSearchTests
{
    [Theory]
    [InlineData( "" )]
    [InlineData( "undo" )]
    [InlineData( "pen" )]
    [InlineData( "board" )]
    [InlineData( "width" )]
    public void EnglishAndEmptyQueriesKeepCanonicalCommandOrdering( string query )
    {
        var english = Scenario.Start( ).App.Commands.Search( query ).Select( command => command.Id );
        var chinese = Scenario.Start( uiText: UiText.SimplifiedChinese ).App.Commands.Search( query ).Select( command => command.Id );
        Assert.Equal( english, chinese );
    }

    [Theory]
    [InlineData( "形状笔", "tool.shape-pen" )]
    [InlineData( "长方形", "tool.rectangle" )]
    [InlineData( "光笔", "tool.highlighter" )]
    [InlineData( "放大镜", "present.increase-spotlight-magnification" )]
    [InlineData( "大镜", "present.increase-spotlight-magnification" )]
    [InlineData( "演示", "present.increase-spotlight-magnification" )]
    [InlineData( "privacy sanitized", "session.saveSanitizedCopy" )]
    [InlineData( "Shape Pen", "tool.shape-pen" )]
    [InlineData( "shape 识别", "tool.shape-pen" )]
    [InlineData( "pen 颜色", "boards.edit-board" )]
    [InlineData( "界面语言", "app.interface-language" )]
    [InlineData( "language", "app.interface-language" )]
    [InlineData( "locale", "app.interface-language" )]
    [InlineData( "chinese", "app.interface-language" )]
    [InlineData( "中文", "app.interface-language" )]
    [InlineData( "语言", "app.interface-language" )]
    [InlineData( "简体中文", "app.interface-language" )]
    [InlineData( "体中文", "app.interface-language" )]
    public void PaletteAndHelpFindChineseAndCanonicalEnglishWords( string query, string id )
    {
        var text = UiText.SimplifiedChinese;
        var commands = text.Commands;
        var identity = new CommandId( id );
        var config = new AppConfig( );
        config = config with { Keybindings = config.Keybindings.Add( identity, ["Ctrl+Alt+Shift+F10"] ) };
        var scenario = Scenario.Start( config, uiText: text );
        Assert.Contains( scenario.App.Commands.Search( query ), command => command.Id == identity );
        scenario.Command( CommandNames.ToggleHelp ).Text( query );
        Assert.Contains( commands.Entries[identity].Label, scenario.DisplayText( ) );
    }
}
