using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Chrome;
using SharpMarker.Interaction.Commands;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Menus;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Pickers;
using SharpMarker.Interaction.Presentation;
using SharpMarker.Interaction.Replay;
using SharpMarker.Interaction.Runtime.Core;
using TokenNames = SharpMarker.Interaction.Names.TokenNames;

namespace SharpMarker.Interaction.Runtime.Host;

public sealed partial class WidgetContext : DocumentReadContext, IToolbarContext, IToolbarPopupContext, IPropertiesContext, IBoardEditorWidgetsContext
{
    internal UiText UiText => _owner.UiText;

    private readonly InteractionRuntime _owner;

    internal WidgetContext( InteractionRuntime owner ) : base( owner.State ) => _owner = owner;

    /// <summary>Whether the toolbar strip currently shows this command's button.</summary>
    internal bool ToolbarShows( string command ) => _owner.Toolbar.Shows( _owner.Commands.Get( command )
        .Id.Value );

    internal void NoteToolbarPane( string pane )
    {
        if ( pane == TokenNames.Canvas )
        {
            _owner.Onboarding.Learn( DiscoveryTip.CanvasPopover );
        }
        else if ( pane == TokenNames.Background )
        {
            _owner.Onboarding.Learn( DiscoveryTip.StatusBar );
        }
        else if ( pane == ChromeMenuNames.Zoom )
        {
            _owner.Onboarding.Learn( DiscoveryTip.ZoomChip );
        }
    }

    internal bool TimerRunning
 => _owner.Timer.Running;

    internal ReplayPlayer? Replay => _owner.Playback.Replay;

    public Rect2 FreeArea => _owner.ChromeLayout.FreeArea;

    internal Tool? DragHintTool => _owner.DragToolHint?.Tool;

    internal bool HoldHintsShown => _owner.ToolbarHoldHints;

    public ToolbarConfig Toolbar => _owner.State.Toolbar;

    /// <summary>The toolbar as the current layout shows it: its own overrides applied. Read this to decide what to draw; never save it.</summary>
    public ToolbarConfig ShownToolbar
    {
        get
        {
            var stored = _owner.State.Toolbar;
            if ( !ReferenceEquals( stored, _shownSource ) || _shown is null || _shownHints != HoldHintsShown )
            {
                _shown = stored.ForCurrentLayout( );
                _shownHints = HoldHintsShown;
                if ( _shownHints )
                {
                    _shown = _shown with { ShortcutHints = true };
                }

                _shownSource = stored;
            }

            return _shown;
        }
    }

    private bool _shownHints;

    private ToolbarConfig? _shownSource;

    private ToolbarConfig? _shown;

    /// <summary>A chrome mode hides the toolbar without changing its configuration.</summary>
    internal bool ChromeHidesToolbar => _owner.State.ChromeHidesToolbar;

    /// <summary>Presenter mode shows the toolbar as its Restore chip without changing its configuration.</summary>
    internal bool ChromeShrinksToolbar => _owner.State.ChromeShrinksToolbar;

    /// <summary>Presenter mode's locked Laser refuses the tool commands, so what shows them rebuilds when it starts or ends.</summary>
    internal bool ToolLocked => _owner.State.PresenterToolLocked;

    public AppConfig Config => _owner.State.Config;

    public bool PresetToasts => _owner.State.StyleLibrary.PresetToasts;

    public PresentationConfig StatusBarOptions => _owner.State.StatusBarOptions;

    public InputHudPosition InputHudPosition => _owner.State.InputHudOptions.Position;

    public ToolSettings? PreviewTools => _owner.State.PreviewTools;

    public EraserMode EraserMode => _owner.State.EraserMode;

    public EraserShape EraserShape => _owner.State.EraserShape;

    /// <summary>The eraser's mode and brush together, which the toolbar and the panels show and draw again when either changes.</summary>
    internal (EraserMode Mode, EraserShape Shape) Eraser => (EraserMode, EraserShape);

    public ImmutableArray<ToolPreset> Presets => _owner.State.StyleLibrary.Presets;

    public ImmutableArray<PresetSlot?> PresetSlots => _owner.State.StyleLibrary.PresetSlots;

    public ImmutableArray<ColorPalette> Palettes => _owner.State.StyleLibrary.Palettes;

    public Guid? ChosenPreset => _owner.State.StyleLibrary.ChosenPreset;

    public int ChosenPalette => _owner.State.StyleLibrary.ChosenPalette;

    public CommandCatalog Commands => _owner.Commands;

    internal Outcome? HandleForwardedShortcut( KeyEvent key ) => _owner.HandleForwardedShortcut( key );

    public Shape? TypedShape => _owner.TypedShape;

    /// <summary>The shape whose fill the Fill checkbox shows; see <see cref="InteractionRuntime.FillShape"/>.</summary>
    internal Shape? FillShape( ) => _owner.FillShape( );

    public (Style Style, TextStyle TextStyle)? TypedControls => _owner.Text.Active?.Controls;

    public bool StickyNoteArmed => _owner.State.StickyNoteArmed;

    public string FontFamily => _owner.Styles.CurrentFontFamily;

    /// <summary>The board's name when ink of this colour is hard to see on the page's board; null where it reads or there is no board.</summary>
    internal string? HardToSeeOn( Rgba ink ) => _owner.HardToSeeOn( ink );

    public Rgba NextNoteColor => _owner.State.NextNoteColor;

    public Rgba? PreviewNoteColor => _owner.State.PreviewNoteColor;

    /// <summary>A running operation holds the overlay's foreground: a progress panel or companion window.</summary>
    public bool OperationBusy => _owner.State.Operations.IsHeld( OperationHold.Overlay );

    public bool HasGesture => _owner.Canvas.HasGesture;

    /// <summary>When a drawing tool last pressed on the canvas or finished a stroke.</summary>
    internal long DrawnAt => _owner.State.DrawnAt;

    /// <summary>Where the pointer is on the overlay, on the toolbar or anywhere else, or null once it has left the overlay.</summary>
    internal Point2? Pointer => _owner.Held.PointerAway ? null : _owner.Held.Pointer;

    /// <summary>
    /// A menu or panel the toolbar opened is showing: one of its popups, the colour picker or Pen feel. Checked on every frame, so it
    /// indexes the stack instead of enumerating it.
    /// </summary>
    internal bool ToolbarMenuOpen
    {
        get
        {
            var items = _owner.State.Surfaces.Items;
            for ( var index = 0; index < items.Count; index++ )
            {
                if ( items[index] is ToolbarPopupSurface or ColorPickerSurface or FontPickerSurface )
                {
                    return true;
                }
            }

            return _owner.PenFeelOpen;
        }
    }

    /// <summary>Asks for a new shortcut for a command, as Ctrl+Enter does in the palette.</summary>
    internal Outcome EditShortcut( string command ) => _owner.Chrome.EditShortcut( _owner.Commands.Get( command ) );

    public PresentationMode PresentationMode => _owner.Canvas.Presentation.Mode;

    public float SpotlightMagnification => _owner.State.SpotlightMagnification;

    public bool CanMagnifySpotlight => _owner.State.CanMagnifySpotlight;

    public bool IsChecked( string name ) => _owner.Panels.IsChecked( name );

    public Availability Availability( string name ) => _owner.Availability( name, null, UiText );

    public StyleEditSession? BeginStyleEdit( string? property = null ) => _owner.Styles.BeginStyleEdit( property: property );

    internal Outcome SetPenSmoothing( int value ) => _owner.PenFeelView.SetSmoothing( value );

    internal Outcome SetShapeDetection( int value ) => _owner.PenFeelView.SetDetection( value );

    public Outcome ActivateToolbar( string command, Rect2? anchor = null ) => _owner.ToolbarCommands.ActivateToolbar( command, anchor );

    public Outcome OpenPropertyColor( string property, Rect2? anchor = null ) =>
        _owner.ToolbarCommands.OpenColorPicker( property, anchor, PropertiesTarget );

    public Outcome PreviewColor( Rgba color ) => _owner.ToolbarCommands.PreviewColor( color );

    public Outcome ApplyFill( Rgba color ) => _owner.ToolbarCommands.ApplyFill( color );

    public Outcome RecolorSwatch( int index, Rect2 anchor ) => _owner.ToolbarCommands.RecolorSwatch( index, anchor );

    public Outcome Execute( string command, Point2? anchor = null ) => _owner.Execute( command, anchor: anchor, slow: true );

    /// <summary>Runs a command for one of several things, such as a board chosen in a list.</summary>
    public Outcome Execute( string command, object value ) => _owner.Execute( command, value, slow: true );

    public void RestoreToolbarPosition( ToolbarConfig config ) => _owner.ToolbarCommands.RestorePosition( config );

    public Outcome MoveToolbar( Vector2 delta, Rect2 bounds ) => _owner.ToolbarCommands.MoveToolbar( delta, bounds );

    public Outcome OpenToolbarMenu( string pane, Rect2 anchor ) => _owner.ToolbarCommands.OpenToolbarMenu( pane, anchor );

    public bool PenFeelOpen => _owner.PenFeelOpen;

    public Outcome OpenPenFeel( Rect2? anchor ) => _owner.OpenPenFeel( anchor );

    public Outcome OpenCanvasMenuPane( string pane ) => _owner.ToolbarCommands.OpenCanvasMenuPane( pane );

    internal Outcome SetReplayPace( int milliseconds ) => _owner.ToolbarCommands.SetReplayPace( milliseconds );

    public Outcome ToolbarPreference( string command ) => _owner.ToolbarCommands.ToolbarPreference( command );

    public void Close( SurfaceId id ) => _owner.State.Surfaces.Remove( id );

    public void Tell( string message ) => _owner.State.Notices.Tell( message );
}
