using System.Collections.Immutable;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Model;

/// <summary>Changed setting rows and the Monitors card, excluding the user's templates, profiles, palettes and presets.</summary>
internal static class SettingsChanges
{
    internal static ImmutableArray<(string Section, string Key)> Rows( ConfigSnapshot snapshot )
    {
        var rows = ImmutableArray.CreateBuilder<(string, string)>( );
        foreach ( var section in SettingsSections.Order.SelectMany( SettingsSections.OnPage ) )
        {
            if ( !SettingsJson.Sections.Contains( section ) || section == ConfiguratorSections.Keybindings )
            {
                continue;
            }

            foreach ( var (key, _) in snapshot.Section( section ) )
            {
                if ( IsSetting( section, key ) && SettingsDefaults.IsModified( snapshot, section, key ) )
                {
                    rows.Add( (section, key) );
                }
            }

            if ( section == ToolbarLayoutSettings.Section )
            {
                rows.AddRange( ToolbarLayoutSettings.Rows.Where( row => ToolbarGridModel.IsRowModified( snapshot.Config.Toolbar, row ) )
                    .Select( row => (section, row.Key) ) );
            }
        }

        return rows.ToImmutable( );
    }

    private static bool IsSetting( string section, string key ) => IsRow( section, key ) && ToolbarLayoutSettings.IsGenericRow( section, key ) &&
        !(section == RenderProfileNames.Section && key == RenderProfileNames.ProfilesKey);

    /// <summary>A setting row, or the Monitors card, which stands for the monitors settings it edits.</summary>
    private static bool IsRow( string section, string key ) =>
        ConfiguratorSettings.HasRow( section, key ) || ConfiguratorSettings.IsMonitorsCard( section, key );

    internal static int Shortcuts( AppConfig config ) => new KeybindingEditor( config ).Count( KeybindingFilter.Modified );
}

/// <summary>
/// One revision's changed settings that the window shows, counted once in one pass: in all, by section for the sidebar, by card for the
/// folded cards' headers and by tab for the tabs' badges. The Keybindings page counts its commands with changed chords.
/// </summary>
internal sealed class SettingsChangeSummary
{
    private readonly Dictionary<string, int> _bySection = new( StringComparer.Ordinal );

    private readonly Dictionary<(string Section, string Group), int> _byGroup = [];

    private readonly Dictionary<(string Section, string Tab), int> _byTab = [];

    private SettingsChangeSummary( ImmutableArray<(string Section, string Key)> rows, int shortcuts )
    {
        Rows = rows;
        Shortcuts = shortcuts;
        foreach ( var (section, key) in rows )
        {
            var group = SettingsCatalog.Structure( section, key ).Group;
            Increment( _bySection, section );
            Increment( _byGroup, (section, group) );
            if ( SettingsCatalog.TabOf( section, group ) is { } tab )
            {
                Increment( _byTab, (section, tab) );
            }
        }
    }

    /// <summary>The changed setting rows, in the sidebar's order of sections.</summary>
    internal ImmutableArray<(string Section, string Key)> Rows { get; }

    /// <summary>How many commands have chords that differ from their defaults.</summary>
    internal int Shortcuts { get; }

    internal int Total => Rows.Length + Shortcuts;

    /// <summary>The changes of <paramref name="snapshot"/>, of the settings <paramref name="shown"/> accepts, or of every setting without it.</summary>
    internal static SettingsChangeSummary Of( ConfigSnapshot snapshot, Func<string, string, bool>? shown = null ) => new(
        [.. SettingsChanges.Rows( snapshot ).Where( row => shown is null || shown( row.Section, row.Key ) )], snapshot.ChangedShortcuts );

    /// <summary>A section's changed settings; the Keybindings page's are its commands with changed chords.</summary>
    internal int InSection( string section )
    {
        if ( section == ConfiguratorSections.Keybindings )
        {
            return Shortcuts;
        }

        return SettingsSections.OnPage( section )
            .Sum( owner => _bySection.GetValueOrDefault( owner ) );
    }

    internal int InGroup( string section, string group ) => _byGroup.GetValueOrDefault( (section, group) );

    internal int OnTab( string section, string tab ) => _byTab.GetValueOrDefault( (section, tab) );

    private static void Increment<TKey>( Dictionary<TKey, int> counts, TKey key ) where TKey : notnull =>
        counts[key] = counts.GetValueOrDefault( key ) + 1;
}
