using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Boards;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Capture;
using SharpMarker.Interaction.Chrome;
using SharpMarker.Interaction.Commands;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Menus;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Notices;
using SharpMarker.Interaction.Presentation;
using SharpMarker.Interaction.Recording;
using SharpMarker.Interaction.Replay;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Sessions;
using SharpMarker.Interaction.Text;
using DomainTokens = global::SharpMarker.Domain;

namespace SharpMarker.Interaction.Runtime.Host;

/// <summary>Owner-thread interaction entry point. Workers receive effects and immutable values, never this state.</summary>
internal sealed partial class InteractionRuntime : ICommandRunner
{
    private UiText _uiText = null!;

    /// <summary>The interface text; replacing it counts in the chrome revision, as the chrome shows it.</summary>
    internal UiText UiText
    {
        get => _uiText;
        private set
        {
            _uiText = value;
            State.CountChromeChange( );
        }
    }

    UiText ICommandQueries.UiText => UiText;

    internal event Action<Exception>? EditFailed;

    internal CanvasSurface Canvas { get; }

    internal ToolbarSurface Toolbar { get; }

    /// <summary>The input HUD's chips, fed from every input before it is routed, so a key another surface takes shows too.</summary>
    internal InputHud InputHud { get; }

    internal RuntimeInput TouchInput { get; }

    internal PresenterTimer Timer { get; private set; } = null!;

    internal TextEditing Text { get; }

    internal StyleCommands Styles { get; }

    internal CanvasCommands CanvasCommands { get; }

    /// <summary>The edit-to-publish pipeline every edit goes through.</summary>
    internal DocumentPublisher Publisher { get; }

    /// <summary>The region picker and the measure ruler, with the picker's session and its claim on the freeze.</summary>
    internal RegionPicking RegionPicking { get; }

    /// <summary>Blur and pixelate redactions waiting for the desktop freeze that gives them pixels.</summary>
    internal PendingRedactions Redactions { get; }

    /// <summary>Undo all and Redo all step by step, Step undo and Step redo, and Replay drawing in its player.</summary>
    internal PlaybackController Playback { get; }

    internal TemporaryEraser TemporaryEraser { get; }

    internal Session PersistenceSnapshot => Publisher.Question?.BeforeSession ?? Onboarding.SessionBeforePractice ?? TemporaryEraser.PersistenceSnapshot;

    internal ChromeCommands Chrome { get; }

    /// <summary>Passthrough: input reaching the desktop, drawing that takes it back for a while, and who owns input meanwhile.</summary>
    internal PassthroughController Passthrough { get; }

    /// <summary>A screen recording's stages: offered, started, running and saved.</summary>
    internal RecordingLifecycle Recording { get; }

    internal DecisionBoard Decisions { get; }

    internal ResultNotices Results { get; }

    /// <summary>What Presenter mode turned on, and what was chosen by hand while it lasted.</summary>
    internal PresenterMode Presenter { get; }

    internal SceneCommands Scenes { get; }

    internal FreezeCompletion FreezeCompletion { get; }

    internal ToolbarCommands ToolbarCommands { get; }

    internal ViewGesture ViewMotion { get; }

    /// <summary>The first-run tour and the shortcut tips.</summary>
    internal Onboarding Onboarding { get; }

    /// <summary>The floating chrome's slides aside from a stroke or another contact under way on the canvas.</summary>
    internal ChromeDodges Dodges { get; }

    /// <summary>How far beyond a stroke's own half width chrome keeps out of its way.</summary>
    internal const float DodgeRoom = 40;

    /// <summary>
    /// The contact chrome dodges: the pointer while a press it holds is on the document, drawing, erasing, moving, resizing or dragging a text
    /// being edited, reaching the half width of the tool the press drew with on the output and room to come near; none while the pointer
    /// merely hovers, so controls stay where a hand reaches for them, while a press is on chrome or a panel, or once the pointer has left.
    /// </summary>
    internal DodgeContact? DodgeContact
    {
        get
        {
            if ( Held.PointerAway || !Router.ButtonsHeld || Router.Captured is not { } captured || !OnDocument( captured ) )
            {
                return null;
            }

            var tools = State.Session.Tools;
            var tool = captured == Canvas.Id ? Canvas.PressTool ?? tools.CurrentTool : tools.CurrentTool;

            return new( Held.Pointer, tools.StyleFor( tool )
                                     .Width *
                                 State.Viewport.Zoom /
                                 2 +
                                 DodgeRoom );
        }
    }

    internal Func<UiText, string> CaptureDeliveryCaption { get; set; } = static text => text.Operations.CaptureDelivery( false, false );

    internal bool? CaptureExitOverride { get; set; }

    internal string? NudgeSquash { get; private set; }

    /// <summary>What is held down and where the pointer is, from every input, whichever surface took it.</summary>
    internal HeldInput Held { get; }

    internal (string Name, object? Value, Modifiers Mods)? Repeat { get; set; }

    internal CanvasContext CanvasView { get; }

    internal TextContext TextView { get; }

    internal StyleContext StyleView { get; }

    /// <summary>Where the chrome panels keep clear of is laid out, and the free area every panel, popup, prompt and card is placed in.</summary>
    internal ChromeLayout ChromeLayout { get; }

    internal PanelContext Panels { get; }

    internal PaletteContext Palette { get; }

    /// <summary>The palette's rows besides the commands, what they preview and the values its command rows show.</summary>
    internal PaletteSource PaletteSource { get; }

    /// <summary>The palette's own commands, which a command runs before anything else it does.</summary>
    internal PaletteCommands PaletteCommands { get; }

    internal PromptContext Prompts { get; }

    internal OperationContext Operations { get; }

    internal SessionPanelContext Sessions { get; }

    internal PickerContext Picker { get; }

    internal WidgetContext Widgets { get; }

    internal BoardEditorContext BoardEditing { get; }

    internal BoardsPanelContext BoardsPanel { get; }

    public AppState State { get; }

    public InputRouter Router { get; }

    private CommandCatalog _commands = null!;

    /// <summary>The commands with their bindings and text; replacing them counts in the chrome revision, as the chrome shows them.</summary>
    public CommandCatalog Commands
    {
        get => _commands;
        private set
        {
            _commands = value;
            State.CountChromeChange( );
        }
    }

    internal InteractionRuntime( AppConfig config, TimeProvider time, ITextLayoutEngine layout, Size2 size, Session? session = null,
        IEnumerable<CommandChordGroup>? chordGroups = null, UiText? uiText = null )
    {
        State = new( config, time, layout, size, session );
        PaletteHistory = new( this );
        TouchInput = new( this );
        UiText = uiText ?? UiText.English;
        Publisher = new( this );
        RegionPicking = new( this );
        Redactions = new( this );
        Playback = new( this );
        ViewMotion = new( State.Clock );
        HoldHints = new( State.Clock );
        Text = new( this );
        Styles = new( this );
        CanvasCommands = new( this );
        TemporaryEraser = new( this );
        Chrome = new( this );
        Passthrough = new( this );
        Recording = new( this );
        Decisions = new( this );
        Results = new( this );
        Presenter = new( this );
        Scenes = new( this );
        FreezeCompletion = new( State, this, Publisher, RegionPicking, Scenes, Results, ChangeView );

        // A restored session opens its shown board where it was moved to.
        Scenes.SyncBoardOffset( );
        ToolbarCommands = new( this );
        _chordGroups = chordGroups;
        Commands = new( State.Config, UiText.Commands, UiText.Drag, chordGroups );
        CanvasView = new( this );
        TextView = new( this );
        StyleView = new( this );
        ChromeLayout = new( this );
        Panels = new( this );
        Palette = new( this );
        Prompts = new( this );
        Operations = new( this );
        Picker = new( this );
        Widgets = new( this );
        BoardEditing = new( this );
        BoardsPanel = new( this );
        Sessions = new( this );
        PaletteSource = new( State, this, Styles, Sessions );

        // The toolbar reads held input and practice state when it builds command buttons.
        Router = new( State.Surfaces ) { Shortcuts = Shortcut };
        Held = new( Router );
        Onboarding = new( this );
        Canvas = new( CanvasView );
        State.Surfaces.Push( Canvas );
        Toolbar = new( Widgets );
        Dodges = new( State.Clock, Toolbar );
        State.Surfaces.Push( Toolbar );
        State.Surfaces.Push( new StatusBarSurface( Panels ) );
        State.Surfaces.Push( new ZoomPillSurface( Panels ) );
        State.Surfaces.Push( new BoardBadgeSurface( Panels ) );
        Timer = new( State.Clock );
        State.Surfaces.Push( new PresenterTimerSurface( Panels ) );
        State.Surfaces.Push( new PassthroughChipSurface( Panels, Passthrough.Question ) );
        InputHud = new( State.Clock ) { On = State.Config.InputHud.Enabled };
        ConfigureOverlayPreferences( _overlayPreferences );
        State.Surfaces.Push( new InputHudSurface( Panels ) );
        PaletteCommands = new( State, this, Chrome, Styles, Scenes, Onboarding, Sessions );
        State.Surfaces.Push( new TourCardSurface( Onboarding ) );
        State.Surfaces.Push( new PlaybackGuardSurface( Playback ) );

        // Chrome that leaves the stack rests, so the same or another surface shown later starts where it rests. Then each surface ends what it
        // started or showed, however it closes, and starts what it shows as it opens.
        State.Surfaces.Removed += Dodges.Forget;
        State.Surfaces.Removed += static surface => surface.Closed( );
        State.Surfaces.Added += static surface => surface.Opened( );

        State.Surfaces.Added += surface =>
        {
            if ( surface.Id.Value is not (SurfaceNames.Toolbar or SurfaceNames.Canvas) && surface.Traits.HasFlag( SurfaceTraits.AcceptsKeys ) )
            {
                Toolbar.ReleaseKeyboardFocus( );
            }

            // However it opens, a modal surface needs the input passthrough gives away, so it ends passthrough. It ends the copy flash too:
            // the eyedropper reads what the overlay shows.
            if ( surface.Traits.HasFlag( SurfaceTraits.Modal ) )
            {
                Passthrough.SettlePassthrough( );
                EndCopyFlash( );
            }

            Onboarding.Opened( surface.Id );
        };
    }

    /// <summary>The key whose press runs a command now, so a command held on its key, as Peek at boards is, knows which release ends it.</summary>
    internal KeyCode? ShortcutKey { get; private set; }

    internal long? ShortcutTool { get; private set; }

    internal Shape? TypedShape => Text.Active?.Snapshot;

    /// <summary>
    /// The shape whose fill the Fill checkbox shows and <c>toggle_fill</c> flips: the shape being typed, else the primary selected shape when
    /// the edit can fill it, else the first selected shape it can (unlocked, outside a locked group, with a fill), else the primary; none
    /// without a selection, when the current tool's style decides. An unlocked, ungrouped primary needs no search; otherwise one pass over the
    /// scene finds the shape, so a large selection stays cheap.
    /// </summary>
    internal Shape? FillShape( )
    {
        if ( TypedShape is { } typed )
        {
            return typed;
        }

        if ( State.Selection.IsEmpty )
        {
            return null;
        }

        var primary = State.PrimaryShape;
        if ( primary is { Locked: false, Group: null } && HasFill( primary ) )
        {
            return primary;
        }

        var selected = State.Selection.ToHashSet( );
        var locked = State
            .Scene.Shapes.Where( shape => shape is { Locked: true, Group: not null } )
            .Select( shape => shape.Group!.Value )
            .ToHashSet( );

        bool Fillable( Shape shape ) => !shape.Locked && (shape.Group is null || !locked.Contains( shape.Group.Value )) && HasFill( shape );

        if ( primary is not null && Fillable( primary ) )
        {
            return primary;
        }

        return State.Scene.Shapes.FirstOrDefault( shape => selected.Contains( shape.Id ) && Fillable( shape ) ) is { } first
            ? State.ResolveShape( first ) ?? primary
            : primary;
    }

    /// <summary>Whether the shape's kind has a fill to turn on or off.</summary>
    internal bool HasFill( Shape shape ) => State
        .Kinds.For( shape )
        .Properties( shape )
        .Fields.Any( field => field.Id.Value == DomainTokens.DrawingPropertyNames.Fill );

    internal bool Typing => Text.Active is not null;

    internal bool StyleLibraryAvailable { get; set; } = true;

    /// <summary>The steps the shown scene can undo.</summary>
    private int UndoDepth => State.Session.Histories.TryGetValue( State.Scene.Id, out var history ) ? history.Undo.Length : 0;

    private readonly DisplayListBuilder _displayBuilder = new( );
}
