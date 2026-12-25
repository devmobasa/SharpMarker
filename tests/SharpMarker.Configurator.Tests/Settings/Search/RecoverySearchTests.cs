using SharpMarker.Config;
using SharpMarker.TestSupport;

namespace SharpMarker.Configurator.Tests;

public sealed class RecoverySearchTests
{
    [Theory]
    [InlineData( "language" )]
    [InlineData( "locale" )]
    [InlineData( "chinese" )]
    [InlineData( "中文" )]
    [InlineData( "语言" )]
    [InlineData( "简体中文" )]
    [InlineData( "体中文" )]
    public void UnrelatedTranslationsKeepRecoveryAliasesInBothSettingsSearches( string query )
    {
        var text = ConfiguratorText.English with
        {
            Commands = new RecoveryLanguageFixture( ),
            Interface = TransformedText.Of( InterfaceText.English, _ => "陌生文字" )
        };
        var results = SettingsSearch.Find( new AppConfig( ), query, text ).SelectMany( group => group.Results ).ToArray( );
        Assert.Contains( results, result => result is { Kind: SearchKind.Command, Key: "app.interface-language" } );
        Assert.Contains( results, result => result is { Kind: SearchKind.Setting, Section: "ui", Key: "language" } );
        Assert.Contains( new KeybindingEditor( new AppConfig( ) ).Query( KeybindingFilter.All, query, text.Commands ),
            entry => entry.Command.Id.Value == "app.interface-language" );
    }
}
