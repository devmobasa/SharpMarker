using System.Collections.Immutable;
using System.Globalization;

namespace SharpMarker.Domain;

/// <summary>A page's own background. A page normally shows its board (<see cref="InheritBackground"/>); a picture page shows an image.</summary>
public abstract record Background;

/// <summary>The page shows its board's look.</summary>
public sealed record InheritBackground : Background;

public enum ImageFit
{
    Contain, Cover, Stretch
}

public sealed record ImageBackground( AssetId Asset, ImageFit Fit = ImageFit.Contain ) : Background
{
    public Rect2? Frame { get; init; }

    /// <summary>The colour under and around the picture; none shows the board's.</summary>
    public Rgba? Underlay { get; init; }
}

/// <summary>A page: one of its board's pages, with its drawing.</summary>
public sealed record Scene( SceneId Id, BoardId Board, string Name, Background Background, ImmutableArray<Shape> Shapes, int NextCallout, int NextArrowLabel )
{
    /// <summary>Notes on the temporary question canvas, captured by history and omitted from saved sessions.</summary>
    public ImmutableDictionary<ShapeId, string> QuestionNotes { get; init; } = ImmutableDictionary<ShapeId, string>.Empty;

    /// <summary>The number order chosen on a temporary question canvas.</summary>
    public ImmutableArray<ShapeId> QuestionMarkOrder { get; init; } = [];

    /// <summary>Question marks that the user keeps in the image without a number.</summary>
    public ImmutableHashSet<ShapeId> UnnumberedQuestionMarks { get; init; } = ImmutableHashSet<ShapeId>.Empty;

    public static Scene CreateFirstPage( BoardId? board = null ) => Create( NumberedPageName( 1 ), board: board );

    public static string NumberedPageName( int number ) => string.Create( CultureInfo.InvariantCulture, $"Page {number}" );

    public static Scene Create( string name, Background? background = null, BoardId? board = null ) => new( SceneId.New( ), board ?? BoardId.Overlay, name,
        background ?? new InheritBackground( ), [], 1, 1 );
}

public sealed record DeletedScene( Scene Scene, int OriginalIndex, DateTimeOffset DeletedUtc );

/// <summary>
/// The boards in their order and every page in one order, each board's pages in theirs; the page shown, which is its board's active page;
/// and the bins of deleted pages and deleted boards.
/// </summary>
public sealed record Document(
    ImmutableArray<Board> Boards,
    ImmutableArray<Scene> Scenes,
    SceneId ActiveScene,
    ImmutableArray<DeletedScene> DeletedScenes,
    ImmutableArray<DeletedBoard> DeletedBoards,
    ImmutableDictionary<AssetId, AssetInfo> Assets )
{
    /// <summary>
    /// Every page the document keeps: the live ones, the deleted ones that can still be restored, and the pages of deleted boards. A history,
    /// a saved image, an offset or an id may belong to any of them.
    /// </summary>
    public IEnumerable<Scene> AllScenes( ) => Scenes
        .Concat( DeletedScenes.Select( deleted => deleted.Scene ) )
        .Concat( DeletedBoards.SelectMany( deleted => deleted.Pages ) );

    public Scene Active
    {
        get
        {
            foreach ( var scene in Scenes )
            {
                if ( scene.Id == ActiveScene )
                {
                    return scene;
                }
            }

            throw new InvalidOperationException( "The shown page is not a live page." );
        }
    }

    public Board ActiveBoard => BoardOf( Active );

    /// <summary>A live page's board, or, for a page whose board is gone, a transparent stand-in.</summary>
    public Board BoardOf( Scene page ) => FindBoard( page.Board ) ?? BoardTemplates.Overlay with { Id = page.Board };

    public Board? FindBoard( BoardId id )
    {
        foreach ( var board in Boards )
        {
            if ( board.Id == id )
            {
                return board;
            }
        }

        return null;
    }

    /// <summary>Where a page stands among its board's live pages, counted from 0, and how many those are; read on every frame.</summary>
    public (int Index, int Count) PagePlace( Scene page )
    {
        var index = -1;
        var count = 0;
        foreach ( var scene in Scenes )
        {
            if ( scene.Board != page.Board )
            {
                continue;
            }

            if ( scene.Id == page.Id )
            {
                index = count;
            }

            count++;
        }

        return (index, count);
    }

    /// <summary>A board's live pages, in order.</summary>
    public IEnumerable<Scene> PagesOf( BoardId board ) => Scenes.Where( scene => scene.Board == board );

    /// <summary>The boards as lists show them and slots count them: the pinned ones first, each group in the boards' order.</summary>
    public IEnumerable<Board> ListedBoards( ) => Boards
        .Where( board => board.Pinned )
        .Concat( Boards.Where( board => !board.Pinned ) );

    /// <summary>The live pages board by board, in the boards' order: how lists and exports of every page show them.</summary>
    public IEnumerable<Scene> PagesByBoard( ) => Boards.SelectMany( board => PagesOf( board.Id ) );

    /// <summary>Shows a live page, which becomes its board's active page.</summary>
    public Document Activate( SceneId page )
    {
        var board = Scenes.First( scene => scene.Id == page ).Board;

        return this with
        {
            ActiveScene = page,
            Boards = Boards
                .Select( item => item.Id == board ? item with { ActivePage = page } : item )
                .ToImmutableArray( )
        };
    }
}

public sealed record HistoryStep( string Label, Scene Before, Scene After, string? SquashKey = null )
{
    /// <summary>When the step was made; none for a step older than this field.</summary>
    public DateTimeOffset? At { get; init; }

    /// <summary>Whether a replay between the marks starts on the drawing after this step.</summary>
    public bool MarksStart { get; init; }

    /// <summary>Whether a replay between the marks ends on the drawing after this step.</summary>
    public bool MarksEnd { get; init; }
}

public sealed record SceneHistory( ImmutableArray<HistoryStep> Undo, ImmutableArray<HistoryStep> Redo )
{
    public static SceneHistory Empty { get; } = new( [], [] );
}

public sealed record SessionInfo( Guid Id, string Name, DateTimeOffset CreatedUtc );

public sealed record Session(
    Document Document,
    ImmutableDictionary<SceneId, SceneHistory> Histories,
    ToolSettings Tools,
    ImmutableArray<Rgba> RecentColors,
    SessionInfo Info )
{
    /// <summary>How far a page may be moved from its start each way, where its coordinates keep a fraction of a pixel.</summary>
    public const float MaxPageOffset = 1_000_000;

    /// <summary>Where each page that has been moved was moved to; a page that is not here shows from its start.</summary>
    public ImmutableDictionary<SceneId, Vector2> PageOffsets { get; init; } = ImmutableDictionary<SceneId, Vector2>.Empty;

    /// <summary>
    /// Where the canvas's origin sits in the desktop layout, in logical pixels, once it has been shown across several monitors: the place of
    /// the monitor it first opened on there, so what was drawn there stays where it was. None while it has only been shown on one monitor.
    /// </summary>
    public Point2? CanvasAnchor { get; init; }

    /// <summary>
    /// The page each named view shows when views keep pages of their own, such as one page per monitor; a view that is not here, or whose
    /// page is gone, shows the active page.
    /// </summary>
    public ImmutableDictionary<string, SceneId> ViewPages { get; init; } = ImmutableDictionary<string, SceneId>.Empty;

    /// <summary>A new session on <paramref name="start"/>, with the built-in boards as <paramref name="builtIns"/> sets them, if given.</summary>
    public static Session Create( string name = "Default", TimeProvider? time = null, BoardId? start = null, ImmutableArray<Board> builtIns = default )
    {
        var document = BoardTemplates.Seed( start ?? BoardId.Overlay, builtIns );

        return new( document, document.Scenes.ToImmutableDictionary( scene => scene.Id, _ => SceneHistory.Empty ), ToolSettings.Create( ), [],
            new SessionInfo( Guid.CreateVersion7( ), name, (time ?? TimeProvider.System).GetUtcNow( ) ) );
    }
}

public sealed class SceneIndex
{
    public ImmutableArray<Shape> Source { get; }

    private readonly Dictionary<ShapeId, int> _positions;

    private SceneIndex( ImmutableArray<Shape> shapes )
    {
        Source = shapes;
        _positions = new( shapes.Length );
        for ( var i = 0; i < shapes.Length; i++ )
        {
            _positions.Add( shapes[i].Id, i );
        }
    }

    public static SceneIndex For( Scene scene, SceneIndex? previous = null ) => previous?.Source == scene.Shapes ? previous : new( scene.Shapes );

    public bool TryGet( ShapeId id, out Shape? shape )
    {
        var found = _positions.TryGetValue( id, out var index );
        shape = found ? Source[index] : null;

        return found;
    }

    internal bool TryGetPosition( ShapeId id, out int index ) => _positions.TryGetValue( id, out index );

    public ImmutableArray<ShapeId> ExpandGroups( IEnumerable<ShapeId> ids )
    {
        var selected = ids.ToHashSet( );
        var groups = new HashSet<GroupId>( );
        foreach ( var id in selected )
        {
            if ( TryGet( id, out var shape ) && shape?.Group is { } group )
            {
                groups.Add( group );
            }
        }

        return Source
            .Where( shape => selected.Contains( shape.Id ) || shape.Group is { } group && groups.Contains( group ) )
            .Select( shape => shape.Id )
            .ToImmutableArray( );
    }
}
