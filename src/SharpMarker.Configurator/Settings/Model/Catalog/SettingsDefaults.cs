using System.Text.Json.Nodes;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Model;

/// <summary>
/// What each setting's default is, and which settings differ from it, with no UI. Values are compared as the page builder reads
/// them: the configuration serialised to JSON, so a default is whatever <c>new AppConfig( )</c> writes.
/// </summary>
internal static class SettingsDefaults
{
    private static readonly JsonObject Defaults = Serialize( new AppConfig( ) );

    /// <summary>The configuration as the JSON object the setting rows are built from.</summary>
    internal static JsonObject Serialize( AppConfig config ) => SettingsJson.Serialize( config );

    /// <summary>Whether a section's rows are generated from its JSON shape; Boards and Keybindings have pages of their own.</summary>
    internal static bool IsGenerated( string section ) =>
        section != SettingNames.SchemaVersion && section is not (ConfiguratorSections.Boards or ConfiguratorSections.Keybindings);

    /// <summary>The default value of a generated setting, as JSON.</summary>
    internal static JsonNode? DefaultOf( string section, string key ) => Defaults[section]![key];

    /// <summary>Whether a generated setting's value in <paramref name="snapshot"/> differs from its default.</summary>
    internal static bool IsModified( ConfigSnapshot snapshot, string section, string key )
    {
        if ( ToolbarLayoutSettings.IsItemsRow( section, key ) )
        {
            return ToolbarGridModel.IsAnyHidden( snapshot.Config.Toolbar );
        }

        return !JsonNode.DeepEquals( snapshot.Value( section, key ), DefaultOf( section, key ) );
    }

    /// <summary>The settings of one page that differ from their defaults: its generated rows, or the Boards page's own settings.</summary>
    internal static int Count( ConfigSnapshot snapshot, string section )
    {
        if ( section == ConfiguratorSections.Boards )
        {
            return snapshot
                .Section( section )
                .Count( pair => ConfiguratorSettings.HasRow( section, pair.Key ) && IsModified( snapshot, section, pair.Key ) );
        }

        if ( !IsGenerated( section ) || !Defaults.ContainsKey( section ) )
        {
            return 0;
        }

        var rows = snapshot
            .Section( section )
            .Count( pair => ToolbarLayoutSettings.IsGenericRow( section, pair.Key ) && IsModified( snapshot, section, pair.Key ) );

        return section == ToolbarLayoutSettings.Section ? rows + ToolbarGridModel.ModifiedRows( snapshot.Config.Toolbar ) : rows;
    }

    /// <summary>
    /// Everything "Reset to defaults" changes: every page's modified settings, each board template, and each command whose chords
    /// differ from the defaults. A binding that equals its default is not a change.
    /// </summary>
    internal static int CountAll( ConfigSnapshot snapshot )
    {
        var total = SettingsJson.Sections.Sum( section => Count( snapshot, section ) );
        total += snapshot.Config.Boards.Templates.Length;
        total += CountBindings( snapshot.Config );

        return total;
    }

    /// <summary>The configuration as text, which differs after any edit; a reset question compares it to know an edit made it stale.</summary>
    internal static string Stamp( AppConfig config ) => SettingsJson.Text( config );

    /// <summary><paramref name="config"/> with one page's settings at their defaults; its other pages, and Boards' templates, stay as they are.</summary>
    internal static AppConfig Reset( AppConfig config, string section )
    {
        if ( section == ConfiguratorSections.Boards )
        {
            return config with { Boards = new BoardsConfig { Templates = config.Boards.Templates } };
        }

        return SettingsJson.With( config, section, Defaults[section]!.DeepClone( ).AsObject( ) );
    }

    private static int CountBindings( AppConfig config )
    {
        var bindable = CommandSpecifications
            .All.Where( command => command.Bindable )
            .ToDictionary( command => command.Id );

        var changed = 0;
        foreach ( var (id, chords) in config.Keybindings )
        {
            if ( !bindable.TryGetValue( id, out var command ) || !chords.SequenceEqual( command.DefaultBindings, StringComparer.Ordinal ) )
            {
                changed++;
            }
        }

        return changed;
    }
}
