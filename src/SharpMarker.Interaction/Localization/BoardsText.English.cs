namespace SharpMarker.Interaction.Localization;

public sealed partial class BoardsText
{
    public static BoardsText English { get; } = new( )
    {
        BoardsAndPages = "Boards and pages",
        TypeToFilter = "Type to filter",
        FilterFormat = "Filter: {0}",
        BoardsPanelKeysHint = "Enter Open · Shift+Enter Keep open · Tab Boards · Arrows Choose · F2 Rename · Delete · Menu More · Alt+Arrows Move",
        BoardsFooter = "Enter Pages · Shift+Enter Open · Tab Pages · ↑↓ Browse · F2 Rename · Delete · Menu More · Alt+↑↓ Move",
        NewBoard = "New board",
        NewPage = "+ New page",
        More = "More",
        NoBoardsOrPagesMatch = "No boards or pages match",
        NoPagesMatch = "No pages match",
        CloseBoardsAndPagesFirst = "Close Boards and pages first",
        PageCountNoneFormat = "{1}No pages yet",
        PageCountOneFormat = "{1}{0} page",
        PageCountManyFormat = "{1}{0} pages",
        PinnedMark = "Pinned · ",
        BadgeFormat = "Board {0}/{1}: {2} | Page {3}/{4}",
        CopyDrag = "Copy · Alt",
        MoveDrag = "Move",
        CopyPageFormat = "Copy {0} to {1}",
        MovePageFormat = "Move {0} to {1} · Alt copies",
        MoveHereFormat = "Move {0} here",
        DropOnABoardToMoveItFormat = "Drop {0} on a board to move it there · Esc cancels",
        DropAmongTheBoardsBesideItEscFormat = "Drop {0} among the boards beside it · Esc cancels",
        CloseTheBoardPeekFirst = "Close the board peek first",
        AllBoardsAndPages = "All boards and pages ↓",
        NoPagesYet = "No pages yet",
        KeyFallback = "the key",
        ClickAPageOrAndEnterEscClose = "Click a page, or ←→ and Enter · Esc Close",
        EnterOrAClickShowsEscCloseFormat = "Enter or a click shows {0} · Esc Close",
        PointOrToChooseThenLetGoFormat = "Point or ←→ to choose, then let go of {0} · Esc Cancel",
        LetGoOfToShowEscCancelFormat = "Let go of {0} to show {1} · Esc Cancel"
    };
}
