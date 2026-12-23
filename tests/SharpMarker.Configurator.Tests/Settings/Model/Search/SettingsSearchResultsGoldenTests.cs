using System.Text;
using SharpMarker.Config;
using SharpMarker.TestSupport;

namespace SharpMarker.Configurator.Tests;

/// <summary>
/// What the English settings search finds and in which order, by identity. The rows hold no captions, so a new setting adds a few rows and
/// a reworded one changes rows only where the search finds something else.
/// </summary>
public sealed class SettingsSearchResultsGoldenTests
{
    private const string IndexScope = "index";

    private static readonly string[] Queries = ["language", "halo", "pen", "layout", "board", "pdf", "save", ""];

    [Fact]
    public void QueriesAndTheIndexKeepTheirResultsInOrder( )
    {
        var config = new AppConfig( );
        var text = ConfiguratorText.English;
        var rows = new StringBuilder( );

        foreach ( var query in Queries )
        {
            var groups = SettingsSearch.Find( config, query, text );
            AppendRows( rows, query, groups.SelectMany( group => group.Results ) );
        }

        AppendRows( rows, IndexScope, SettingsSearch.Index( config, text ) );

        GoldenFile.AssertMatches( rows.ToString( ), nameof( SettingsSearchResultsGoldenTests ) );
    }

    private static void AppendRows( StringBuilder rows, string scope, IEnumerable<SearchResult> results )
    {
        foreach ( var result in results )
        {
            rows.Append( $"{scope} | {result.Section} | {result.Kind} | {result.Key}\n" );
        }
    }
}
