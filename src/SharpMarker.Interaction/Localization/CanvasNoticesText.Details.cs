namespace SharpMarker.Interaction.Localization;

public abstract partial class CanvasNoticesText
{
    public abstract string Cleared( int count, string? undo );

    public abstract string UndoSuffix( string? undo );

    public abstract string HistoryImages( bool stopped, bool backward );
}

public sealed partial class EnglishCanvasNoticesText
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
