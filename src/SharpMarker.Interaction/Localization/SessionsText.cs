using System.Globalization;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Localization;

/// <summary>The session panel's actions, prompts and summaries.</summary>
public sealed partial class SessionsText
{
    public required string CloseManageSessionsFirst { get; init; }

    public required string New { get; init; }

    public required string Open { get; init; }

    public required string Save { get; init; }

    public required string SaveAs { get; init; }

    public required string Rename { get; init; }

    public required string SaveSanitizedCopy { get; init; }

    public required string Info { get; init; }

    public required string Clear { get; init; }

    public required string DefaultSession { get; init; }

    public required string NoRecent { get; init; }

    public required string EscapeClose { get; init; }

    public required string SavedDatePattern { get; init; }

    public required string ForgetFormat { get; init; }

    public required string RecentFormat { get; init; }

    public required string TitleFormat { get; init; }

    public required string Unsaved { get; init; }

    public required string SavedFormat { get; init; }

    public required string PageFormat { get; init; }

    public required string PagesFormat { get; init; }

    public required string ImageKibibytesFormat { get; init; }

    public required string ImageMebibytesFormat { get; init; }

    public required string BackToFormat { get; init; }

    public required string ReturnedToFormat { get; init; }

    public required string ClearedFormat { get; init; }

    public required string ClearRefusedAtRecoveryFormat { get; init; }

    public required string NoSavedFileFormat { get; init; }

    public required string BackupOnlyFormat { get; init; }

    public required string DescribedFormat { get; init; }

    public required string BodyFormat { get; init; }

    public required string NoRoot { get; init; }

    public required string RootUnreadableFormat { get; init; }

    public required string UnreadableFormat { get; init; }

    public required string MissingImageFormat { get; init; }

    public required string MissingImagesFormat { get; init; }

    public required string BoardFormat { get; init; }

    public required string BoardsFormat { get; init; }

    public required string PageCountFormat { get; init; }

    public required string PageCountsFormat { get; init; }

    public required string ShapeFormat { get; init; }

    public required string ShapesFormat { get; init; }

    public required string History { get; init; }

    public required string NoHistory { get; init; }

    public required string BytesFormat { get; init; }

    public required string KibibytesFormat { get; init; }

    public required string MebibytesFormat { get; init; }

    public string Recent( string name, bool forget ) =>
        string.Format( CultureInfo.InvariantCulture, forget ? ForgetFormat : RecentFormat, name );

    public string Title( string name ) =>
        string.Format( CultureInfo.InvariantCulture, TitleFormat, name );

    public string Summary( int scenes, DateTimeOffset? savedAtUtc, long? assetBytes )
    {
        var culture = CultureInfo.InvariantCulture;
        var saved = Unsaved;
        if ( savedAtUtc is { } time )
        {
            var date = time.ToLocalTime( ).ToString( SavedDatePattern, culture );
            saved = string.Format( culture, SavedFormat, date );
        }

        var images = ImageBytes( assetBytes );

        return string.Format( culture, scenes == 1 ? PageFormat : PagesFormat, scenes, saved, images );
    }

    public string BackTo( string name ) =>
        string.Format( CultureInfo.InvariantCulture, BackToFormat, name );

    public string ReturnedTo( string name ) =>
        string.Format( CultureInfo.InvariantCulture, ReturnedToFormat, name );

    public string Cleared( string name, string recovery ) =>
        string.Format( CultureInfo.InvariantCulture, ClearedFormat, name, recovery );

    public string ClearRefusedAtRecovery( string failure, string recovery ) =>
        string.Format( CultureInfo.InvariantCulture, ClearRefusedAtRecoveryFormat, failure, recovery );

    /// <summary>One line, as Wayscriber's Info gives: the file, its size, what it holds and when it was saved.</summary>
    public string Describe( SessionFileSummary summary ) => summary.State switch
    {
        SavedFileState.Saved => string.Format( CultureInfo.InvariantCulture, DescribedFormat, summary.Name, Body( summary, summary.FileBytes ) ),
        SavedFileState.BackupOnly => string.Format( CultureInfo.InvariantCulture, BackupOnlyFormat, summary.Name, RootState( summary ),
            Body( summary, summary.BackupBytes ) ),
        SavedFileState.Unreadable => string.Format( CultureInfo.InvariantCulture, UnreadableFormat, summary.Name, summary.Reason ),
        _ => string.Format( CultureInfo.InvariantCulture, NoSavedFileFormat, summary.Name )
    };

    /// <summary>The summary's size, boards, pages, shapes, history, save time, images and any missing images.</summary>
    private string Body( SessionFileSummary summary, long? bytes )
    {
        var culture = CultureInfo.InvariantCulture;
        var boards = string.Format( culture, summary.Boards == 1 ? BoardFormat : BoardsFormat, summary.Boards );
        var pages = string.Format( culture, summary.Pages == 1 ? PageCountFormat : PageCountsFormat, summary.Pages );
        var shapes = string.Format( culture, summary.Shapes == 1 ? ShapeFormat : ShapesFormat, summary.Shapes );
        var saved = summary.SavedAtUtc is { } time
            ? string.Format( culture, SavedFormat, time.ToLocalTime( ).ToString( SavedDatePattern, culture ) )
            : Unsaved;
        var history = summary.History ? History : NoHistory;
        var images = ImageBytes( summary.ImageBytes );

        return string.Format( culture, BodyFormat, Size( bytes ?? 0 ), boards, pages, shapes, history, saved, images, Missing( summary.MissingImages ) );
    }

    private string ImageBytes( long? bytes )
    {
        if ( bytes is null or 0 )
        {
            return "";
        }

        if ( bytes < ByteUnits.Mebibyte )
        {
            return string.Format( CultureInfo.InvariantCulture, ImageKibibytesFormat, bytes.Value / ByteUnits.Kibibyte );
        }

        return string.Format( CultureInfo.InvariantCulture, ImageMebibytesFormat, bytes.Value / ( double ) ByteUnits.Mebibyte );
    }

    private string RootState( SessionFileSummary summary ) =>
        summary.RootMissing ? NoRoot : string.Format( CultureInfo.InvariantCulture, RootUnreadableFormat, summary.Reason );

    private string Missing( int? images ) => images switch
    {
        null or 0 => "",
        1 => string.Format( CultureInfo.InvariantCulture, MissingImageFormat, 1 ),
        _ => string.Format( CultureInfo.InvariantCulture, MissingImagesFormat, images )
    };

    private string Size( long bytes ) => ByteCount( bytes, BytesFormat, KibibytesFormat, MebibytesFormat );

    /// <summary>A byte count as Wayscriber writes one: bytes below 1 KiB, then KiB, then MiB, with one decimal.</summary>
    private static string ByteCount( long bytes, string bytesFormat, string kibibytesFormat, string mebibytesFormat )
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
