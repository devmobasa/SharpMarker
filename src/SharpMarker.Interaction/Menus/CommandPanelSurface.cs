using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Chrome;
using SharpMarker.Interaction.Commands;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Runtime.Host;
using TokenNames = SharpMarker.Interaction.Names.TokenNames;

namespace SharpMarker.Interaction.Menus;

internal sealed partial class CommandPanelSurface : IDodging
{
    private readonly ScrollAccumulator _wheel = new( );

    private readonly ICommandPanelContext _app;

    private readonly Point2 _anchor;

    private Rect2 _bounds;

    private Size2 _lastSize;

    private Rect2 _lastFree;

    private int _lastPaletteRows;

    private CommandCatalog? _lastCommands;

    private int _focus;

    private int _scroll;

    private int? _pressed;

    private int? _hover;

    /// <summary>Whether the keyboard moved the current row last; only then does it carry the focus ring.</summary>
    private bool _keyboard = true;

    private ImmutableArray<CommandDef> _rows = [];

    /// <summary>The palette's landing frames, from when it opened; see <see cref="PaletteLanding"/>.</summary>
    private FrameSchedule? _landing;

    /// <summary>The landing a row of Palette landing is showing, over the one chosen.</summary>
    private PaletteLandingStyle? _landingPreview;

    /// <summary>Where the panel was drawn when the left button went down, so that a click picks one row even as it lands.</summary>
    private Rect2? _pressedDrawn;

    public CommandPanelSurface( ICommandPanelContext app, string name, Point2 anchor, bool quick = false )
    {
        _app = app;
        _anchor = anchor;
        Id = new( name );
        Quick = quick;
        _landing = name == TokenNames.Palette && app.AnimatePalette ? new( app.Clock, app.Clock.Timestamp, FrameSchedule.FrameMs ) : null;
        RefreshRows( );
    }

    internal bool Quick { get; }

    public SurfaceId Id { get; }

    public SurfaceTraits Traits => SurfaceTraits.AcceptsKeys | SurfaceTraits.Context | SurfaceTraits.ServesDrawing |
                                   (HasSearchField ? SurfaceTraits.AcceptsText : SurfaceTraits.None) |
                                   (Id.Value is SurfaceNames.Palette or SurfaceNames.Help
                                       ? SurfaceTraits.Modal | SurfaceTraits.DismissOnOutsidePress
                                       : SurfaceTraits.None);

    public int StackOrder => 50;

    public bool WantsKeys => true;

    private Vector2 _shift;

    public Rect2? Resting => Quick ? _bounds : null;

    public Vector2 Shift => Resting is { } bounds ? PanelPlacement.ClearToolbar( bounds, _shift, _app.DrawnToolbarBounds ) : default;

    public IReadOnlyList<Rect2> Avoid => Quick && _app.DrawnToolbarBounds is { } toolbar ? [toolbar.Inflate( 8 )] : [];

    private bool HasSearchField => Id.Value is SurfaceNames.Palette or SurfaceNames.Help && !Quick && !InspectingShortcut;

    public long KeyboardFocusVersion { get; private set; }

    private float RowHeight => Id.Value == SurfaceNames.Help ? HelpRowHeight : Id.Value == SurfaceNames.Palette ? 32 : 28;

    private float Header => Id.Value == SurfaceNames.Help ? HelpHeaderHeight : Id.Value == SurfaceNames.Palette ? 36 : 28;

    private int Count => Grouped ? _help.Length : _rows.Length;

    private int VisibleRows => Math.Clamp( RowCapacity, 0, Math.Max( 0, Count - _scroll ) );

    private int LastOffset => Math.Max( 0, Count - Math.Max( 0, RowCapacity ) );

    /// <summary>Help's rows: each category's heading, then its commands, in a fixed category order and filtered by the query.</summary>
    private ImmutableArray<CommandPanelRow> _help = [];

    /// <summary>How far above its place the panel is drawn now: some way up while it lands, otherwise not at all.</summary>
    private float Lift => LandingElapsed( _app.Clock.Timestamp ) is { } elapsed ? PaletteLanding.Lift( elapsed, RoomAbove, LandingStyle ) : 0;

    /// <summary>Where the panel is drawn: above its place while it lands. The pointer finds rows where they are drawn.</summary>
    private Rect2 Drawn => PanelLift.Lifted( _bounds, Lift );

    /// <summary>How far the panel's place is below the top of the free area, clear of the toolbar.</summary>
    private float RoomAbove => _bounds.Top - _lastFree.Top;

    private readonly DisplayListBuilder _paintBuilder = new( );

    // Row visuals depend on the panel state and query, not on hover or focus, so moving the pointer rebuilds only two rows.
    private readonly Dictionary<int, WidgetVisual> _rowVisuals = [];

    private readonly Dictionary<int, DisplayNode> _rowNodes = [];

    private (PanelVisualState State, string Query)? _rowsFor;

    private ImmutableArray<DisplayNode> _painted;

    private PanelVisualState _paintState;

    private (Rect2 Bounds, int Focus, int Scroll, int? Hover, int? Pressed, int Search, bool Keyboard) _paintKey;
}

/// <summary>A section heading, a command, or a gesture and its action in Help.</summary>
internal readonly record struct CommandPanelRow(
    string Category, CommandDef? Command = null, string? Gesture = null, string? Action = null, bool Typing = false )
{
    internal bool IsHeading => Command is null && Gesture is null;
}

/// <summary>What a menu's command rows show: a toggle's label for its state, and what the rows show besides their own input.</summary>
internal interface IMenuRows
{
    CommandCatalog Commands { get; }

    /// <summary>A row's label: a toggle's label for its current state, otherwise the command's stable label.</summary>
    string RowLabel( CommandDef command );

    PanelVisualState VisualState { get; }
}

/// <summary>The palette's rows besides the commands, what they preview and show, its own edits, and the recent commands and pages.</summary>
internal interface IPaletteRows
{
    bool HasLogFolder { get; }

    PaletteSources PaletteSources { get; }

    Availability SessionAvailability { get; }

    ImmutableArray<PaletteResult> PaletteResults( );

    Availability PaletteAvailability( string command, object? value = null );

    PalettePreview? PreparePreview( PaletteResult row );

    string? LiveValue( string command, ImmutableArray<PaletteResult> results );

    void PreviewPalette( PalettePreview? preview );

    Outcome ShowPaletteSetting( ConfiguratorFieldTarget field );

    Outcome SearchSettings( string query, string? section );

    Outcome ResizePalette( float scale );

    /// <summary>Whether a toggle is on now, so that running it turns it off.</summary>
    bool IsOn( string command );

    IReadOnlyList<CommandId> Recent { get; }

    IEnumerable<SceneId> RecentPages { get; }

    Outcome OpenPaletteSearching( string query );
}

/// <summary>How the palette and Help look and move: their style, size, rows and landing, and reduced motion.</summary>
internal interface IPaletteLook
{
    PresentationConfig HelpStyle { get; }

    /// <summary>Chrome animations snap to where they end, as <c>ui.reducedMotion</c> asks.</summary>
    bool MotionReduced { get; }

    bool AnimatePalette { get; }

    /// <summary>How the palette lands.</summary>
    PaletteLandingStyle PaletteLandingStyle { get; }

    float PaletteScale { get; }

    int PaletteRows { get; }

    DrawingConfig DrawingConfig { get; }
}

/// <summary>The shortcuts the palette changes, its own key, and a key the palette took itself, which the tips count as known.</summary>
internal interface IPaletteShortcuts
{
    /// <summary>Asks, over the palette, for a new shortcut for a command.</summary>
    Outcome EditShortcut( CommandDef command );

    Outcome ClearShortcut( CommandDef command );

    Outcome ResetShortcut( CommandDef command );

    /// <summary>The command palette's key, or null when it has none.</summary>
    string? PaletteKey { get; }

    /// <summary>A command's key used where a panel took it itself, which the tips count as the key being known.</summary>
    void KeyUsed( string name );
}

/// <summary>What the command palette, Help and the other command panels use.</summary>
internal interface ICommandPanelContext : IPanelBasics, IPanelPlacement, IPanelCommands, IDocumentGlance, IMenuRows, IPaletteRows, IPaletteLook,
    IPaletteShortcuts
{
    TouchConfig TouchSettings { get; }

    bool TouchRelevant { get; }

    bool PanButtonsVisible { get; }

    bool IncludesNewMonitors { get; }
}
