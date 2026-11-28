namespace SharpMarker.Interaction.Localization;

public sealed partial class SimplifiedChineseSceneNoticesText
{
    private readonly string _noBoard;

    private readonly string _boardDeleted;

    private readonly string _restored;

    private readonly string _boardDuplicated;

    private readonly string _pageDeleted;

    private readonly string _movedTo;

    private readonly string _copiedTo;

    private readonly string _noBoardShowingTheLiveDesktop;

    public override string NoBoard( int slot ) =>
        string.Format( System.Globalization.CultureInfo.InvariantCulture, _noBoard, slot );

    public override string BoardDeleted( string name ) =>
        string.Format( System.Globalization.CultureInfo.InvariantCulture, _boardDeleted, name );

    public override string Restored( string name ) =>
        string.Format( System.Globalization.CultureInfo.InvariantCulture, _restored, name );

    public override string BoardDuplicated( string name ) =>
        string.Format( System.Globalization.CultureInfo.InvariantCulture, _boardDuplicated, name );

    public override string PageDeleted( string name ) =>
        string.Format( System.Globalization.CultureInfo.InvariantCulture, _pageDeleted, name );

    public override string MovedTo( string name, string? target ) =>
        string.Format( System.Globalization.CultureInfo.InvariantCulture, _movedTo, name, target );

    public override string CopiedTo( string name, string? target ) =>
        string.Format( System.Globalization.CultureInfo.InvariantCulture, _copiedTo, name, target );

    public override string NoBoardShowingTheLiveDesktop( string id ) =>
        string.Format( System.Globalization.CultureInfo.InvariantCulture, _noBoardShowingTheLiveDesktop, id );
}
