using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

/// <summary>A language's catalogue is built once: every complete save resolves the saved language again only to compare it.</summary>
public sealed class ConfiguratorLanguagesTests
{
    [Fact]
    public void ResolvingALanguageAgainReturnsTheCatalogueBuiltTheFirstTime( )
    {
        var built = 0;
        var languages = new ConfiguratorLanguages( new Dictionary<string, Func<ConfiguratorText>>
        {
            [UiLanguageNames.English] = ( ) => Count( ref built )
        } );

        var first = languages.Resolve( UiLanguageNames.English, new( ) );
        var second = languages.Resolve( UiLanguageNames.English, new( ) );

        Assert.Same( first, second );
        Assert.Equal( 1, built );
    }

    [Fact]
    public void EveryChineseSaveSharesOneShippedChineseCatalogue( )
    {
        var first = ConfiguratorLanguages.Shipped.Resolve( UiLanguageNames.SimplifiedChinese, new( ) );
        var second = ConfiguratorLanguages.Shipped.Resolve( UiLanguageNames.SimplifiedChinese, new( ) );

        Assert.Equal( UiLanguageNames.SimplifiedChinese, first.Language );
        Assert.Same( first, second );
    }

    private static ConfiguratorText Count( ref int built )
    {
        built++;

        return ConfiguratorText.English;
    }
}
