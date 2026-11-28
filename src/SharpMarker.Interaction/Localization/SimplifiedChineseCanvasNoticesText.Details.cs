namespace SharpMarker.Interaction.Localization;

public sealed partial class SimplifiedChineseCanvasNoticesText
{
    private readonly string _clearedOne;

    private readonly string _clearedMany;

    public override string Cleared( int count, string? undo ) => string.Format( System.Globalization.CultureInfo.InvariantCulture,
         count == 1 ? _clearedOne : _clearedMany, count, UndoSuffix( undo ) );

    private readonly string _undoSuffix;

    public override string UndoSuffix( string? undo )
    {
        if ( string.IsNullOrEmpty( undo ) )
        {
            return "";
        }

        return string.Format( System.Globalization.CultureInfo.InvariantCulture, _undoSuffix, undo );
    }

    private readonly string _stoppedImages;

    private readonly string _undoImages;

    private readonly string _redoImages;

    public override string HistoryImages( bool stopped, bool backward )
    {
        if ( stopped )
        {
            return _stoppedImages;
        }

        return backward ? _undoImages : _redoImages;
    }
}
