namespace SharpMarker.Interaction.Localization;

public sealed partial class EnglishBoardsText : BoardsText
{
    public EnglishBoardsText( Func<string, string>? transform = null )
    {
        transform ??= static value => value;
        _copyDrag = transform( "Copy · Alt" );
        _moveDrag = transform( "Move" );
        BoardsFooter = transform( "Enter Pages · Shift+Enter Open · Tab Pages · ↑↓ Browse · F2 Rename · Delete · Menu More · Alt+↑↓ Move" );
        NewPage = transform( "+ New page" );
        KeyFallback = transform( "the key" );
        _noPages = transform( "{1}No pages yet" );
        _onePage = transform( "{1}{0} page" );
        _manyPages = transform( "{1}{0} pages" );
        _pinned = transform( "Pinned · " );
        _badge = transform( "Board {0}/{1}: {2} | Page {3}/{4}" );
        _copyPage = transform( "Copy {0} to {1}" );
        _movePage = transform( "Move {0} to {1} · Alt copies" );
        _enterOrAClickShowsEscClose = transform( "Enter or a click shows {0} · Esc Close" );
        _pointOrToChooseThenLetGo = transform( "Point or ←→ to choose, then let go of {0} · Esc Cancel" );
        _letGoOfToShowEscCancel = transform( "Let go of {0} to show {1} · Esc Cancel" );
        _dropOnABoardToMoveIt = transform( "Drop {0} on a board to move it there · Esc cancels" );
        _dropAmongTheBoardsBesideItEsc = transform( "Drop {0} among the boards beside it · Esc cancels" );
        _moveHere = transform( "Move {0} here" );
        _filter = transform( "Filter: {0}" );
        CloseTheBoardPeekFirst = transform( "Close the board peek first" );
        AllBoardsAndPages = transform( "All boards and pages ↓" );
        NoPagesYet = transform( "No pages yet" );
        ClickAPageOrAndEnterEscClose = transform( "Click a page, or ←→ and Enter · Esc Close" );
        NewBoard = transform( "New board" );
        CloseBoardsAndPagesFirst = transform( "Close Boards and pages first" );
        BoardsAndPages = transform( "Boards and pages" );
        TypeToFilter = transform( "Type to filter" );
        BoardsPanelKeysHint = transform(
            "Enter Open · Shift+Enter Keep open · Tab Boards · Arrows Choose · F2 Rename · Delete · Menu More · Alt+Arrows Move" );
        NoBoardsOrPagesMatch = transform( "No boards or pages match" );
        NoPagesMatch = transform( "No pages match" );
        More = transform( "More" );
    }

    public override string CloseTheBoardPeekFirst { get; }

    public override string AllBoardsAndPages { get; }

    public override string NoPagesYet { get; }

    public override string ClickAPageOrAndEnterEscClose { get; }

    public override string NewBoard { get; }

    public override string CloseBoardsAndPagesFirst { get; }

    public override string BoardsAndPages { get; }

    public override string TypeToFilter { get; }

    public override string BoardsPanelKeysHint { get; }

    public override string NoBoardsOrPagesMatch { get; }

    public override string NoPagesMatch { get; }

    public override string More { get; }
}
