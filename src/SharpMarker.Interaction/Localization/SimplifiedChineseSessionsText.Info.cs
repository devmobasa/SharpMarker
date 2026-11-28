using System.Globalization;
using SharpMarker.Interaction.Sessions;

namespace SharpMarker.Interaction.Localization;

public sealed partial class SimplifiedChineseSessionsText
{
    private readonly string _clearRefusedAtRecovery;

    private readonly string _backTo;

    private readonly string _returnedTo;

    private readonly string _cleared;

    private readonly string _noSavedFile;

    private readonly string _backupOnly;

    private readonly string _described;

    private readonly string _body;

    private readonly string _noRoot;

    private readonly string _rootUnreadable;

    private readonly string _unreadable;

    private readonly string _missingImages;

    private readonly string _boards;

    private readonly string _pageCounts;

    private readonly string _shapes;

    private readonly string _history;

    private readonly string _noHistory;

    private readonly string _bytes;

    private readonly string _kibibytes;

    private readonly string _mebibytes;

    public override string Info { get; }

    public override string Clear { get; }

    public override string DefaultSession { get; }

    public override string BackTo( string name ) => string.Format( CultureInfo.InvariantCulture, _backTo, name );

    public override string ReturnedTo( string name ) => string.Format( CultureInfo.InvariantCulture, _returnedTo, name );

    public override string Cleared( string name, string recovery ) => string.Format( CultureInfo.InvariantCulture, _cleared, name, recovery );

    public override string ClearRefusedAtRecovery( string failure, string recovery ) =>
        string.Format( CultureInfo.InvariantCulture, _clearRefusedAtRecovery, failure, recovery );

    public override string Describe( SessionFileSummary summary ) => summary.State switch
    {
        SavedFileState.Saved => string.Format( CultureInfo.InvariantCulture, _described, summary.Name, Body( summary, summary.FileBytes ) ),
        SavedFileState.BackupOnly => string.Format( CultureInfo.InvariantCulture, _backupOnly, summary.Name, RootState( summary ),
            Body( summary, summary.BackupBytes ) ),
        SavedFileState.Unreadable => string.Format( CultureInfo.InvariantCulture, _unreadable, summary.Name, summary.Reason ),
        _ => string.Format( CultureInfo.InvariantCulture, _noSavedFile, summary.Name )
    };

    /// <summary>The summary's size, boards, pages, shapes, history, save time, images and any missing images.</summary>
    private string Body( SessionFileSummary summary, long? bytes )
    {
        var culture = CultureInfo.InvariantCulture;
        var boards = string.Format( culture, _boards, summary.Boards );
        var pages = string.Format( culture, _pageCounts, summary.Pages );
        var shapes = string.Format( culture, _shapes, summary.Shapes );
        var saved = summary.SavedAtUtc is { } time ? string.Format( culture, _saved, time.ToLocalTime( ).ToString( "M月d日 HH:mm", culture ) ) : _unsaved;
        var history = summary.History ? _history : _noHistory;
        var images = ImageBytes( summary.ImageBytes );

        return string.Format( culture, _body, Size( bytes ?? 0 ), boards, pages, shapes, history, saved, images, Missing( summary.MissingImages ) );
    }

    private string RootState( SessionFileSummary summary ) =>
        summary.RootMissing ? _noRoot : string.Format( CultureInfo.InvariantCulture, _rootUnreadable, summary.Reason );

    private string Missing( int? images ) => images is null or 0 ? "" : string.Format( CultureInfo.InvariantCulture, _missingImages, images );

    private string Size( long bytes ) => ByteCount( bytes, _bytes, _kibibytes, _mebibytes );
}
