using System.Globalization;
using SharpMarker.Services.Persistence;

namespace SharpMarker.Configurator;

/// <summary>
/// The Session page's Saved sessions card: Wayscriber's session list, its actions and their results, with one instance for each language.
/// A property whose name ends in <c>Format</c> is a pattern that only the methods of this class fill in.
/// </summary>
public sealed partial class SavedSessionsText
{
    public required string Title { get; init; }

    public required string Refresh { get; init; }

    public required string Hint { get; init; }

    public required string Loading { get; init; }

    public required string Empty { get; init; }

    public required string Working { get; init; }

    public required string DisplayName { get; init; }

    public required string SaveName { get; init; }

    public required string DuplicateTarget { get; init; }

    public required string Duplicate { get; init; }

    public required string MoveTarget { get; init; }

    public required string Move { get; init; }

    public required string Reveal { get; init; }

    public required string Forget { get; init; }

    public required string Clear { get; init; }

    public required string ClearTools { get; init; }

    public required string ConfirmClear { get; init; }

    public required string Cancel { get; init; }

    public required string Never { get; init; }

    public required string NoSavedFiles { get; init; }

    public required string ArtifactSeparator { get; init; }

    public required IReadOnlyList<string> ArtifactWords { get; init; }

    public required IReadOnlyDictionary<SessionLibraryError, string> Errors { get; init; }

    public required string TimesFormat { get; init; }

    public required string ArtifactsFormat { get; init; }

    public required string BytesFormat { get; init; }

    public required string KibibytesFormat { get; init; }

    public required string MebibytesFormat { get; init; }

    public required string ConfirmPromptFormat { get; init; }

    public required string ConfirmToolsPromptFormat { get; init; }

    public required string ClearedToolsFormat { get; init; }

    public required string RenamedFormat { get; init; }

    public required string ForgotFormat { get; init; }

    public required string DuplicatedFormat { get; init; }

    public required string MovedFormat { get; init; }

    public required string ClearedFormat { get; init; }

    public required string NothingSavedFormat { get; init; }

    public required string RevealedFormat { get; init; }

    public required string FolderMissingFormat { get; init; }

    public required string RevealFailedFormat { get; init; }

    public required string PartialFormat { get; init; }

    public required string UnconfirmedPublicationFormat { get; init; }

    public string Times( string created, string opened, string saved ) =>
        string.Format( CultureInfo.InvariantCulture, TimesFormat, created, opened, saved );

    public string Artifacts( SessionArtifacts artifacts )
    {
        if ( !artifacts.Any )
        {
            return NoSavedFiles;
        }

        var present = new[] { artifacts.Primary, artifacts.Backup, artifacts.Damaged, artifacts.Images };
        var parts = ArtifactWords.Where( ( _, index ) => present[index] );

        return string.Format( CultureInfo.InvariantCulture, ArtifactsFormat, string.Join( ArtifactSeparator, parts ), ByteCount( artifacts.Bytes ) );
    }

    public string ConfirmPrompt( string name ) => string.Format( CultureInfo.InvariantCulture, ConfirmPromptFormat, name );

    public string ConfirmToolsPrompt( string name ) => string.Format( CultureInfo.InvariantCulture, ConfirmToolsPromptFormat, name );

    public string ClearedTools( string name ) => string.Format( CultureInfo.InvariantCulture, ClearedToolsFormat, name );

    public string Renamed( string name ) => string.Format( CultureInfo.InvariantCulture, RenamedFormat, name );

    public string Forgot( string name ) => string.Format( CultureInfo.InvariantCulture, ForgotFormat, name );

    public string Duplicated( string name, string path ) => string.Format( CultureInfo.InvariantCulture, DuplicatedFormat, name, path );

    public string Moved( string name, string path ) => string.Format( CultureInfo.InvariantCulture, MovedFormat, name, path );

    public string Cleared( string name, string recovery ) => string.Format( CultureInfo.InvariantCulture, ClearedFormat, name, recovery );

    public string NothingSaved( string name ) => string.Format( CultureInfo.InvariantCulture, NothingSavedFormat, name );

    public string Revealed( string name ) => string.Format( CultureInfo.InvariantCulture, RevealedFormat, name );

    public string FolderMissing( string folder ) => string.Format( CultureInfo.InvariantCulture, FolderMissingFormat, folder );

    public string RevealFailed( string name ) => string.Format( CultureInfo.InvariantCulture, RevealFailedFormat, name );

    public string Partial( string message ) => string.Format( CultureInfo.InvariantCulture, PartialFormat, message );

    public string UnconfirmedPublication( string path ) => string.Format( CultureInfo.InvariantCulture, UnconfirmedPublicationFormat, path );

    /// <summary>A byte count as Wayscriber writes one: bytes below 1 KiB, then KiB, then MiB, with one decimal.</summary>
    private string ByteCount( long bytes )
    {
        if ( bytes < ByteUnits.Kibibyte )
        {
            return string.Format( CultureInfo.InvariantCulture, BytesFormat, bytes );
        }

        if ( bytes < ByteUnits.Mebibyte )
        {
            return string.Format( CultureInfo.InvariantCulture, KibibytesFormat, bytes / ( double ) ByteUnits.Kibibyte );
        }

        return string.Format( CultureInfo.InvariantCulture, MebibytesFormat, bytes / ( double ) ByteUnits.Mebibyte );
    }

    private static class ByteUnits
    {
        internal const long Kibibyte = 1024;

        internal const long Mebibyte = Kibibyte * Kibibyte;
    }
}
