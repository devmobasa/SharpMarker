using System.Globalization;
using SharpMarker.Interaction.Sessions;

namespace SharpMarker.Interaction.Localization;

/// <summary>Wayscriber's Info, Clear and way home: the panel rows and the notices their results give.</summary>
public abstract partial class SessionsText
{
    public abstract string Info { get; }

    public abstract string Clear { get; }

    public abstract string DefaultSession { get; }

    public abstract string BackTo( string name );

    public abstract string ReturnedTo( string name );

    public abstract string Cleared( string name, string recovery );

    public abstract string ClearRefusedAtRecovery( string failure, string recovery );

    /// <summary>One line, as Wayscriber's Info gives: the file, its size, what it holds and when it was saved.</summary>
    public abstract string Describe( SessionFileSummary summary );

    /// <summary>A byte count as Wayscriber writes one: bytes below 1 KiB, then KiB, then MiB, with one decimal.</summary>
    protected static string ByteCount( long bytes, string bytesFormat, string kibibytesFormat, string mebibytesFormat )
    {
        if ( bytes < ByteUnits.Kibibyte )
        {
            return string.Format( CultureInfo.InvariantCulture, bytesFormat, bytes );
        }

        if ( bytes < ByteUnits.Mebibyte )
        {
            return string.Format( CultureInfo.InvariantCulture, kibibytesFormat, bytes / ( double ) ByteUnits.Kibibyte );
        }

        return string.Format( CultureInfo.InvariantCulture, mebibytesFormat, bytes / ( double ) ByteUnits.Mebibyte );
    }

    private static class ByteUnits
    {
        internal const long Kibibyte = 1024;

        internal const long Mebibyte = Kibibyte * Kibibyte;
    }
}

public sealed partial class EnglishSessionsText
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

    private readonly string _board;

    private readonly string _boards;

    private readonly string _pageCount;

    private readonly string _pageCounts;

    private readonly string _shape;

    private readonly string _shapes;

    private readonly string _history;

    private readonly string _noHistory;

    private readonly string _missingImage;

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
        var boards = string.Format( culture, summary.Boards == 1 ? _board : _boards, summary.Boards );
        var pages = string.Format( culture, summary.Pages == 1 ? _pageCount : _pageCounts, summary.Pages );
        var shapes = string.Format( culture, summary.Shapes == 1 ? _shape : _shapes, summary.Shapes );
        var saved = summary.SavedAtUtc is { } time ? string.Format( culture, _saved, time.ToLocalTime( ).ToString( "d MMM, HH:mm", culture ) ) : _unsaved;
        var history = summary.History ? _history : _noHistory;
        var images = ImageBytes( summary.ImageBytes );

        return string.Format( culture, _body, Size( bytes ?? 0 ), boards, pages, shapes, history, saved, images, Missing( summary.MissingImages ) );
    }

    private string RootState( SessionFileSummary summary ) =>
        summary.RootMissing ? _noRoot : string.Format( CultureInfo.InvariantCulture, _rootUnreadable, summary.Reason );

    private string Missing( int? images ) => images switch
    {
        null or 0 => "",
        1 => _missingImage,
        _ => string.Format( CultureInfo.InvariantCulture, _missingImages, images )
    };

    private string Size( long bytes ) => ByteCount( bytes, _bytes, _kibibytes, _mebibytes );
}
