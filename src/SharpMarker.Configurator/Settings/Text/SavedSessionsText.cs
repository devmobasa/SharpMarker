using System.Collections.Frozen;
using System.Globalization;
using SharpMarker.Services.Persistence;

namespace SharpMarker.Configurator;

/// <summary>The Session page's Saved sessions card: Wayscriber's session list, its actions and their results.</summary>
public abstract class SavedSessionsText
{
    /// <param name="transform">The language's construction-time transform, applied once to each error text.</param>
    /// <param name="errors">The language's text for each <see cref="SessionLibraryError"/>.</param>
    protected SavedSessionsText( Func<string, string>? transform, IReadOnlyDictionary<SessionLibraryError, string> errors )
    {
        transform ??= static value => value;
        Errors = errors.ToFrozenDictionary( entry => entry.Key, entry => transform( entry.Value ) );
    }

    public abstract string Title { get; }

    public abstract string Refresh { get; }

    public abstract string Hint { get; }

    public abstract string Loading { get; }

    public abstract string Empty { get; }

    public abstract string Working { get; }

    public abstract string DisplayName { get; }

    public abstract string SaveName { get; }

    public abstract string DuplicateTarget { get; }

    public abstract string Duplicate { get; }

    public abstract string MoveTarget { get; }

    public abstract string Move { get; }

    public abstract string Reveal { get; }

    public abstract string Forget { get; }

    public abstract string Clear { get; }

    public abstract string ClearTools { get; }

    public abstract string ConfirmClear { get; }

    public abstract string Cancel { get; }

    public abstract string Never { get; }

    public IReadOnlyDictionary<SessionLibraryError, string> Errors { get; }

    public abstract string Times( string created, string opened, string saved );

    public abstract string Artifacts( SessionArtifacts artifacts );

    public abstract string ConfirmPrompt( string name );

    public abstract string ConfirmToolsPrompt( string name );

    public abstract string ClearedTools( string name );

    public abstract string Renamed( string name );

    public abstract string Forgot( string name );

    public abstract string Duplicated( string name, string path );

    public abstract string Moved( string name, string path );

    public abstract string Cleared( string name, string recovery );

    public abstract string NothingSaved( string name );

    public abstract string Revealed( string name );

    public abstract string FolderMissing( string folder );

    public abstract string RevealFailed( string name );

    public abstract string Partial( string message );

    public abstract string UnconfirmedPublication( string path );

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

    /// <summary>The artifact words present, in Wayscriber's order, joined and followed by their size.</summary>
    protected static string ArtifactList( SessionArtifacts artifacts, string[] words, string separator, string format, string size )
    {
        var present = new[] { artifacts.Primary, artifacts.Backup, artifacts.Damaged, artifacts.Images };
        var parts = words.Where( ( _, index ) => present[index] );

        return string.Format( CultureInfo.InvariantCulture, format, string.Join( separator, parts ), size );
    }

    private static class ByteUnits
    {
        internal const long Kibibyte = 1024;

        internal const long Mebibyte = Kibibyte * Kibibyte;
    }
}

public sealed class EnglishSavedSessionsText : SavedSessionsText
{
    private readonly string _times;

    private readonly string _noSavedFiles;

    private readonly string[] _artifactWords;

    private readonly string _artifacts;

    private readonly string _bytes;

    private readonly string _kibibytes;

    private readonly string _mebibytes;

    private readonly string _confirmPrompt;

    private readonly string _confirmToolsPrompt;

    private readonly string _clearedTools;

    private readonly string _renamed;

    private readonly string _forgot;

    private readonly string _duplicated;

    private readonly string _moved;

    private readonly string _cleared;

    private readonly string _nothingSaved;

    private readonly string _revealed;

    private readonly string _folderMissing;

    private readonly string _revealFailed;

    private readonly string _partial;

    private readonly string _unconfirmedPublication;

    public EnglishSavedSessionsText( Func<string, string>? transform = null ) : base( transform, ErrorCaptions )
    {
        transform ??= static value => value;
        Title = transform( "Saved sessions" );
        Refresh = transform( "Refresh" );
        Hint = transform( "Rename, Reveal file and Forget change only the recent list. Clear saved data keeps a recovery copy beside the session, " +
                          "then removes its files." );

        Loading = transform( "Loading sessions…" );
        Empty = transform( "No named sessions in the recent list yet." );
        Working = transform( "Working…" );
        DisplayName = transform( "Display name" );
        SaveName = transform( "Save name" );
        DuplicateTarget = transform( "Duplicate target path" );
        Duplicate = transform( "Duplicate" );
        MoveTarget = transform( "Move target path" );
        Move = transform( "Move" );
        Reveal = transform( "Reveal file" );
        Forget = transform( "Forget" );
        Clear = transform( "Clear saved data" );
        ClearTools = transform( "Clear tool state" );
        ConfirmClear = transform( "Confirm clear" );
        Cancel = transform( "Cancel" );
        Never = transform( "Never" );
        _times = transform( "Created {0} · last opened {1} · last saved {2}" );
        _noSavedFiles = transform( "No saved files" );
        _artifactWords = [transform( "primary" ), transform( "backup" ), transform( "damaged copy" ), transform( "images" )];
        _artifacts = transform( "{0} · {1}" );
        _bytes = transform( "{0} B" );
        _kibibytes = transform( "{0:0.0} KiB" );
        _mebibytes = transform( "{0:0.0} MiB" );
        _confirmPrompt = transform( "Clear saved data for {0}? A recovery copy is kept beside it." );
        _confirmToolsPrompt = transform( "Reset saved tools for {0} to configuration defaults? Boards, pages and history are preserved." );
        _clearedTools = transform( "Reset saved tools for {0}; boards, pages and history were preserved." );
        _renamed = transform( "Renamed session to {0}." );
        _forgot = transform( "Removed {0} from the recent list; no files were changed." );
        _duplicated = transform( "Duplicated {0} to {1}." );
        _moved = transform( "Moved {0} to {1}." );
        _cleared = transform( "Cleared saved data for {0}; the recovery copy is {1}." );
        _nothingSaved = transform( "No saved data found for {0}." );
        _revealed = transform( "Opened folder for {0}." );
        _folderMissing = transform( "Session folder does not exist: {0}" );
        _revealFailed = transform( "Could not open the folder for {0}." );
        _partial = transform( "{0} Some cleanup or recent-list bookkeeping did not finish." );
        _unconfirmedPublication = transform( "The files changed but may not be saved durably. Check the saved copy before retrying: {0}" );
    }

    public override string Title { get; }

    public override string Refresh { get; }

    public override string Hint { get; }

    public override string Loading { get; }

    public override string Empty { get; }

    public override string Working { get; }

    public override string DisplayName { get; }

    public override string SaveName { get; }

    public override string DuplicateTarget { get; }

    public override string Duplicate { get; }

    public override string MoveTarget { get; }

    public override string Move { get; }

    public override string Reveal { get; }

    public override string Forget { get; }

    public override string Clear { get; }

    public override string ClearTools { get; }

    public override string ConfirmClear { get; }

    public override string Cancel { get; }

    public override string Never { get; }

    public override string Times( string created, string opened, string saved ) => Format( _times, created, opened, saved );

    public override string Artifacts( SessionArtifacts artifacts )
    {
        if ( !artifacts.Any )
        {
            return _noSavedFiles;
        }

        return ArtifactList( artifacts, _artifactWords, ", ", _artifacts, ByteCount( artifacts.Bytes, _bytes, _kibibytes, _mebibytes ) );
    }

    public override string ConfirmPrompt( string name ) => Format( _confirmPrompt, name );

    public override string ConfirmToolsPrompt( string name ) => Format( _confirmToolsPrompt, name );

    public override string ClearedTools( string name ) => Format( _clearedTools, name );

    public override string Renamed( string name ) => Format( _renamed, name );

    public override string Forgot( string name ) => Format( _forgot, name );

    public override string Duplicated( string name, string path ) => Format( _duplicated, name, path );

    public override string Moved( string name, string path ) => Format( _moved, name, path );

    public override string Cleared( string name, string recovery ) => Format( _cleared, name, recovery );

    public override string NothingSaved( string name ) => Format( _nothingSaved, name );

    public override string Revealed( string name ) => Format( _revealed, name );

    public override string FolderMissing( string folder ) => Format( _folderMissing, folder );

    public override string RevealFailed( string name ) => Format( _revealFailed, name );

    public override string Partial( string message ) => Format( _partial, message );

    public override string UnconfirmedPublication( string path ) => Format( _unconfirmedPublication, path );

    private static string Format( string format, params object[] values ) => string.Format( CultureInfo.InvariantCulture, format, values );

    private static readonly Dictionary<SessionLibraryError, string> ErrorCaptions = new( )
    {
        [SessionLibraryError.NotInCatalogue] = "The session is no longer in the recent list.",
        [SessionLibraryError.InUse] = "Wayscriber has this session or its destination open; close it there first.",
        [SessionLibraryError.InvalidName] = "Use a name of 1–64 characters without control characters.",
        [SessionLibraryError.InvalidTarget] = "Choose another destination, in a folder that exists.",
        [SessionLibraryError.DestinationExists] = "A session already exists at that destination.",
        [SessionLibraryError.Missing] = "The session file is missing.",
        [SessionLibraryError.Unreadable] = "The saved session or one of its images is damaged or missing; it was left as it is.",
        [SessionLibraryError.TooLarge] = "The session file would be larger than Max file size in the session settings.",
        [SessionLibraryError.Failed] = "The session files could not be changed.",
        [SessionLibraryError.CatalogueFailed] = "The recent list could not be read or written."
    };
}
