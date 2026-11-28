using SharpMarker.Config;

namespace SharpMarker.Configurator.Model;

/// <summary>Search metadata for the layout grid and items editor, using stable keys and selected captions.</summary>
internal static class ToolbarLayoutsSearch
{
    internal const string CardKey = "card";

    internal static IEnumerable<SearchResult> Items( ConfiguratorText text )
    {
        var canonical = text.CanonicalSearch;

        yield return Result( CardKey, text.ToolbarLayouts.Title, text.ToolbarLayouts.Description,
            canonical.ToolbarLayouts.Title, canonical.ToolbarLayouts.Description, text );

        foreach ( var row in ToolbarLayoutSettings.Rows )
        {
            var englishDescription = canonical.Setting( ToolbarLayoutSettings.Section, row.Key ).Description;

            yield return Result( row.Key, text.ToolbarLayouts.SearchLabel( row.Label( text.ToolbarLayouts ) ), row.Description( text ),
                canonical.ToolbarLayouts.SearchLabel( row.Label( canonical.ToolbarLayouts ) ), englishDescription, text );
        }

        yield return ItemsResult( text );
    }

    private static SearchResult ItemsResult( ConfiguratorText text )
    {
        var description = SettingsCatalog.Setting( ToolbarLayoutSettings.Section, ToolbarLayoutSettings.ItemsKey, text ).Description;
        var label = text.ToolbarLayouts.SearchLabel( text.ToolbarLayouts.Items );
        var canonical = text.CanonicalSearch;
        var search = string.Join( '\n', label, text.ToolbarLayouts.ItemsAlias, description, ToolbarLayoutSettings.ItemsKey,
            LayoutNames( text.ToolbarLayouts, text.ConfigurationChoices ), canonical.ToolbarLayouts.SearchLabel( canonical.ToolbarLayouts.Items ),
            canonical.ToolbarLayouts.ItemsAlias, canonical.Setting( ToolbarLayoutSettings.Section, ToolbarLayoutSettings.ItemsKey ).Description,
            LayoutNames( canonical.ToolbarLayouts, canonical.ConfigurationChoices ) );

        return new SearchResult( ToolbarLayoutSettings.Section, SearchKind.Setting, label, description, ToolbarLayoutSettings.ItemsKey, search )
        {
            Breadcrumb = Breadcrumb( text, text.Structure.Groups[StructureNames.Contents].Title ),
            Requires = Prerequisite( text )
        };
    }

    private static SearchResult Result( string key, string label, string description, string englishLabel, string englishDescription, ConfiguratorText text ) =>
        new( ToolbarLayoutSettings.Section, SearchKind.Layout, label, description, key,
            string.Join( '\n', label, description, key, text.ToolbarLayouts.Title, LayoutNames( text.ToolbarLayouts, text.ConfigurationChoices ),
                englishLabel, englishDescription, text.CanonicalSearch.ToolbarLayouts.Title,
                LayoutNames( text.CanonicalSearch.ToolbarLayouts, text.CanonicalSearch.ConfigurationChoices ) ) )
        {
            Breadcrumb = Breadcrumb( text, text.ToolbarLayouts.Title ),
            Requires = Prerequisite( text )
        };

    private static string Prerequisite( ConfiguratorText text ) => text.Structure.Requires( SettingsCatalog.Caption( StructureNames.Enabled, text ) );

    private static string Breadcrumb( ConfiguratorText text, string group ) =>
        SettingsCatalog.Title( ToolbarLayoutSettings.Section, text ) + StructureNames.BreadcrumbSeparator + group;

    private static string LayoutNames( ToolbarLayoutsText text, ConfigurationChoicesText choices ) =>
        string.Join( ' ', ToolbarConfig.GridLayouts.Select( layout => text.LayoutWords( choices.ToolbarLayouts[layout] ) ) );
}
