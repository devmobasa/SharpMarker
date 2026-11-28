namespace SharpMarker.Interaction.Localization;

public abstract partial class BoardsText
{
    public abstract string BoardsFooter { get; }

    public abstract string NewPage { get; }

    public abstract string KeyFallback { get; }

    public abstract string PageCount( int count, bool pinned );

    public abstract string Badge( int board, int boards, string name, int page, int pages );

    public abstract string DropPage( string name, string? board, bool copy );
}

public sealed partial class EnglishBoardsText
{
    public override string BoardsFooter { get; }

    public override string NewPage { get; }

    public override string KeyFallback { get; }

    private readonly string _noPages;

    private readonly string _onePage;

    private readonly string _manyPages;

    private readonly string _pinned;

    public override string PageCount( int count, bool pinned ) => string.Format( System.Globalization.CultureInfo.InvariantCulture,
         PageCountFormat( count ), count, pinned ? _pinned : "" );

    /// <summary>A board not yet opened has no pages yet, which its row says rather than counting zero.</summary>
    private string PageCountFormat( int count ) => count switch
    {
        0 => _noPages,
        1 => _onePage,
        _ => _manyPages
    };

    private readonly string _badge;

    public override string Badge( int board, int boards, string name, int page, int pages ) =>
        string.Format( System.Globalization.CultureInfo.InvariantCulture, _badge, board, boards, name, page, pages );

    private readonly string _copyPage;

    private readonly string _movePage;

    public override string DropPage( string name, string? board, bool copy ) =>
        string.Format( System.Globalization.CultureInfo.InvariantCulture, copy ? _copyPage : _movePage, name, board );
}
