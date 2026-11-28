namespace SharpMarker.Interaction.Localization;

public sealed partial class SimplifiedChineseBoardsText
{
    public override string DragAction( bool copy ) => copy ? _copyDrag : _moveDrag;

    private readonly string _copyDrag;

    private readonly string _moveDrag;

    private readonly string _enterOrAClickShowsEscClose;

    private readonly string _pointOrToChooseThenLetGo;

    private readonly string _letGoOfToShowEscCancel;

    private readonly string _dropOnABoardToMoveIt;

    private readonly string _dropAmongTheBoardsBesideItEsc;

    private readonly string _moveHere;

    private readonly string _filter;

    public override string EnterOrAClickShowsEscClose( string target ) =>
        string.Format( System.Globalization.CultureInfo.InvariantCulture, _enterOrAClickShowsEscClose, target );

    public override string PointOrToChooseThenLetGo( string key ) =>
        string.Format( System.Globalization.CultureInfo.InvariantCulture, _pointOrToChooseThenLetGo, key );

    public override string LetGoOfToShowEscCancel( string key, string target ) =>
        string.Format( System.Globalization.CultureInfo.InvariantCulture, _letGoOfToShowEscCancel, key, target );

    public override string DropOnABoardToMoveIt( string name ) =>
        string.Format( System.Globalization.CultureInfo.InvariantCulture, _dropOnABoardToMoveIt, name );

    public override string DropAmongTheBoardsBesideItEsc( string name ) =>
        string.Format( System.Globalization.CultureInfo.InvariantCulture, _dropAmongTheBoardsBesideItEsc, name );

    public override string MoveHere( string name ) =>
        string.Format( System.Globalization.CultureInfo.InvariantCulture, _moveHere, name );

    public override string Filter( string query ) =>
        string.Format( System.Globalization.CultureInfo.InvariantCulture, _filter, query );
}
