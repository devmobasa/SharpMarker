namespace SharpMarker.Interaction.Localization;

/// <summary>The boards panel and board peek: headings, hints and empty states.</summary>
public abstract partial class BoardsText
{
    public abstract string CloseTheBoardPeekFirst { get; }

    public abstract string AllBoardsAndPages { get; }

    public abstract string NoPagesYet { get; }

    public abstract string ClickAPageOrAndEnterEscClose { get; }

    public abstract string NewBoard { get; }

    public abstract string CloseBoardsAndPagesFirst { get; }

    public abstract string BoardsAndPages { get; }

    public abstract string TypeToFilter { get; }

    public abstract string BoardsPanelKeysHint { get; }

    public abstract string NoBoardsOrPagesMatch { get; }

    public abstract string NoPagesMatch { get; }

    public abstract string More { get; }
}
