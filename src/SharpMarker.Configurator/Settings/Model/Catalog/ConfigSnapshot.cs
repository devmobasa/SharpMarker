using System.Collections.Immutable;
using System.Text.Json.Nodes;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Model;

/// <summary>
/// One revision of the edited configuration, as everything that refreshes after an edit reads it: each section's JSON, the binding
/// diagnostics, and the changed settings with their counts. Each part is worked out when it is first read, once per revision. The snapshot
/// of the next revision keeps the JSON of every section the edit left as the same instance, and the binding results while the bindings
/// are the same, so an edit costs what it changed.
/// </summary>
internal sealed class ConfigSnapshot
{
    private readonly Dictionary<string, JsonObject> _sections = new( StringComparer.Ordinal );

    private ImmutableArray<BindingIssue>? _diagnostics;

    private int? _changedShortcuts;

    private SettingsChangeSummary? _changes;

    private string? _stamp;

    private readonly Func<string, string, bool>? _shown;

    /// <param name="previous">The snapshot of the revision before, whose parts this one keeps where the edit left them alone.</param>
    /// <param name="shown">Whether the window shows a setting, when it hides some; the changes count only the settings it shows.</param>
    internal ConfigSnapshot( AppConfig config, ConfigSnapshot? previous = null, Func<string, string, bool>? shown = null )
    {
        Config = config;
        _shown = shown;
        if ( previous is not null )
        {
            KeepUnchanged( previous );
        }
    }

    internal AppConfig Config { get; }

    /// <summary>Every binding problem, collisions included.</summary>
    internal ImmutableArray<BindingIssue> Diagnostics => _diagnostics ??= BindingValidation.Diagnose( Config );

    /// <summary>How many commands have chords that differ from their defaults.</summary>
    internal int ChangedShortcuts => _changedShortcuts ??= SettingsChanges.Shortcuts( Config );

    /// <summary>The setting rows the window shows that differ from their defaults, counted for the sidebar, each card and each tab.</summary>
    internal SettingsChangeSummary Changes => _changes ??= SettingsChangeSummary.Of( this, _shown );

    /// <summary>The configuration as text, which differs after any edit; a reset question compares it to know an edit made it stale.</summary>
    internal string Stamp => _stamp ??= SettingsDefaults.Stamp( Config );

    /// <summary>A section's settings as JSON. Every reader of this revision shares the object, so none may change it.</summary>
    internal JsonObject Section( string section )
    {
        if ( !_sections.TryGetValue( section, out var settings ) )
        {
            settings = SettingsJson.Serialize( Config, section );
            _sections[section] = settings;
        }

        return settings;
    }

    /// <summary>One setting's value as JSON, as its row shows it.</summary>
    internal JsonNode? Value( string section, string key ) => Section( section )[key];

    private void KeepUnchanged( ConfigSnapshot previous )
    {
        foreach ( var (section, settings) in previous._sections )
        {
            if ( ReferenceEquals( SettingsJson.Value( previous.Config, section ), SettingsJson.Value( Config, section ) ) )
            {
                _sections[section] = settings;
            }
        }

        if ( HasSameBindings( previous.Config ) )
        {
            _diagnostics = previous._diagnostics;
            _changedShortcuts = previous._changedShortcuts;
        }
    }

    /// <summary>Whether the bindings, and the order the file named them in, are the same instances, which the binding results depend on alone.</summary>
    private bool HasSameBindings( AppConfig previous ) =>
        ReferenceEquals( previous.Keybindings, Config.Keybindings ) && previous.KeybindingOrder == Config.KeybindingOrder;
}
