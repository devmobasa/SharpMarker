using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Chrome;
using SharpMarker.Interaction.Commands;
using SharpMarker.Interaction.Notices;
using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Presentation;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Sessions;

namespace SharpMarker.Interaction.Runtime.Host;

/// <summary>The current eraser choice. Numbered presets retain it; session files and the UI preference file do not.</summary>
public enum EraserMode
{
    Object, Pixel
}

public sealed partial class AppState
{
    private readonly SessionOwner _sessions;

    public Session Session => _sessions.Current;

    /// <summary>Whether a candidate keeps the rules every published session keeps, checked against the current one.</summary>
    internal bool Admits( Session candidate ) => _sessions.Admits( candidate );

    internal PublishResult Publish( Session candidate, PublicationIntent intent = PublicationIntent.Edit )
    {
        if ( intent == PublicationIntent.NewContent && ExceedsShapeLimit( candidate ) )
        {
            return PublishResult.ShapeLimit;
        }

        var before = Session;
        var previous = Session.Document;
        var board = Session.Document.ActiveBoard.Id;
        if ( !_sessions.Publish( candidate ) )
        {
            return PublishResult.Invalid;
        }

        if ( !ReferenceEquals( before, Session ) )
        {
            _sessionRevision++;
        }

        if ( Session.Document.ActiveBoard.Id != board )
        {
            PreviousBoard = board;
        }

        if ( previous.Active.Shapes != Session.Document.Active.Shapes || !ReferenceEquals( previous.Assets, Session.Document.Assets ) )
        {
            StatusSelection.Clear( );
        }

        return PublishResult.Published;
    }

    public Scene Scene => Session.Document.Active;

    internal bool OutputMoveSupported => Outputs.MoveSupported;

    /// <summary>How many monitors the overlay covers at once: one in Single, every monitor taking part across several.</summary>
    public int ViewCount => Outputs.Views;

    /// <summary>A replay's frame, shown in place of the scene it was taken from while that scene is the one shown; null for none.</summary>
    internal (Scene Source, Scene Frame)? Replay { get; set; }

    /// <summary>The scene as the canvas shows it: a replay's frame while one plays over the scene, else the scene itself.</summary>
    public Scene ShownScene => Replay is { } replay && ReferenceEquals( Scene, replay.Source ) ? replay.Frame : Scene;

    /// <summary>What the current page shows behind its drawings: the live desktop, its board, or its picture.</summary>
    public Backdrop Backdrop => Session.Document.BackdropOf( Scene );

    /// <summary>
    /// What the current page is drawn over: its backdrop, or, while the board editor changes the page's board, the board as it would look. Only
    /// drawing follows the editor's draft; capture, freezing and every other decision follow <see cref="Backdrop"/> until the change is kept. A replay of a
    /// board shows each frame on its own page's backdrop.
    /// </summary>
    public Backdrop ShownBackdrop => BoardDraft is { } draft && draft.Id == Scene.Board
        ? Backdrop.Of( draft.Look, Scene.Background )
        : Session.Document.BackdropOf( ShownScene );

    /// <summary>The board as the open board editor would leave it, for drawing only; null while no editor is open.</summary>
    internal Board? BoardDraft { get; set; }

    /// <summary>Who keeps the desktop frozen: the user's own hold, and the one question whether the freeze is still wanted.</summary>
    internal DesktopFreeze Freeze { get; }

    public bool HasPreview => PalettePreview?.Scene is not null || Overlay is not null;

    // Explicit inspection materializes a value. The input and paint paths use ResolveShape instead.
    public Scene? Preview => PalettePreview?.Scene ?? Overlay?.Snapshot( );

    internal Shape? ResolveShape( Shape shape ) =>
        Overlay is { } overlay ? overlay.Resolve( shape ) : PalettePreview?.Scene?.Shapes.FirstOrDefault( item => item.Id == shape.Id ) ?? shape;

    private SceneIndex? _index;

    internal SceneIndex Index => _index = SceneIndex.For( Scene, _index );

    internal Shape? PrimaryShape => Primary is { } id && Index.TryGet( id, out var shape ) ? ResolveShape( shape! ) : null;

    private ImmutableArray<ShapeId> _selection = [];

    public ImmutableArray<ShapeId> Selection
    {
        get => _selection;
        internal set => Change( ref _selection, value, ref _selectionRevision );
    }

    private ShapeId? _primary;

    public ShapeId? Primary
    {
        get => _primary;
        internal set => Change( ref _primary, value, ref _selectionRevision );
    }

    private Viewport _viewport = null!;

    public Viewport Viewport
    {
        get => _viewport;
        internal set => Change( ref _viewport, value, ref _viewRevision );
    }

    public SurfaceStack Surfaces { get; } = new( );

    public OperationPolicy Operations { get; }

    public ShapeKindRegistry Kinds { get; }

    public ShapeContext ShapeContext { get; }

    public InteractionClock Clock { get; }

    private AppConfig _config = null!;

    public AppConfig Config
    {
        get => _config;
        internal set => Replace( ref _config, value, ref _chromeRevision );
    }

    private string _productVersion = "unknown";

    public string ProductVersion
    {
        get => _productVersion;
        internal set => Change( ref _productVersion, value, ref _chromeRevision );
    }

    internal StatusSelection StatusSelection { get; } = new( );

    /// <summary>The halo pen strokes and shapes are shown and exported with; the configuration decides how the overlay starts.</summary>
    public StrokeHalo StrokeHalo { get; internal set; }

    /// <summary>What passthrough's drawing was asked to do; <see cref="DrawRequest.Off"/> outside passthrough.</summary>
    public PassthroughDrawing Drawing { get; internal set; }

    public bool KeyboardFocused => KeyboardFocusedSince is not null;

    /// <summary>When the overlay received its current keyboard focus, or null while it has none.</summary>
    public long? KeyboardFocusedSince { get; internal set; }

    /// <summary>The notice the status line leads with, its kind and when it goes.</summary>
    public NoticeBoard Notices { get; }

    internal int WaitingMessages => Notices.WaitingMessages;

    internal long? TextExitGuard { get; set; }

    internal long DrawnAt { get; set; }

    internal long Presses { get; set; }

    /// <summary>The presets, preset slots and palettes, and which of them are chosen.</summary>
    public StyleLibraryState StyleLibrary { get; } = new( );

    /// <summary>The board shown before the current one, where Whiteboard's and Blackboard's keys go back to when pressed on their own board.
    /// It lasts while the overlay runs, and a session that is opened or started forgets it.</summary>
    internal BoardId? PreviousBoard { get; set; }

    /// <summary>
    /// The pen colour the user had before the boards that give the pen a colour of their own, as Wayscriber's pen per board keeps it: given
    /// back on a board that keeps the user's colour, such as the live desktop. It lasts while the overlay runs; a new session starts it as
    /// <see cref="SessionDefaults.FirstPenBeforeBoards"/> gives, and a session that is opened forgets it.
    /// </summary>
    internal Rgba? PenBeforeBoards { get; set; }

    public AppState( AppConfig config, TimeProvider time, ITextLayoutEngine layout, Size2 size, Session? session = null )
    {
        Config = config.Normalize( );
        Clock = new( time );
        Notices = new( Clock, ( ) => ChromeMode == ChromeMode.Recording, ( ) => Config.Overlay.NoticeMs );
        Operations = new( Clock );
        Kinds = KindCatalog.Create( );
        _sessions = new( session ?? SessionDefaults.NewSession( "Default", time, Config ), Kinds );
        PenBeforeBoards = session is null ? SessionDefaults.FirstPenBeforeBoards( Session, Config ) : null;
        ShapeContext = new( layout, id => Session.Document.Assets.GetValueOrDefault( id ) );
        Viewport = new( size );
        Freeze = new( this );
        Toolbar = Config.Toolbar;
        StatusVisible = Config.Overlay.ShowStatusBar;
        StatusBarOptions = Config.Overlay;
        InputHudOptions = Config.InputHud;
        FloatingBadgeVisible = Config.Overlay.ShowFloatingBadge;
        ZoomPillVisible = Config.Overlay.ShowZoomPill;
        SpotlightMagnification = Config.Overlay.SpotlightMagnification;
        RenderProfileId = Config.RenderProfiles.StartingId( Config.Overlay.ColorProfile );
        ProfileViews = new( Config.RenderProfiles );
        StrokeHalo = Config.Drawing.StrokeHalo;
        EraserMode = SessionDefaults.StartingEraserMode( Config );
        EraserShape = SessionDefaults.StartingEraserShape( Config );
    }
}
