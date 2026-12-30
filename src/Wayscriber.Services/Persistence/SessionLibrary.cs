using System.Collections.Immutable;
using Wayscriber.Config;
using Wayscriber.Config.Storage;
using ConfigTokens = global::Wayscriber.Config;

namespace Wayscriber.Services.Persistence;

/// <summary>The files a saved session has beside its catalogue entry; <see cref="Bytes"/> counts the root, its backup and its images.</summary>
public sealed record SessionArtifacts( bool Primary, bool Backup, bool Damaged, bool Images, long Bytes )
{
    public bool Any => Primary || Backup || Damaged || Images;
}

/// <summary>A recent session as Settings lists it.</summary>
public sealed record SavedSessionItem( CatalogueEntry Entry, SessionArtifacts Artifacts );

public enum SessionLibraryError
{
    /// <summary>The entry left the catalogue after the list was read.</summary>
    NotInCatalogue,

    /// <summary>A running Wayscriber holds the session, or the destination.</summary>
    InUse,

    InvalidName,

    /// <summary>The destination is empty, the source itself, or in a folder that does not exist.</summary>
    InvalidTarget,

    DestinationExists,

    /// <summary>The session has no saved file to copy or move.</summary>
    Missing,

    /// <summary>A saved root or backup is damaged or of a newer version, or an image it shows is missing or altered; nothing is changed.</summary>
    Unreadable,

    /// <summary>The written file would pass the configured file size cap or the root limit; nothing was published.</summary>
    TooLarge,

    Failed,

    CatalogueFailed
}

/// <summary>An action's outcome: the refreshed list, an error, and for duplicates, moves and clears the path it produced.</summary>
public sealed record SessionLibraryResult( ImmutableArray<SavedSessionItem> Items, SessionLibraryError? Error = null, string? Path = null )
{
    public bool Success => Error is null;

    /// <summary>The files changed, but a later step did not finish: catalogue bookkeeping or removing the original's files.</summary>
    public bool Partial { get; init; }

    /// <summary>A clear found no saved files to move aside.</summary>
    public bool NothingSaved { get; init; }

    /// <summary>A published destination whose durability is unknown, shown without adding it to the recent list.</summary>
    public SavedSessionItem? UnconfirmedPublication { get; init; }
}

/// <summary>
/// The recent-session catalogue as Settings manages it, matching Wayscriber's session page: rename and forget change only catalogue
/// metadata; duplicate, move and clear change files, each only while no running Wayscriber holds the session or its destination, and
/// clear keeps a recovery copy as the command line's <c>--clear-session</c> does. Every call is synchronous worker-side I/O.
/// </summary>
public sealed partial class SessionLibrary( string cataloguePath, TimeProvider? time = null, FileOperations? files = null )
{
    private readonly SessionCatalogue _catalogue = new( cataloguePath, files );

    private readonly TimeProvider _time = time ?? TimeProvider.System;

    private readonly FileOperations _files = files ?? FileOperations.Durable;

    public SessionLibraryResult Load( )
    {
        var loaded = _catalogue.Load( );

        return new( Items( loaded ), loaded.Success ? null : SessionLibraryError.CatalogueFailed );
    }

    /// <summary>Changes only the catalogue's display name; the file and its session are untouched.</summary>
    public SessionLibraryResult Rename( string path, string name )
    {
        var trimmed = name.Trim( );
        if ( !SessionNames.IsValid( trimmed ) )
        {
            return Refuse( SessionLibraryError.InvalidName );
        }

        if ( Find( path ) is null )
        {
            return Refuse( SessionLibraryError.NotInCatalogue );
        }

        return Done( _catalogue.RenameDisplayName( path, trimmed ) );
    }

    /// <summary>Removes only the catalogue entry; no file is touched.</summary>
    public SessionLibraryResult Forget( string path ) => Done( _catalogue.Remove( path ) );

    /// <summary>A sibling path for a duplicate or move, with <paramref name="word"/> after the name.</summary>
    public static string SiblingTarget( string path, string word )
    {
        var stem = System.IO.Path.GetFileNameWithoutExtension( path );
        var maximumStemLength = SessionNames.MaximumLength - LocalNames.Space.Length - word.Length;
        if ( stem.Length > maximumStemLength )
        {
            var length = maximumStemLength;
            if ( char.IsHighSurrogate( stem[length - 1] ) )
            {
                length--;
            }

            stem = stem[..length].TrimEnd( );
        }

        return System.IO.Path.Combine( System.IO.Path.GetDirectoryName( path )!, stem + LocalNames.Space + word + ConfigTokens.PathNames.SessionExtension );
    }

    /// <summary>
    /// The full path a typed destination names: its variables and a leading <c>~</c> expand first, then a path still relative is beside the
    /// source, and a name without an extension gets <c>.wayscriber</c>. Null when nothing usable was typed.
    /// </summary>
    public static string? ResolveTarget( string source, string target )
    {
        var trimmed = target.Trim( );
        if ( trimmed.Length == 0 || trimmed.EndsWith( System.IO.Path.DirectorySeparatorChar ) )
        {
            return null;
        }

        var full = System.IO.Path.GetFullPath( BesideSource( source, ConfigPaths.ExpandText( trimmed ) ) );
        if ( !System.IO.Path.HasExtension( full ) )
        {
            full += ConfigTokens.PathNames.SessionExtension;
        }

        return full;
    }

    /// <summary>An expanded destination that names no folder of its own is placed in the source's folder.</summary>
    private static string BesideSource( string source, string expanded ) =>
        System.IO.Path.IsPathRooted( expanded ) ? expanded : System.IO.Path.Combine( System.IO.Path.GetDirectoryName( source )!, expanded );

    private CatalogueEntry? Find( string path ) => _catalogue
        .Load( )
        .Entries.Select( item => item.Entry )
        .FirstOrDefault( entry => entry.Path == path );

    private SessionLibraryResult Done( CatalogueResult result ) => result.Success ? new( Items( result ) ) : Refuse( SessionLibraryError.CatalogueFailed );

    private SessionLibraryResult Refuse( SessionLibraryError error, string? path = null ) => Load( ) with { Error = error, Path = path };

    private static ImmutableArray<SavedSessionItem> Items( CatalogueResult result ) =>
    [
        .. result.Entries.Select( item => new SavedSessionItem( item.Entry, Inspect( item.Entry.Path ) ) )
    ];

    /// <summary>What lies beside a session file, read without locks or changes; an unreadable folder counts as holding nothing.</summary>
    internal static SessionArtifacts Inspect( string path )
    {
        try
        {
            var files = new SessionFiles( path );
            var primary = NativeFiles.IsRegularFile( path );
            var backup = NativeFiles.IsRegularFile( files.Backup );
            var damaged = Directory.Exists( files.Directory ) &&
                          Directory
                              .EnumerateFiles( files.Directory, files.DamagedPattern )
                              .Any( );

            using var store = new SessionStore( path, policy: SessionStorePolicy.Default );
            var images = store.Files.AssetFolder( store.SavedAssetsDir( ) ?? store.DefaultAssetsDir );
            var folder = Directory.Exists( images );
            var bytes = Length( path, primary ) + Length( files.Backup, backup ) + FolderBytes( images, folder );

            return new( primary, backup, damaged, folder && HoldsImages( images ), bytes );
        }
        catch ( ArgumentException )
        {
            // A path that cannot name a file is unavailable.
            return new( false, false, false, false, 0 );
        }
        catch ( Exception error ) when ( error is IOException or UnauthorizedAccessException )
        {
            return new( false, false, false, false, 0 );
        }
    }

    /// <summary>Whether an image folder holds an image, not just the ownership marker every session's folder has.</summary>
    private static bool HoldsImages( string folder ) => Directory
        .EnumerateFiles( folder )
        .Any( file => !SessionFiles.IsOwnerMarker( System.IO.Path.GetFileName( file ) ) );

    private static long Length( string path, bool exists ) => exists ? new FileInfo( path ).Length : 0;

    private static long FolderBytes( string folder, bool exists ) => exists
        ? Directory
            .EnumerateFiles( folder )
            .Where( NativeFiles.IsRegularFile )
            .Sum( file => new FileInfo( file ).Length )
        : 0;
}

file static class LocalNames
{
    internal const string Space = " ";
}
