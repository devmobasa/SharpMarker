using Avalonia;
using Avalonia.Controls;
using SharpMarker.Configurator.Model;
using ConfigTokens = global::SharpMarker.Config;

namespace SharpMarker.Configurator;

/// <summary>
/// A setting's row with its modified marker, built one way for the generated pages, the Boards page and the Colour profiles page: the
/// caption from the catalog, the control named for the setting, the marker with its reset, the labels beside the control, and the indent of
/// a row below the switch it needs. A page adds its own notes to the labels before the row is attached.
/// </summary>
internal static class SettingRowBuilder
{
    /// <summary>A built row and its marker, which the page shows and hides as the setting differs from its default.</summary>
    internal sealed record Built( Border Row, SettingMarker Marker );

    /// <summary>A setting's caption: the catalog's label, else the caption its key gives.</summary>
    internal static string Label( string section, string key, ConfiguratorText text ) =>
        SettingsCatalog.Setting( section, key, text ).Label ?? SettingsCatalog.Caption( key, text );

    /// <param name="control">The control that edits the setting, named for it unless it has a name.</param>
    /// <param name="view">What the row shows beside its labels: the control, or a composite that holds it.</param>
    /// <param name="defaultText">The default as the control shows it, for the reset's tip.</param>
    /// <param name="addNotes">Adds the page's notes below the label and description.</param>
    internal static Built Build( string section, string key, Control control, Control view, string defaultText, Action reset, ConfiguratorText text,
        Action<StackPanel>? addNotes = null, string? description = null )
    {
        var label = Label( section, key, text );
        control.Name ??= FieldNames.Of( section, key );
        var marker = new SettingMarker( text.Controls, FieldNames.Of( section, key ), label, defaultText, reset,
            section + ConfigTokens.ConfiguratorFieldNames.Separator + key );

        var labels = SettingsLayout.Labels( label, description ?? SettingsCatalog.Setting( section, key, text ).Description );
        addNotes?.Invoke( labels );
        var row = marker.Attach( labels, SettingsLayout.Labelled( view, label ) );
        if ( SettingsCatalog.Structure( section, key ).Requires is not null )
        {
            row.Margin = new Thickness( StructureNames.DependentIndent, 0, 0, 0 );
        }

        return new( row, marker );
    }
}
