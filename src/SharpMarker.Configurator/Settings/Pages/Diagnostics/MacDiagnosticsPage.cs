using Avalonia.Controls;
using SharpMarker.Config;
using SharpMarker.Configurator.Model;

namespace SharpMarker.Configurator;

internal sealed class MacDiagnosticsPage : ISettingsPage
{
    internal MacDiagnosticsPage( ConfiguratorText text )
    {
        var page = SettingsLayout.Page( SettingsCatalog.Title( ConfiguratorSections.Diagnostics, text ), "" );
        page.Children.Add( new CliPathCard( text.Diagnostics.CliPath, mac: true ).View );

        View = page;
    }

    public Control View { get; }

    internal static bool IsSearchResultSupported( SearchResult result ) =>
        result.Section != ConfiguratorSections.Diagnostics || result.Kind == SearchKind.Section;
}
