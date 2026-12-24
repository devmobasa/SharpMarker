using System.Globalization;

namespace SharpMarker.Interaction.Localization;

/// <summary>
/// The boards panel and board peek: headings, hints and empty states, with one instance for each language. A property whose name ends in
/// <c>Format</c> is a pattern that only the methods of this class fill in.
/// </summary>
public sealed partial class BoardsText
{
    /// <summary>The heading of the boards panel.</summary>
    public required string BoardsAndPages { get; init; }

    /// <summary>The panel's filter while nothing is typed.</summary>
    public required string TypeToFilter { get; init; }

    /// <summary>The panel's filter once something is typed. {0} is the typed text.</summary>
    public required string FilterFormat { get; init; }

    /// <summary>The panel's footer while the keyboard is on the pages.</summary>
    public required string BoardsPanelKeysHint { get; init; }

    /// <summary>The panel's footer while the keyboard is on the boards.</summary>
    public required string BoardsFooter { get; init; }

    /// <summary>The row that adds a board, and the heading of the menu it opens.</summary>
    public required string NewBoard { get; init; }

    /// <summary>The card that adds a page.</summary>
    public required string NewPage { get; init; }

    /// <summary>The button that opens the menu of a board or page.</summary>
    public required string More { get; init; }

    /// <summary>Shown when the panel lists no board.</summary>
    public required string NoBoardsOrPagesMatch { get; init; }

    /// <summary>Shown when the filter leaves no page.</summary>
    public required string NoPagesMatch { get; init; }

    /// <summary>Why a command is refused while the boards panel is open.</summary>
    public required string CloseBoardsAndPagesFirst { get; init; }

    /// <summary>The page count of a board not yet opened. {1} is <see cref="PinnedMark"/> or empty.</summary>
    public required string PageCountNoneFormat { get; init; }

    /// <summary>The page count of a board with one page. {0} is the count and {1} is <see cref="PinnedMark"/> or empty.</summary>
    public required string PageCountOneFormat { get; init; }

    /// <summary>The page count of a board with more pages. {0} is the count and {1} is <see cref="PinnedMark"/> or empty.</summary>
    public required string PageCountManyFormat { get; init; }

    /// <summary>Stands before the page count of a pinned board.</summary>
    public required string PinnedMark { get; init; }

    /// <summary>The board badge. {0} is the board's number of {1} boards, {2} its name, and {3} the page's number of {4} pages.</summary>
    public required string BadgeFormat { get; init; }

    /// <summary>On the picture of the dragged page or board while letting go copies it.</summary>
    public required string CopyDrag { get; init; }

    /// <summary>On the picture of the dragged page or board while letting go moves it.</summary>
    public required string MoveDrag { get; init; }

    /// <summary>The footer while letting go copies the dragged page. {0} is the page and {1} the board.</summary>
    public required string CopyPageFormat { get; init; }

    /// <summary>The footer while letting go moves the dragged page. {0} is the page and {1} the board.</summary>
    public required string MovePageFormat { get; init; }

    /// <summary>The footer while letting go moves the dragged board or page to that place. {0} is its name.</summary>
    public required string MoveHereFormat { get; init; }

    /// <summary>The footer while a page is dragged and letting go would do nothing. {0} is the page.</summary>
    public required string DropOnABoardToMoveItFormat { get; init; }

    /// <summary>The footer while a board is dragged and letting go would do nothing. {0} is the board.</summary>
    public required string DropAmongTheBoardsBesideItEscFormat { get; init; }

    /// <summary>Why a command is refused while the board peek is open.</summary>
    public required string CloseTheBoardPeekFirst { get; init; }

    /// <summary>The peek's link to the boards panel.</summary>
    public required string AllBoardsAndPages { get; init; }

    /// <summary>The peek's card for a board that has no page.</summary>
    public required string NoPagesYet { get; init; }

    /// <summary>Stands for the key that holds the peek open when no binding names it.</summary>
    public required string KeyFallback { get; init; }

    /// <summary>The footer of a peek that stays open, while no page is chosen.</summary>
    public required string ClickAPageOrAndEnterEscClose { get; init; }

    /// <summary>The footer of a peek that stays open, while a page is chosen. {0} is the page.</summary>
    public required string EnterOrAClickShowsEscCloseFormat { get; init; }

    /// <summary>The footer of a peek held open by a key, while no page is chosen. {0} is the key.</summary>
    public required string PointOrToChooseThenLetGoFormat { get; init; }

    /// <summary>The footer of a peek held open by a key, while a page is chosen. {0} is the key and {1} the page.</summary>
    public required string LetGoOfToShowEscCancelFormat { get; init; }

    /// <summary>What letting go of a dragged page or board does.</summary>
    public string DragAction( bool copy ) => copy ? CopyDrag : MoveDrag;

    public string PageCount( int count, bool pinned ) =>
        string.Format( CultureInfo.InvariantCulture, PageCountFormat( count ), count, pinned ? PinnedMark : "" );

    public string Badge( int board, int boards, string name, int page, int pages ) =>
        string.Format( CultureInfo.InvariantCulture, BadgeFormat, board, boards, name, page, pages );

    public string DropPage( string name, string? board, bool copy ) =>
        string.Format( CultureInfo.InvariantCulture, copy ? CopyPageFormat : MovePageFormat, name, board );

    public string EnterOrAClickShowsEscClose( string target ) =>
        string.Format( CultureInfo.InvariantCulture, EnterOrAClickShowsEscCloseFormat, target );

    public string PointOrToChooseThenLetGo( string key ) =>
        string.Format( CultureInfo.InvariantCulture, PointOrToChooseThenLetGoFormat, key );

    public string LetGoOfToShowEscCancel( string key, string target ) =>
        string.Format( CultureInfo.InvariantCulture, LetGoOfToShowEscCancelFormat, key, target );

    public string DropOnABoardToMoveIt( string name ) =>
        string.Format( CultureInfo.InvariantCulture, DropOnABoardToMoveItFormat, name );

    public string DropAmongTheBoardsBesideItEsc( string name ) =>
        string.Format( CultureInfo.InvariantCulture, DropAmongTheBoardsBesideItEscFormat, name );

    public string MoveHere( string name ) =>
        string.Format( CultureInfo.InvariantCulture, MoveHereFormat, name );

    public string Filter( string query ) =>
        string.Format( CultureInfo.InvariantCulture, FilterFormat, query );

    /// <summary>A board not yet opened has no pages yet, which its row says rather than counting zero.</summary>
    private string PageCountFormat( int count ) => count switch
    {
        0 => PageCountNoneFormat,
        1 => PageCountOneFormat,
        _ => PageCountManyFormat
    };
}
