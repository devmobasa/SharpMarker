using System.Collections.Immutable;

namespace SharpMarker.Config;

/// <summary>
/// The grid edits: each of the five settings and each item has one value per layout, and an edit sets some of those cells. After every
/// edit the config is folded: the value most layouts share becomes the shared value, and only a layout that differs keeps an override.
/// When every layout agrees, no override is left, so the file is written exactly as it was before overrides existed. Nothing reads the
/// shared values on their own any more; the grid shows <see cref="ValueIn" /> and <see cref="ShownIn" /> for each layout.
/// </summary>
public sealed partial record ToolbarConfig
{
    /// <summary>The layouts in the order the grid shows them as columns.</summary>
    public static ImmutableArray<ToolbarLayout> GridLayouts { get; } = [ToolbarLayout.Simple, ToolbarLayout.Regular, ToolbarLayout.Advanced];

    /// <summary>What the layout shows for one of the five settings: its override, or the shared value.</summary>
    public bool ValueIn( ToolbarLayout layout, ToolbarLayoutSetting setting ) => OverrideOf( layout, setting ) ?? Shared( setting );

    /// <summary>Whether every layout shows the setting.</summary>
    public bool OnEverywhere( ToolbarLayoutSetting setting ) => GridLayouts.All( layout => ValueIn( layout, setting ) );

    /// <summary>Whether the layouts show the setting differently.</summary>
    public bool Differs( ToolbarLayoutSetting setting ) => GridLayouts.Any( layout => ValueIn( layout, setting ) != ValueIn( GridLayouts[0], setting ) );

    /// <summary>Sets one cell: the setting in one layout. The other layouts keep what they show.</summary>
    public ToolbarConfig WithValueIn( ToolbarLayout layout, ToolbarLayoutSetting setting, bool value ) =>
        WithValues( setting, other => other == layout ? value : ValueIn( other, setting ) );

    /// <summary>Sets the setting in every layout, which leaves it no override.</summary>
    public ToolbarConfig WithValueEverywhere( ToolbarLayoutSetting setting, bool value ) => WithValues( setting, _ => value );

    /// <summary>The row's own toggle: on in every layout, unless it already is, and then off in every layout.</summary>
    public ToolbarConfig WithRowToggled( ToolbarLayoutSetting setting ) => WithValueEverywhere( setting, !OnEverywhere( setting ) );

    /// <summary>The ids the layout hides: its own list, or the shared one.</summary>
    public ImmutableArray<string> HiddenIn( ToolbarLayout layout ) => HiddenOverrideOf( layout ) ?? SharedHidden( );

    /// <summary>Whether the layout shows the item. An item the layout does not have counts as shown only when nothing hides it.</summary>
    public bool ShownIn( ToolbarLayout layout, string id ) => !HiddenIn( layout ).Contains( id );

    /// <summary>Whether every layout that has the item shows it.</summary>
    public bool ShownEverywhere( string id ) => ItemLayouts( id ).All( layout => ShownIn( layout, id ) );

    /// <summary>
    /// Shows or hides one item in one layout. Layouts that do not have the item get the same change: it shows nothing there, and keeping
    /// their lists alike lets the fold leave them without a list of their own.
    /// </summary>
    public ToolbarConfig WithItemShownIn( ToolbarLayout layout, string id, bool shown ) =>
        WithHiddenLists( other => other == layout || !ToolbarCatalog.InLayout( other, id ) ? Toggled( HiddenIn( other ), id, shown ) : HiddenIn( other ) );

    /// <summary>Shows or hides one item in every layout.</summary>
    public ToolbarConfig WithItemShownEverywhere( string id, bool shown ) => WithHiddenLists( other => Toggled( HiddenIn( other ), id, shown ) );

    /// <summary>The item row's own toggle: shown in every layout that has it, unless it already is, and then hidden in every layout.</summary>
    public ToolbarConfig WithItemRowToggled( string id ) => WithItemShownEverywhere( id, !ShownEverywhere( id ) );

    /// <summary>
    /// Shows every item in every layout. Ids that no item has stay hidden in the layouts that hid them, as every other edit keeps them; the
    /// shared list keeps only its own such ids, for the case where the three layouts are left with three different lists.
    /// </summary>
    public ToolbarConfig WithAllItemsShown( )
    {
        var shown = this with { HiddenItems = ToolbarCatalog.Unknown( SharedHidden( ) ) };

        return shown.WithHiddenLists( layout => ToolbarCatalog.Unknown( HiddenIn( layout ) ) );
    }

    /// <summary>The layouts whose tools, history or window group hold the item.</summary>
    public static ImmutableArray<ToolbarLayout> ItemLayouts( string id ) => [.. GridLayouts.Where( layout => ToolbarCatalog.InLayout( layout, id ) )];

    private ImmutableArray<string> SharedHidden( ) => HiddenItems.IsDefault ? [] : HiddenItems;

    /// <summary>Gives each layout the value <paramref name="value" /> picks, then folds: the majority becomes shared, the rest override.</summary>
    private ToolbarConfig WithValues( ToolbarLayoutSetting setting, Func<ToolbarLayout, bool> value )
    {
        var values = GridLayouts.Select( value )
            .ToImmutableArray( );

        var shared = values.Count( on => on ) * 2 > values.Length;
        var folded = WithShared( setting, shared );
        for ( var index = 0; index < GridLayouts.Length; index++ )
        {
            folded = folded.WithOverride( GridLayouts[index], setting, values[index] == shared ? null : values[index] );
        }

        return folded;
    }

    private ToolbarConfig WithShared( ToolbarLayoutSetting setting, bool value ) => setting switch
    {
        ToolbarLayoutSetting.Presets => this with { Presets = value },
        ToolbarLayoutSetting.QuickColors => this with { QuickColors = value },
        ToolbarLayoutSetting.ShortcutHints => this with { ShortcutHints = value },
        ToolbarLayoutSetting.UseIcons => this with { UseIcons = value },
        ToolbarLayoutSetting.History => this with { History = value },
        _ => this
    };

    /// <summary>
    /// Gives each layout the hidden list <paramref name="hidden" /> picks, then folds: a list two layouts share becomes the shared list, and
    /// only a layout with a different list keeps its own. When all three differ, the shared list stays as it was. The order inside a hidden
    /// list means nothing, so lists with the same ids count as the same; when the shared ids do not change, the shared list keeps its order.
    /// </summary>
    private ToolbarConfig WithHiddenLists( Func<ToolbarLayout, ImmutableArray<string>> hidden )
    {
        var lists = GridLayouts.Select( hidden )
            .ToImmutableArray( );

        var shared = SharedHidden( );
        foreach ( var list in lists )
        {
            if ( lists.Count( other => SameItems( other, list ) ) > 1 )
            {
                shared = SameItems( list, shared ) ? shared : list;

                break;
            }
        }

        var folded = this with { HiddenItems = shared };
        for ( var index = 0; index < GridLayouts.Length; index++ )
        {
            folded = folded.WithHiddenOverride( GridLayouts[index], SameItems( lists[index], shared ) ? null : lists[index] );
        }

        return folded;
    }

    private static ImmutableArray<string> Toggled( ImmutableArray<string> hidden, string id, bool shown )
    {
        if ( shown )
        {
            return hidden.RemoveAll( item => item == id );
        }

        return hidden.Contains( id ) ? hidden : hidden.Add( id );
    }

    private static bool SameItems( ImmutableArray<string> first, ImmutableArray<string> second ) =>
        first.Length == second.Length && first.All( second.Contains ) && second.All( first.Contains );
}
