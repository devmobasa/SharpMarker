using SharpMarker.Configurator.Model;

namespace SharpMarker.Configurator;

/// <summary>Builds and retains generated section views together when the catalogue hosts several configuration sections on one page.</summary>
internal static class GeneratedPageBuilder
{
    /// <summary>One generated page can host additional configuration sections without changing their field identities or owners.</summary>
    internal static GeneratedSettingsPage Build( string section, ConfigSnapshot snapshot, GeneratedPageHost host, Dictionary<string, ISettingsPage> pages )
    {
        var page = new GeneratedSettingsPage( section, snapshot.Section( section ), host );
        foreach ( var child in SettingsSections.EmbeddedIn( section ) )
        {
            var embedded = new GeneratedSettingsPage( child, snapshot.Section( child ), host, embedded: true );
            pages[child] = embedded;

            page.View.Children.Add( embedded.View );
        }

        return page;
    }

    /// <summary>Builds each missing owning page once, including requests naming one of its embedded configuration sections.</summary>
    internal static HashSet<string> AddMissing( IEnumerable<string> sections, Dictionary<string, ISettingsPage> pages, Func<string, ISettingsPage> build )
    {
        var missing = sections
            .Select( SettingsSections.PageOf )
            .Where( section => !pages.ContainsKey( section ) )
            .ToHashSet( StringComparer.Ordinal );

        foreach ( var section in missing )
        {
            pages[section] = build( section );
        }

        return missing;
    }
}
