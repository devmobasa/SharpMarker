using SharpMarker.Config;

namespace SharpMarker.Configurator.Model;

/// <summary>Searchable diagnostics cards are runtime information, separate from the metadata of JSON settings.</summary>
internal static class DiagnosticsSearch
{
    internal static IEnumerable<SearchResult> Items( ConfiguratorText text )
    {
        foreach ( var key in new[] { DiagnosticsNames.SummaryKey, DiagnosticsNames.CommandsKey, DiagnosticsNames.PerformanceKey } )
        {
            var selected = SettingsSearchMetadata.Diagnostic( text.Diagnostics, key );
            var canonical = SettingsSearchMetadata.Diagnostic( text.CanonicalSearch.Diagnostics, key );
            var words = string.Join( ' ', selected.Title, selected.Description, canonical.Title, canonical.Description );

            yield return new( ConfiguratorSections.Diagnostics, SearchKind.Setting, selected.Title, selected.Description, key, words );
        }
    }
}
