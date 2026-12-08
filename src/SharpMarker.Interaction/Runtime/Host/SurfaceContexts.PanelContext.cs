using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.Interaction.Boards;
using SharpMarker.Interaction.Chrome;
using SharpMarker.Interaction.Commands;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Notices;
using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Presentation;
using SharpMarker.Interaction.Recording;
using SharpMarker.Interaction.Runtime.Core;
using ProtocolNames = SharpMarker.Interaction.Names.ProtocolNames;

namespace SharpMarker.Interaction.Runtime.Host;

internal sealed partial class PanelContext : IBoardBadgeContext, IReplayBarContext, IActivityContext, IRecordingChipContext, IRecordingStartContext,
    IPresenterTimerContext, IInputHudContext, IPassthroughChipContext, IShortcutCaptureContext, IFontPickerContext, IZoomPillContext, IStatusBarContext,
    IContextMenuContext, IFindPlacement
{
    private readonly InteractionRuntime _owner;

    internal PanelContext( InteractionRuntime owner ) => _owner = owner;

    public UiText UiText => _owner.UiText;

    public bool BoardHints => _owner.BoardHoldHints;

    public Session Session => _owner.State.Session;

    public FontCatalog? Fonts => _owner.Styles.Fonts;

    public ImmutableArray<string> RecentFonts => _owner.Styles.RecentFonts;

    public string FontFamily => _owner.Styles.CurrentFontFamily;

    public Outcome ChooseFont( string family ) => _owner.Execute( CommandNames.SetFontFamily, family );

    /// <summary>What the state revisions count now, which a retained surface keys what it built on.</summary>
    public StateRevisions Revisions => _owner.State.Revisions;

    public PanelVisualState VisualState
    {
        get
        {
            var revisions = _owner.State.Revisions;
            var preview = _owner.Canvas.HasGesture || _owner.Styles.Active is not null;
            var busy = _owner.State.Operations.IsHeld( OperationHold.Document );

            return new( revisions.Session, revisions.Selection, revisions.Chrome, revisions.Toolbar, Presentation, Zoom, _owner.Typing, preview, busy,
                _owner.State.StyleLibrary.ChosenPreset is not null, _owner.Sessions.Info.SavedAtUtc, _owner.PaletteSource.Update );
        }
    }

    public Scene Scene => _owner.State.Scene;

    public BoardId ActiveBoard => _owner.State.Session.Document.ActiveBoard.Id;

    /// <summary>The boards New board › offers: the built-in ones, then the configured templates.</summary>
    public IReadOnlyList<Board> BoardDefinitions => ConfiguredBoards.Definitions( _owner.State.Config.Boards );

    public Rect2 FreeArea => _owner.ChromeLayout.FreeArea;

    /// <summary>The free area for presentation chrome, clear of the toolbar where it is drawn while dodging.</summary>
    public Rect2 FloatingFreeArea => _owner.ChromeLayout.FloatingFreeArea;

    public Rect2? StatusLayoutBounds => _owner.ChromeLayout.StatusLayoutBounds;

    public Rect2? StatusBandBounds => _owner.ChromeLayout.StatusBandBounds;

    public Rect2? DrawnToolbarBounds => _owner.ChromeLayout.DrawnToolbarBounds;

    public PresenterTimer Timer => _owner.Timer;

    public Outcome StartRecording( ) => _owner.Recording.StartRecording( );

    public Outcome CancelRecording( ) => _owner.Recording.CancelRecording( );

    public Outcome StopRecording( ) => _owner.Recording.StopRecording( );

    /// <summary>How long the recording has run; nothing outside a running recording, which alone shows its mark.</summary>
    public TimeSpan RecordingElapsed =>
        _owner.State.RecordingStage is RunningRecording running ? _owner.State.Clock.Elapsed( running.Since, _owner.State.Clock.Timestamp ) : TimeSpan.Zero;

    public Outcome StopReplay( ) => _owner.Playback.Stop( tell: false );

    public void PlayOrPauseReplay( ) => _owner.Playback.PlayOrPauseReplay( );

    public void ShowReplayPlace( int index ) => _owner.Playback.ShowReplayPlace( index );

    public void MoveReplayStart( int index ) => _owner.Playback.MoveReplayStart( index );

    public void MoveReplayEnd( int index ) => _owner.Playback.MoveReplayEnd( index );

    public void CutReplay( ) => _owner.Playback.CutReplay( );

    public void CancelReplayCut( ) => _owner.Playback.CancelReplayCut( );

    public bool HidesPresentation => _owner.CanvasView.HidePresentation;

    /// <summary>The floating chrome's current drawn geometry, refreshed before the dependent badge chooses its position.</summary>
    public IReadOnlyList<Rect2> FloatingObstacles => _owner.ChromeLayout.FloatingObstacles;

    public IReadOnlyList<Rect2> RestingObstacles => _owner.ChromeLayout.RestingObstacles;

    /// <summary>What a floating piece keeps clear of besides itself.</summary>
    public IReadOnlyList<Rect2> RestingObstaclesBesides( ISurface surface ) => _owner.ChromeLayout.RestingObstaclesBesides( surface );

    public IReadOnlyList<Rect2> PillObstacles( ISurface subject, List<Rect2> obstacles ) => _owner.ChromeLayout.PillObstacles( subject, obstacles );

    public Size2 Size => _owner.State.Viewport.Size;

    public float Zoom => _owner.Scenes.TouchView.PendingZoom ?? _owner.State.Viewport.Zoom;

    public bool ZoomLocked => _owner.State.Viewport.Locked;

    /// <summary>A delivery chip or a notice's toast holds the status band's right end.</summary>
    public bool StatusBandBusy => _owner.ChromeLayout.StatusBandBusy;

    /// <summary>The Frozen chip is wanted while a user hold or a visual redaction holds pixels and the authored switch allows it.</summary>
    public bool FrozenChipVisible => _owner.State.Freeze.ChipVisible;

    /// <summary>The status line is on and the review screen, which has its own, is not open.</summary>
    public bool StatusBarAvailable => _owner.ChromeLayout.StatusBarAvailable;

    public bool FloatingBadgeShown => _owner.ChromeLayout.FloatingBadgeShown;

    /// <summary>The zoom pill is wanted: the configuration decides how the overlay starts, and the Zoom pill command changes it for this run.</summary>
    public bool ZoomPillVisible => _owner.State.ZoomPillVisible;

    /// <summary>
    /// While the zoom pill is hidden, a zoom above 100% shows in the status line, or here in the corner badge when the status line is hidden,
    /// as Wayscriber hands its zoom chip's readout on.
    /// </summary>
    public bool ZoomInBadge => _owner.ChromeLayout.ZoomInBadge;

    /// <summary>The corner badge shows the board and page, the zoom while the pill is hidden, or both.</summary>
    public bool CornerBadgeShown => _owner.ChromeLayout.CornerBadgeShown;

    public BadgePosition FloatingBadgePosition => _owner.State.Config.Overlay.FloatingBadgePosition;

    public PresentationMode Presentation => _owner.Canvas.Presentation.Mode;

    /// <summary>
    /// The status line while it or a notice shows; the review screen has its own size line and hints instead. While Presenter or Focus mode
    /// hides the status line, a notice shows alone. During recording startup only the sharing explanation can show.
    /// </summary>
    public StatusVisual? Status
    {
        get
        {
            var state = _owner.State;
            if ( state.ChromeMode == ChromeMode.Recording && state.Notices.Kind != NoticeKind.RecordingPortalPurpose )
            {
                return null;
            }

            if ( state.Surfaces.Contains( new( SurfaceNames.Review ) ) ||
                 state is { StatusVisible: false, Notices.Text: null, WaitingMessages: 0 } )
            {
                return null;
            }

            if ( state.ChromeHidesStatus && state.ChromeMode != ChromeMode.Recording )
            {
                return state.Notices.Text is not null || state.WaitingMessages > 0 ? StatusFormat.WithoutStatus( state, _owner.UiText ) : null;
            }

            return _owner.CanvasView.Status( _owner.Canvas.Presentation.Mode, _owner.Canvas.Presentation.Clicks );
        }
    }

    /// <summary>A chrome mode hides the status line, and with it the zoom pill and the corner badge.</summary>
    public bool ChromeHidesStatus => _owner.State.ChromeHidesStatus;

    /// <summary>Passthrough lets input reach the desktop; only its chip takes pointer input.</summary>
    public bool Passthrough => _owner.State.ChromeMode == ChromeMode.Passthrough;

    /// <summary>What passthrough's drawing was asked to do, for the chip's label and button.</summary>
    public DrawRequest Drawing => _owner.State.Drawing.Requested;

    /// <summary>Where passthrough's chip is and how it shows.</summary>
    public PassthroughLayout PassthroughLayout => _owner.Passthrough.Layout;

    public InputHud InputHud => _owner.InputHud;

    public InputHudConfig InputHudConfig => _owner.State.InputHudOptions;

    /// <summary>
    /// Where the toolbar rests on screen; empty while it shows nothing. Where it rests, not where a stroke has it aside, so what keeps clear
    /// of it does not move with it.
    /// </summary>
    public Rect2? ToolbarBounds => _owner.ChromeLayout.ToolbarBounds;

    /// <summary>The status line itself is on; a notice shown alone never takes clicks.</summary>
    public bool StatusVisible => _owner.State.StatusBarShown;

    public int WaitingMessages => _owner.State.WaitingMessages;

    public PresentationConfig StatusBarOptions => _owner.State.StatusBarOptions;

    public ITextLayoutEngine TextLayout => _owner.State.ShapeContext.TextLayout;

    public InteractionClock Clock => _owner.State.Clock;

    /// <summary>A standalone toolbar popup anchored to the chrome that opened it.</summary>
    public Outcome OpenStatusMenu( string pane, Rect2 anchor ) => _owner.ToolbarCommands.OpenToolbarMenu( pane, anchor, standalone: true );

    public Outcome OpenRadialMenu( Point2 at ) => _owner.OpenRadialMenu( at, flick: false );

    public Outcome OpenColorPicker( Rect2 anchor ) => _owner.ToolbarCommands.OpenColorPicker( anchor: anchor );

    public CommandCatalog Commands => _owner.Commands;

    public int SelectionCount => _owner.State.Selection.Length;

    public string ToolName => UiLabels.ToolName( _owner.State.Session.Tools.CurrentTool, _owner.UiText.Labels, _owner.State.EraserMode );

    /// <summary>The root menu header's muted detail: the tool, and the selection when there is one.</summary>
    public string MenuDetail => _owner.State.Selection.IsEmpty ? ToolName : UiText.ContextMenu.SelectionDetail( ToolName, _owner.State.Selection.Length );

    public Availability Availability( string name, object? value = null ) => _owner.Availability( name, value );

    public Outcome Execute( string name, Point2? anchor = null, bool fromPalette = false, object? value = null ) =>
        _owner.Execute( name, value, anchor: anchor, fromPalette: fromPalette, slow: true );

    public DrawingConfig DrawingConfig => _owner.State.Config.Drawing;

    public Outcome ChooseToolDrag( CommandDef command, DragModifier modifier ) => _owner.ChooseToolDrag( command, modifier );

    public string? ShortcutRefusal( CommandDef command, KeyEvent key ) => _owner.ShortcutRefusal( command, key.Key, key.Mods );

    public string? Notice => _owner.State.Notices.Text;

    public Outcome SetShortcut( CommandDef command, KeyEvent key ) => _owner.SetShortcut( command, key.Key, key.Mods );

    public Outcome AddShortcut( CommandDef command, KeyEvent key ) => _owner.AddShortcut( command, key.Key, key.Mods );

    public Outcome ReplaceShortcut( CommandDef command, KeyChord old, KeyEvent key ) => _owner.ReplaceShortcut( command, old, key.Key, key.Mods );

    public Outcome RemoveShortcut( CommandDef command, KeyChord chord ) => _owner.RemoveShortcut( command, chord );

    /// <summary>A command's keys, in the order the palette shows them.</summary>
    public ImmutableArray<ParsedChord> ShortcutChords( CommandDef command ) => Commands.Bindings( command.Id );

    /// <summary>A command's keys as the palette shows them, or empty with none.</summary>
    public string ShortcutKeys( CommandDef command ) => Commands.ShownKeys( command.Id );

    public bool IsChecked( string command ) => command switch
    {
        CommandNames.ToggleFreeze or CommandNames.ToggleFreezeMonitor => _owner.State.Viewport.Frozen is not null,
        CommandNames.ToggleLaserPointer => _owner.Canvas.Presentation.Mode == PresentationMode.Laser,
        CommandNames.ToggleSpotlight => _owner.Canvas.Presentation.Mode == PresentationMode.Spotlight,
        CommandNames.ToggleHighlightPointer => _owner.Canvas.Presentation.Mode == PresentationMode.Highlight,
        CommandNames.TogglePresenterMode => _owner.State.ChromeMode == ChromeMode.Presenter,
        CommandNames.ToggleFocusMode => _owner.State.ChromeMode == ChromeMode.Focus,
        CommandNames.TogglePassthrough => _owner.State.ChromeMode == ChromeMode.Passthrough,
        CommandNames.PassthroughDrawToggle => _owner.State.Drawing.Requested is DrawRequest.Held or DrawRequest.Sticky,
        CommandNames.PassthroughDrawStroke => _owner.State.Drawing.Requested == DrawRequest.OneStroke,
        CommandNames.ToggleInputHud => _owner.InputHud.On,
        CommandNames.ToggleClickHighlights => _owner.Canvas.Presentation.Clicks,
        CommandNames.ToggleFloatingBadge => _owner.State.FloatingBadgeVisible,
        CommandNames.ToggleZoomChip => _owner.State.ZoomPillVisible,
        CommandNames.TogglePresenterTimer => _owner.Timer.Shown,
        CommandNames.ColorProfileNormal => _owner.State.RenderProfileId == RenderProfileNames.Normal,
        CommandNames.ColorProfilePrint => _owner.State.ColorProfile == ColorProfile.Print,
        CommandNames.ColorProfileHighContrast => _owner.State.ColorProfile == ColorProfile.HighContrast,
        CommandNames.ToggleTextBold => _owner.Styles.Formatting.Current.Weight == TextFormatting.Bold,
        CommandNames.ToggleTextItalic => _owner.Styles.Formatting.Current.Italic,
        CommandNames.ToggleTextHalo => _owner.Styles.Formatting.Current.Halo,
        CommandNames.ToggleStrokeHalo => _owner.State.StrokeHalo != StrokeHalo.Off,
        CommandNames.ToggleSmartGuides => _owner.State.Config.Drawing.SmartGuides,
        CommandNames.ToggleFill => (_owner.FillShape( )?.Style ??
            _owner.State.Session.Tools.StyleFor( _owner.State.Session.Tools.CurrentTool )).Fill is not null,
        CommandNames.ToggleMeasure => _owner.RegionPicking.Measuring,
        CommandNames.ToggleNumberedArrows => _owner.State.Session.Tools.Arrow.Numbered,
        CommandNames.ToggleShapePen => _owner.State.Session.Tools.CurrentTool == Tool.ShapePen,
        CommandNames.EraserModeObject => _owner.State.EraserMode == EraserMode.Object,
        CommandNames.EraserModePixel or CommandNames.ToggleEraserMode => _owner.State.EraserMode == EraserMode.Pixel,
        CommandNames.EraserShapeRound => _owner.State.EraserShape == EraserShape.Round,
        CommandNames.EraserShapeRectangle => _owner.State.EraserShape == EraserShape.Rectangle,
        CommandNames.EnterStickyNoteMode => _owner.State.StickyNoteArmed,
        CommandNames.EnterTextMode => _owner.State.Session.Tools.CurrentTool == Tool.Text && !_owner.State.StickyNoteArmed,
        CommandNames.ToolbarLayoutSimple => _owner.State.Toolbar.Layout == ToolbarLayout.Simple,
        CommandNames.ToolbarLayoutRegular => _owner.State.Toolbar.Layout == ToolbarLayout.Regular,
        CommandNames.ToolbarLayoutAdvanced => _owner.State.Toolbar.Layout == ToolbarLayout.Advanced,
        CommandNames.ReturnToTransparent => _owner.State.Session.Document.ActiveBoard.Id == BoardId.Overlay,
        CommandNames.ToggleWhiteboard => _owner.State.Session.Document.ActiveBoard.Id == BoardId.Whiteboard,
        CommandNames.ToggleBlackboard => _owner.State.Session.Document.ActiveBoard.Id == BoardId.Blackboard,
        CommandNames.PinBoard => _owner.State.Session.Document.ActiveBoard.Pinned,
        _ when command.StartsWith( ProtocolNames.Enter, StringComparison.Ordinal ) && _owner.State.Session.Tools.CurrentTool == Tool.Polygon => command ==
            UiLabels.PolygonCommand( _owner.State.Session.Tools.Polygon.Kind ),
        _ when command.StartsWith( ProtocolNames.Enter, StringComparison.Ordinal ) =>
            command == ToolCommandNames.NameOf( _owner.State.Session.Tools.CurrentTool ),
        _ => false
    };

    public void Close( SurfaceId id ) => _owner.State.Surfaces.Remove( id );
}
