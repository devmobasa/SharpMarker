using SharpMarker.Config;
using SharpMarker.TestSupport;

namespace SharpMarker.Configurator.Tests;

public sealed class SettingsSearchLanguageTests
{
    [Theory]
    [InlineData( "画笔" )]
    [InlineData( "工具" )]
    [InlineData( "墨迹" )]
    [InlineData( "说明" )]
    [InlineData( "𠀀" )]
    [InlineData( "画笔 说明" )]
    [InlineData( "pen 说明" )]
    public void TranslatedCommandFieldsAndEnglishNamesLeadToTheSameStableResult( string query )
    {
        var text = ConfiguratorText.English with { Commands = new SearchLanguageFixture( ) };
        var results = SettingsSearch.Find( new AppConfig( ), query, text );
        var command = Assert.Single( results.SelectMany( group => group.Results ), result => result.Key == CommandIds.ToolPen );
        Assert.Equal( "选择画笔", command.Label );
        Assert.StartsWith( "绘图工具 · ", command.Description, StringComparison.Ordinal );
        Assert.Equal( SearchKind.Command, command.Kind );
    }

    [Theory]
    [InlineData( "English" )]
    [InlineData( "简体中文" )]
    [InlineData( "语言" )]
    [InlineData( "locale" )]
    public void EndonymsAndLanguageWordsFindTheLanguageField( string query )
    {
        var groups = SettingsSearch.Find( new AppConfig( ), query, ConfiguratorText.English );
        Assert.Contains( groups.SelectMany( group => group.Results ), result => result is { Section: "ui", Key: "language" } );
    }

    [Fact]
    public void SupplementaryHanMatchesAndHighlightsOnlyWholeScalars( )
    {
        var words = SettingsSearch.Words( "𠀀 说明" );
        Assert.True( SettingsSearch.Matches( "绘制𠀀说明", words ) );
        Assert.Equal( [(2, 4)], SettingsSearch.Spans( "绘制𠀀说明", words ) );
        Assert.False( CjkSearch.IsWordStart( "绘制𠀀说明", 3 ) );
        Assert.False( SettingsSearch.Matches( "opens", SettingsSearch.Words( "pen" ) ) );
        Assert.Empty( SettingsSearch.Find( new AppConfig( ), " ", ConfiguratorText.English ) );
    }
}
