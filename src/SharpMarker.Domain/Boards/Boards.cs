using System.Collections.Immutable;

namespace SharpMarker.Domain;

/// <summary>A board's stable id: a slug of lowercase letters and digits with single hyphens between them, such as "board-3".</summary>
public readonly record struct BoardId( string Value )
{
    public const int MaxLength = 32;

    /// <summary>The live desktop's board. It always exists and always has a page.</summary>
    public static BoardId Overlay { get; } = new( "overlay" );

    public static BoardId Whiteboard { get; } = new( "whiteboard" );

    public static BoardId Blackboard { get; } = new( "blackboard" );

    public bool IsValid => Value is { Length: > 0 and <= MaxLength } &&
                           Value[0] != '-' &&
                           Value[^1] != '-' &&
                           !Value.Contains( "--" ) &&
                           Value.All( c => char.IsAsciiLetterLower( c ) || char.IsAsciiDigit( c ) || c == '-' );

    public override string ToString( ) => Value;
}

/// <summary>How a board looks: its colour, none for the live desktop, and its paper, which a transparent board keeps but does not show.</summary>
public sealed record BoardLook( Rgba? Color, Paper Paper )
{
    public static BoardLook Transparent { get; } = new( null, Paper.Plain );

    public static BoardLook Solid( Rgba color ) => new( color, Paper.Plain );
}

/// <summary>
/// The pen a board starts with when it is switched to: a colour of its own, a colour that contrasts with the board, or, with neither, the
/// colour the user already has.
/// </summary>
public sealed record BoardPen( Rgba? Color, bool AutoContrast )
{
    public static BoardPen Keep { get; } = new( null, false );

    public static BoardPen Contrast { get; } = new( null, true );

    /// <summary>
    /// The colour the pen takes on a board that looks like <paramref name="look"/>: this pen's own, else, when it contrasts, black on a light
    /// board and white on a dark one, as Wayscriber picks; none on the live desktop, or when the board keeps the user's colour.
    /// </summary>
    public Rgba? For( BoardLook look ) => look.Color is not { } board ? null : Color ?? (AutoContrast ? Contrasting( board ) : null);

    private static Rgba Contrasting( Rgba board ) =>
        DrawingColors.Named( (0.2126 * board.R + 0.7152 * board.G + 0.0722 * board.B) / 255 > 0.5 ? "black" : "white" );
}

/// <summary>
/// A board: its id, name and look, the page it opens on, which is none exactly while it has no pages, its pen, whether it is pinned to the top
/// of the list, and whether its pages are saved.
/// </summary>
public sealed record Board( BoardId Id, string Name, BoardLook Look, SceneId? ActivePage, BoardPen Pen, bool Pinned, bool Persist = true );

/// <summary>A deleted board with its pages in order, kept to be restored with them where it stood.</summary>
public sealed record DeletedBoard( Board Board, int OriginalIndex, ImmutableArray<Scene> Pages, DateTimeOffset DeletedUtc );

/// <summary>The built-in boards, and the one way a session's document starts.</summary>
public static class BoardTemplates
{
    public static Board Overlay { get; } = new( BoardId.Overlay, "Transparent", BoardLook.Transparent, null, BoardPen.Keep, false );

    public static Board Whiteboard { get; } =
        new( BoardId.Whiteboard, "Whiteboard", BoardLook.Solid( BoardColors.Whiteboard ), null, BoardPen.Contrast, false );

    public static Board Blackboard { get; } =
        new( BoardId.Blackboard, "Blackboard", BoardLook.Solid( BoardColors.Blackboard ), null, BoardPen.Contrast, false );

    /// <summary>A whiteboard ruled in squares, 24 apart.</summary>
    public static Board GraphPaper { get; } = new( new( LocalNames.GraphPaper ), "Graph paper",
        BoardLook.Solid( BoardColors.Whiteboard ) with { Paper = new( PaperKind.Grid, 24 ) }, null, BoardPen.Contrast, false );

    /// <summary>A blueprint's deep blue, ruled in squares 32 apart, with a white pen.</summary>
    public static Board Blueprint { get; } = new( new( "blueprint" ), "Blueprint",
        BoardLook.Solid( BoardColors.Blueprint ) with { Paper = new( PaperKind.Grid, 32 ) }, null, BoardPen.Contrast, false );

    public static ImmutableArray<Board> BuiltIns { get; } = [Overlay, Whiteboard, Blackboard];

    /// <summary>The boards a new board can start as, in the order New board lists them; each is added under an id of its own.</summary>
    public static ImmutableArray<Board> Definitions { get; } = [Whiteboard, Blackboard, GraphPaper, Blueprint];

    /// <summary>
    /// A new document: the built-in boards, as <paramref name="builtIns"/> sets them if given, an empty first page on Overlay, which always
    /// has one, and on <paramref name="start"/> too when that is another board, where it opens. A board other than these has no pages until it
    /// is first opened. The built-in boards given keep their ids and order, and the live desktop's stays transparent on plain paper.
    /// </summary>
    public static Document Seed( BoardId start, ImmutableArray<Board> builtIns = default )
    {
        builtIns = builtIns.IsDefault ? BuiltIns : builtIns;
        if ( !builtIns
                 .Select( board => board.Id )
                 .SequenceEqual( BuiltIns.Select( board => board.Id ) ) ||
             builtIns[0].Look != BoardLook.Transparent )
        {
            throw new ArgumentException( "The built-in boards keep their ids and order, and the live desktop's its look.", nameof( builtIns ) );
        }

        if ( !builtIns.Any( board => board.Id == start ) )
        {
            throw new ArgumentException( "A document starts on a built-in board.", nameof( start ) );
        }

        var overlay = Scene.CreateFirstPage( );
        var first = start == BoardId.Overlay ? overlay : Scene.CreateFirstPage( start );
        ImmutableArray<Scene> pages = start == BoardId.Overlay ? [overlay] : [overlay, first];
        var boards = builtIns
            .Select( board => board with
            {
                ActivePage = pages.FirstOrDefault( page => page.Board == board.Id )
                    ?.Id
            } )
            .ToImmutableArray( );

        return new( boards, pages, first.Id, [], [], ImmutableDictionary<AssetId, AssetInfo>.Empty );
    }
}

file static class LocalNames
{
    internal const string GraphPaper = "graph-paper";
}
