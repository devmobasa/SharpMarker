using System.Collections.Immutable;

namespace SharpMarker.Config;

/// <summary>A group of toolbar commands that Customize and the Configurator show together and reorder among themselves.</summary>
public sealed record ToolbarGroup( string Id, string Title, ImmutableArray<string> Names );

/// <summary>
/// The commands each toolbar layout shows and the order the user gave them, as pure data keyed by command name. The overlay's toolbar and
/// Customize menu and the Configurator's Toolbar page all read them here, so each lists exactly what the toolbar shows, in the same order.
/// </summary>
public static class ToolbarCatalog
{
    public const string ToolsId = "Tools";

    public const string HistoryId = "History";

    public const string WindowId = "Window";

    public const string ToolsTitle = "Tools";

    public const string HistoryTitle = "History";

    public const string WindowTitle = "Window";

    private static readonly Lazy<ImmutableHashSet<string>> KnownIds = new( AllIds );

    public static ImmutableArray<string> History { get; } = [CommandNames.Undo, CommandNames.Redo, CommandNames.CaptureClipboardRegion];

    public static ImmutableArray<string> Window { get; } = [CommandNames.OpenCommandPalette, CommandNames.CycleToolbarDisplay, CommandNames.Exit];

    public static ImmutableArray<string> LayoutTools( ToolbarLayout layout ) => layout switch
    {
        ToolbarLayout.Simple => SimpleTools( ),
        ToolbarLayout.Regular => RegularTools( ),
        _ => AdvancedTools( )
    };

    /// <summary>The layout's tools, history and window buttons, each in the saved order, hidden ones included.</summary>
    public static ImmutableArray<ToolbarGroup> Groups( ToolbarConfig toolbar ) =>
    [
        new( ToolsId, ToolsTitle, Ordered( LayoutTools( toolbar.Layout ), toolbar ) ),
        new( HistoryId, HistoryTitle, Ordered( History, toolbar ) ),
        new( WindowId, WindowTitle, Ordered( Window, toolbar ) )
    ];

    /// <summary>
    /// What the grids list: the tools of every layout without repeats, the fullest layout's order first, then the history and window
    /// buttons, each group in the saved order.
    /// </summary>
    public static ImmutableArray<ToolbarGroup> EveryLayoutGroups( ToolbarConfig toolbar ) =>
    [
        new( ToolsId, ToolsTitle, Ordered( EveryLayoutTools( ), toolbar ) ),
        new( HistoryId, HistoryTitle, Ordered( History, toolbar ) ),
        new( WindowId, WindowTitle, Ordered( Window, toolbar ) )
    ];

    /// <summary>Names the saved order mentions come first in that order; the rest keep their built-in order after them.</summary>
    public static ImmutableArray<string> Ordered( IEnumerable<string> names, ToolbarConfig toolbar )
    {
        var order = toolbar.ItemOrder;

        return [.. names.OrderBy( name => PlaceInOrder( order, name ) )];
    }

    public static bool Hidden( string name, ToolbarConfig toolbar ) => toolbar.HiddenItems.Contains( IdOf( name ) );

    /// <summary>The item id a command name is saved under in the hidden and order lists.</summary>
    public static string IdOf( string name ) => Specification( name ).Id.Value;

    /// <summary>The label the command shows, such as "Pen".</summary>
    public static string LabelOf( string name ) => Specification( name ).Label;

    /// <summary>Whether the layout's tools, history or window group holds an item with this id.</summary>
    public static bool InLayout( ToolbarLayout layout, string id ) =>
        LayoutTools( layout )
            .Concat( History )
            .Concat( Window )
            .Any( name => IdOf( name ) == id );

    /// <summary>Whether some layout's tools, history or window group holds an item with this id.</summary>
    public static bool IsKnown( string id ) => KnownIds.Value.Contains( id );

    /// <summary>The ids in <paramref name="ids"/> that no item of any layout has, in their order; they are kept in the file.</summary>
    public static ImmutableArray<string> Unknown( IEnumerable<string> ids ) => [.. ids.Where( id => !IsKnown( id ) )];

    private static ImmutableHashSet<string> AllIds( ) =>
    [
        .. Enum
            .GetValues<ToolbarLayout>( )
            .SelectMany( layout => LayoutTools( layout ) )
            .Concat( History )
            .Concat( Window )
            .Select( IdOf )
    ];

    /// <summary>The tools any layout has, without repeats, in their built-in order: the fullest layout's first.</summary>
    public static ImmutableArray<string> EveryLayoutTools( ) =>
    [
        .. ToolbarConfig
            .GridLayouts.Reverse( )
            .SelectMany( layout => LayoutTools( layout ) )
            .Distinct( )
    ];

    private static int PlaceInOrder( ImmutableArray<string> order, string name )
    {
        var index = order.IndexOf( IdOf( name ) );

        return index >= 0 ? index : int.MaxValue;
    }

    /// <summary>A command by its name, or by its id spelled exactly as the hidden and order lists save it.</summary>
    private static CommandSpecification Specification( string name )
    {
        if ( CommandSpecifications.ByName.TryGetValue( name, out var command ) )
        {
            return command;
        }

        if ( CommandId.TryParse( name, out var id ) && CommandSpecifications.ById.TryGetValue( id, out command ) && command.Id.Value == name )
        {
            return command;
        }

        throw new KeyNotFoundException( name );
    }

    private static ImmutableArray<string> SimpleTools( ) =>
    [
        CommandNames.EnterSelectMode, CommandNames.EnterPenMode, CommandNames.ToggleShapePen, CommandNames.EnterHighlighterMode,
        CommandNames.EnterCalloutMode, CommandNames.EnterObjectEraserMode, CommandNames.EnterTextMode
    ];

    private static ImmutableArray<string> RegularTools( ) =>
    [
        CommandNames.EnterSelectMode, CommandNames.EnterPenMode, CommandNames.ToggleShapePen, CommandNames.EnterHighlighterMode,
        CommandNames.EnterCalloutMode, CommandNames.EnterObjectEraserMode, CommandNames.ToggleLaserPointer, CommandNames.ToggleHighlightPointer,
        CommandNames.EnterLineMode, CommandNames.EnterArrowMode, CommandNames.EnterPolygonMode, CommandNames.EnterTextMode
    ];

    private static ImmutableArray<string> AdvancedTools( ) =>
    [
        CommandNames.EnterSelectMode, CommandNames.EnterPenMode, CommandNames.ToggleShapePen, CommandNames.EnterHighlighterMode,
        CommandNames.EnterCalloutMode, CommandNames.EnterStampMode, CommandNames.EnterObjectEraserMode,
        CommandNames.ToggleLaserPointer, CommandNames.ToggleSpotlight, CommandNames.ToggleHighlightPointer,
        CommandNames.EnterLineMode, CommandNames.EnterArrowMode, CommandNames.EnterRectangleMode, CommandNames.EnterEllipseMode, CommandNames.EnterPolygonMode,
        CommandNames.EnterRedactionMode, CommandNames.EnterTextMode, CommandNames.EnterStickyNoteMode
    ];
}
