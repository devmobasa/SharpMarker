using System.Collections.Immutable;

namespace SharpMarker.Config;

/// <summary>
/// The effective view and the low-level helpers for per-layout overrides. Everything that decides what the toolbar shows reads
/// <see cref="ForLayout" /> or <see cref="ForCurrentLayout" />. The menus and the Configurator edit through the grid helpers in
/// <c>ToolbarConfig.Grid.cs</c>, which use the <c>With…</c> helpers here and fold the result. The effective values are never written back.
/// </summary>
public sealed partial record ToolbarConfig
{
    /// <summary>
    /// The toolbar as the layout shows it: <see cref="Layout" /> set to it, and each of the five sections and the hidden list taken from
    /// the layout's override when it sets one, otherwise from the shared value. The result still carries the overrides, so asking it for
    /// another layout works, but it is a view to read: do not save it.
    /// </summary>
    public ToolbarConfig ForLayout( ToolbarLayout layout )
    {
        var entry = LayoutOverrides?.For( layout );

        return this with
        {
            Layout = layout,
            Presets = entry?.Presets ?? Presets,
            QuickColors = entry?.QuickColors ?? QuickColors,
            ShortcutHints = entry?.ShortcutHints ?? ShortcutHints,
            UseIcons = entry?.UseIcons ?? UseIcons,
            History = entry?.History ?? History,
            HiddenItems = entry?.HiddenItems ?? HiddenItems
        };
    }

    /// <summary>The toolbar as its current <see cref="Layout" /> shows it; see <see cref="ForLayout" />.</summary>
    public ToolbarConfig ForCurrentLayout( ) => ForLayout( Layout );

    /// <summary>The shared value of one of the five on/off settings, which a layout without an override shows.</summary>
    public bool Shared( ToolbarLayoutSetting setting ) => setting switch
    {
        ToolbarLayoutSetting.Presets => Presets,
        ToolbarLayoutSetting.QuickColors => QuickColors,
        ToolbarLayoutSetting.ShortcutHints => ShortcutHints,
        ToolbarLayoutSetting.UseIcons => UseIcons,
        ToolbarLayoutSetting.History => History,
        _ => false
    };

    /// <summary>The layout's override of one of the five settings, or null when it follows the shared value.</summary>
    public bool? OverrideOf( ToolbarLayout layout, ToolbarLayoutSetting setting ) => LayoutOverrides?.For( layout )?.Get( setting );

    /// <summary>The layout's own hidden list, or null when it uses the shared one.</summary>
    public ImmutableArray<string>? HiddenOverrideOf( ToolbarLayout layout ) => LayoutOverrides?.For( layout )?.HiddenItems;

    /// <summary>Overrides one setting for a layout, or, with null, makes it follow the shared value again.</summary>
    public ToolbarConfig WithOverride( ToolbarLayout layout, ToolbarLayoutSetting setting, bool? value )
    {
        var entry = (LayoutOverrides?.For( layout ) ?? new ToolbarLayoutOverride( )).With( setting, value );

        return WithEntry( layout, entry );
    }

    /// <summary>Gives a layout its own hidden list, or, with null, makes it use the shared list again.</summary>
    public ToolbarConfig WithHiddenOverride( ToolbarLayout layout, ImmutableArray<string>? hidden )
    {
        var entry = (LayoutOverrides?.For( layout ) ?? new ToolbarLayoutOverride( )) with { HiddenItems = hidden };

        return WithEntry( layout, entry );
    }

    private ToolbarConfig WithEntry( ToolbarLayout layout, ToolbarLayoutOverride? entry )
    {
        var overrides = (LayoutOverrides ?? new ToolbarLayoutOverrides( )).With( layout, entry );

        return this with { LayoutOverrides = overrides.Normalize( ) };
    }
}
