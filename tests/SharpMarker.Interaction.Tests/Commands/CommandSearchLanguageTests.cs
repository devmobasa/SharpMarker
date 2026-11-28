using SharpMarker.Config;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class CommandSearchLanguageTests
{
    [Theory]
    [InlineData( "language" )]
    [InlineData( "locale" )]
    [InlineData( "chinese" )]
    [InlineData( "中文" )]
    [InlineData( "语言" )]
    [InlineData( "简体中文" )]
    [InlineData( "体中文" )]
    public void RecoveryAliasesWorkInBothPaletteAndHelp( string query )
    {
        var scenario = Scenario.Start( );
        Assert.Contains( scenario.App.Commands.Search( query ), command => command.Id.Value == "app.interface-language" );
        scenario.Command( CommandNames.ToggleHelp ).Text( query );
        Assert.Contains( "Interface language…", scenario.DisplayText( ) );
    }

    [Theory]
    [InlineData( "画笔" )]
    [InlineData( "工具" )]
    [InlineData( "墨迹" )]
    [InlineData( "说明" )]
    [InlineData( "𠀀" )]
    [InlineData( "画笔 说明" )]
    [InlineData( "pen 说明" )]
    public void PaletteMatchesTranslatedMetadataAndKeepsEnglishCommandSearch( string query )
    {
        var text = UiText.English with { Commands = new SearchLanguageFixture( ) };
        var scenario = Scenario.Start( uiText: text );
        Assert.Contains( scenario.App.Commands.Search( query ), command => command.Id.Value == CommandIds.ToolPen );
    }

    [Theory]
    [InlineData( "工具" )]
    [InlineData( "墨迹" )]
    [InlineData( "说明" )]
    [InlineData( "𠀀" )]
    [InlineData( "画笔 说明" )]
    public void HelpFiltersAllTranslatedMetadataThroughTheRealPanel( string query )
    {
        var text = UiText.English with { Commands = new SearchLanguageFixture( ) };
        var scenario = Scenario.Start( uiText: text ).Command( CommandNames.ToggleHelp ).Text( query );
        Assert.Contains( "选择画笔", scenario.DisplayText( ) );
    }
}
