using System.Collections.Immutable;
using System.Text.Json.Serialization;

namespace SharpMarker.Config;

/// <summary>The toolbar settings a layout can override: the five on/off sections. The hidden-items list has its own members.</summary>
public enum ToolbarLayoutSetting
{
    Presets, QuickColors, ShortcutHints, UseIcons, History
}

/// <summary>
/// What one toolbar layout shows differently from the shared <see cref="ToolbarConfig" /> values. A null field means "same as all layouts".
/// Null fields are not written, so an entry that sets nothing is not written either.
/// </summary>
public sealed record ToolbarLayoutOverride
{
    [JsonIgnore( Condition = JsonIgnoreCondition.WhenWritingNull )]
    public bool? Presets { get; init; }

    [JsonIgnore( Condition = JsonIgnoreCondition.WhenWritingNull )]
    public bool? QuickColors { get; init; }

    [JsonIgnore( Condition = JsonIgnoreCondition.WhenWritingNull )]
    public bool? ShortcutHints { get; init; }

    [JsonIgnore( Condition = JsonIgnoreCondition.WhenWritingNull )]
    public bool? UseIcons { get; init; }

    [JsonIgnore( Condition = JsonIgnoreCondition.WhenWritingNull )]
    public bool? History { get; init; }

    /// <summary>When set, this list replaces the shared hidden list for the layout; an empty list shows every item.</summary>
    [JsonIgnore( Condition = JsonIgnoreCondition.WhenWritingNull )]
    public ImmutableArray<string>? HiddenItems { get; init; }

    public bool IsEmpty( ) => Presets is null && QuickColors is null && ShortcutHints is null && UseIcons is null && History is null && HiddenItems is null;

    /// <summary>Equal when every override is equal, the hidden list compared as a list, as <see cref="ToolbarConfig" /> compares its own.</summary>
    public bool Equals( ToolbarLayoutOverride? other ) =>
        other is not null && Presets == other.Presets && QuickColors == other.QuickColors && ShortcutHints == other.ShortcutHints &&
        UseIcons == other.UseIcons && History == other.History && HasSameHiddenItems( other );

    public override int GetHashCode( )
    {
        var hash = new HashCode( );
        hash.Add( Presets );
        hash.Add( QuickColors );
        hash.Add( ShortcutHints );
        hash.Add( UseIcons );
        hash.Add( History );
        hash.Add( HiddenItems is null );
        ConfigValues.AddItems( ref hash, HiddenItems.GetValueOrDefault( ) );

        return hash.ToHashCode( );
    }

    /// <summary>The override of one of the five on/off settings, or null when the layout follows the shared value.</summary>
    public bool? Get( ToolbarLayoutSetting setting ) => setting switch
    {
        ToolbarLayoutSetting.Presets => Presets,
        ToolbarLayoutSetting.QuickColors => QuickColors,
        ToolbarLayoutSetting.ShortcutHints => ShortcutHints,
        ToolbarLayoutSetting.UseIcons => UseIcons,
        ToolbarLayoutSetting.History => History,
        _ => null
    };

    /// <summary>A copy with one of the five on/off settings overridden, or, with null, following the shared value again.</summary>
    public ToolbarLayoutOverride With( ToolbarLayoutSetting setting, bool? value ) => setting switch
    {
        ToolbarLayoutSetting.Presets => this with { Presets = value },
        ToolbarLayoutSetting.QuickColors => this with { QuickColors = value },
        ToolbarLayoutSetting.ShortcutHints => this with { ShortcutHints = value },
        ToolbarLayoutSetting.UseIcons => this with { UseIcons = value },
        ToolbarLayoutSetting.History => this with { History = value },
        _ => this
    };

    private bool HasSameHiddenItems( ToolbarLayoutOverride other )
    {
        if ( HiddenItems is not { } mine || other.HiddenItems is not { } theirs )
        {
            return HiddenItems is null && other.HiddenItems is null;
        }

        return ConfigValues.SameItems( mine, theirs );
    }

    /// <summary>The entry with its hidden list cleaned like the shared one, or null when it overrides nothing.</summary>
    public ToolbarLayoutOverride? Normalize( )
    {
        var normalized = this with { HiddenItems = HiddenItems is { } hidden ? ConfigValues.ItemIds( hidden ) : null };

        return normalized.IsEmpty( ) ? null : normalized;
    }
}

/// <summary>
/// The per-layout overrides, written as <c>"layoutOverrides": { "simple": { "presets": false } }</c>. A layout without an entry follows the
/// shared values. Entries that are null are not written.
/// </summary>
public sealed record ToolbarLayoutOverrides
{
    [JsonIgnore( Condition = JsonIgnoreCondition.WhenWritingNull )]
    public ToolbarLayoutOverride? Simple { get; init; }

    [JsonIgnore( Condition = JsonIgnoreCondition.WhenWritingNull )]
    public ToolbarLayoutOverride? Regular { get; init; }

    [JsonIgnore( Condition = JsonIgnoreCondition.WhenWritingNull )]
    public ToolbarLayoutOverride? Advanced { get; init; }

    public bool IsEmpty( ) => Simple is null && Regular is null && Advanced is null;

    /// <summary>The layout's entry, or null when it has none.</summary>
    public ToolbarLayoutOverride? For( ToolbarLayout layout ) => layout switch
    {
        ToolbarLayout.Simple => Simple,
        ToolbarLayout.Regular => Regular,
        ToolbarLayout.Advanced => Advanced,
        _ => null
    };

    /// <summary>A copy with the layout's entry replaced; null removes it.</summary>
    public ToolbarLayoutOverrides With( ToolbarLayout layout, ToolbarLayoutOverride? entry ) => layout switch
    {
        ToolbarLayout.Simple => this with { Simple = entry },
        ToolbarLayout.Regular => this with { Regular = entry },
        ToolbarLayout.Advanced => this with { Advanced = entry },
        _ => this
    };

    /// <summary>The overrides with each entry normalized and empty ones removed, or null when nothing is left.</summary>
    public ToolbarLayoutOverrides? Normalize( )
    {
        var normalized = this with { Simple = Simple?.Normalize( ), Regular = Regular?.Normalize( ), Advanced = Advanced?.Normalize( ) };

        return normalized.IsEmpty( ) ? null : normalized;
    }
}
