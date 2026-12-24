using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.Interaction.Commands;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Runtime.Host;

namespace SharpMarker.Interaction.Menus;

/// <summary>
/// The canvas menu, opened where it was asked for. A pane row, such as Tool or Share, opens its submenu beside the menu instead of in its
/// place: once the pointer has rested on the row for 200 ms, or at once on a click, Right, Enter or Space. The submenu opens on the right
/// when it fits and else on the left, its first row level with the row that opened it; with room on neither side it is clamped to the
/// free area, keeping to its right edge, and when it then hides most of the menu it starts with a Back row and has a footer of its own. A
/// move from the menu toward the open submenu across other rows keeps it open. Left or Escape closes the submenu, and Escape then the menu.
/// </summary>
internal sealed partial class ContextMenuSurface : ILocalizedCommandRefusal
{
    private const float Width = 368, Header = 40, Footer = 32, Padding = 8, Gap = 4;

    /// <summary>The narrowest part of the menu a submenu may leave uncovered without starting with a Back row.</summary>
    private const float Uncovered = 96;

    /// <summary>The submenu's rows are numbered from here among the menu's rows, after the menu's own.</summary>
    private const int SubmenuRows = 1000;

    private static readonly TimeSpan RestDelay = TimeSpan.FromMilliseconds( 200 );

    private static readonly WidgetVisual PanelVisual = new( WidgetKind.Panel, "" );

    private readonly IContextMenuContext _app;

    private readonly Point2 _anchor;

    private readonly MenuColumn _root;

    private readonly string? _title;

    private readonly CustomMenuEntries? _custom;

    /// <summary>The pane whose rows the menu shows, "root" for the canvas menu.</summary>
    private readonly string _rootPane;

    /// <summary>The board or page a boards-panel menu is for, given to its rows and submenus.</summary>
    private readonly object? _subject;

    private MenuColumn? _sub;

    /// <summary>The pane whose submenu is open, and its row in the menu.</summary>
    private string? _open;

    private int _parent;

    /// <summary>The submenu hides most of the menu, so it starts with a Back row.</summary>
    private bool _covers;

    /// <summary>The submenu has the current row; otherwise the menu has it.</summary>
    private bool _inSub;

    /// <summary>Whether the keyboard moved the current row last; only then does it carry the focus ring.</summary>
    private bool _keyboard = true;

    private (bool Sub, int Row)? _pressed;

    /// <summary>A submenu to open, or without a pane the open one to close, once the pointer has rested on its row until then.</summary>
    private (string? Pane, long Due)? _pending;

    /// <summary>Where the pointer last was, to tell a move toward the open submenu.</summary>
    private Point2? _last;

    private Size2 _lastSize;

    private Rect2 _lastFree;

    /// <summary>
    /// The canvas menu, or with <paramref name="root"/> a menu of that pane's rows alone, such as the new boards the boards panel offers or a
    /// board's own menu there, headed by <paramref name="title"/> instead of the shown page and for <paramref name="subject"/>, the board or page.
    /// </summary>
    public ContextMenuSurface( IContextMenuContext app, Point2 anchor, string? pane = null, string root = "root", string? title = null, object? subject = null,
        CustomMenuEntries? custom = null )
    {
        _app = app;
        _anchor = anchor;
        _title = title;
        _rootPane = root;
        _subject = subject;
        _custom = custom;
        _root = new( custom?.Root ?? MenuEntries.For( root, app.UiText.Menus, app.Session.Document, subject, app.BoardDefinitions ),
            Header, Footer, Available );
        Layout( );
        if ( pane is not null )
        {
            Open( pane, focus: true );
        }
    }

    internal static readonly SurfaceId SurfaceId = new( SurfaceNames.Menu );

    public SurfaceId Id => SurfaceId;

    public SurfaceTraits Traits => SurfaceTraits.AcceptsKeys | SurfaceTraits.Context | SurfaceTraits.Modal | SurfaceTraits.DismissOnOutsidePress |
                                   SurfaceTraits.ClosesOnLanguageChange;

    public int StackOrder => 50;

    public bool WantsKeys => true;

    public string CommandRefusal( UiText text ) => text.ContextMenu.CloseTheContextMenuFirst;

    public long KeyboardFocusVersion { get; private set; }

    /// <summary>The panel with the current row.</summary>
    private MenuColumn Current => _inSub && _sub is { } sub ? sub : _root;

    private readonly DisplayListBuilder _paintBuilder = new( );

    // Row visuals depend on the panel state and the open submenu, not on hover or focus, so moving the pointer rebuilds only two rows.
    private readonly Dictionary<int, WidgetVisual> _rowVisuals = [];

    private readonly Dictionary<int, DisplayNode> _rowNodes = [];

    private (PanelVisualState State, string? Open, bool Covers)? _rowsFor;

    private ImmutableArray<DisplayNode> _painted;

    private PaintKey? _paintKey;

    private readonly record struct PaintKey(
        PanelVisualState State,
        (Rect2, int, int, int?) Root,
        (Rect2, int, int, int?)? Sub,
        string? Open,
        bool Covers,
        bool InSub,
        bool Keyboard );
}

internal sealed record CustomMenuEntries( IReadOnlyList<MenuEntry> Root, IReadOnlyList<MenuEntry> Submenu, float Width );

/// <summary>What the right-click context menu uses.</summary>
internal interface IContextMenuContext : IPanelBasics, IPanelPlacement, IPanelCommands, IDocumentGlance, IMenuRows, IViewZoom, IMenuContent
{
}
