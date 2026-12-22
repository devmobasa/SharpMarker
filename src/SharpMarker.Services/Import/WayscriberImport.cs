using System.Collections.Immutable;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using SharpMarker.Config;
using SharpMarker.Config.Storage;
using SharpMarker.Domain;
using SharpMarker.Services.Persistence;

namespace SharpMarker.Services.Import;

public sealed record WayscriberImportResult( ImmutableArray<ImportEntry> Entries, int ImportedSessions, int ImportedShapes );

public static class WayscriberImport
{
    private const string ImportedPrefix = "Wayscriber-";

    private const string SessionExtension = ".wayscriber";

    private const int DigestCharacters = 24;

    private const int CopyBufferBytes = 64 * 1024;

    public static WayscriberImportResult Run( AppPaths destination, string configFile, IEnumerable<string> sessionDirectories, bool dryRun )
    {
        var directories = sessionDirectories.Select( Path.GetFullPath ).Distinct( StringComparer.Ordinal ).ToArray( );
        var entries = ImmutableArray.CreateBuilder<ImportEntry>( );
        RefuseSourceDestinationOverlap( destination, configFile, directories );
        ImportConfig( destination, configFile, dryRun, entries );
        var sessions = 0;
        var shapes = 0;
        foreach ( var path in WayscriberSources.Sessions( directories, entries ) )
        {
            try
            {
                var bytes = Read( path, StorageLimits.SessionRootBytes );
                var target = Destination( destination, path, bytes );
                if ( File.Exists( target ) )
                {
                    entries.Add( new( path, target, ImportDisposition.Existing ) { Area = ImportArea.Sessions } );

                    continue;
                }

                var work = WayscriberSession.Read( Expand( bytes ), Path.GetFileNameWithoutExtension( target ) );
                entries.AddRange( work.Entries.Select( entry => entry with { Source = path + ":" + entry.Source, Area = ImportArea.Sessions } ) );
                if ( !dryRun && Publish( destination, target, path, work ) is { } unwritten )
                {
                    entries.Add( DestinationFailure( path, unwritten, ImportArea.Sessions ) );

                    continue;
                }

                entries.Add( new( path, target, ImportDisposition.Mapped ) { Area = ImportArea.Sessions, Shapes = work.Shapes } );
                sessions++;
                shapes += work.Shapes;
            }
            catch ( Exception error ) when ( IsSourceFailure( error ) )
            {
                entries.Add( Failure( path, error, ImportArea.Sessions ) );
            }
        }

        return new( entries.ToImmutable( ), sessions, shapes );
    }

    private static void ImportConfig( AppPaths destination, string path, bool dryRun, ImmutableArray<ImportEntry>.Builder entries )
    {
        try
        {
            if ( IsMissing( path ) )
            {
                entries.Add( new( path, null, ImportDisposition.Skipped ) );

                return;
            }

            var text = Encoding.UTF8.GetString( Read( path, StorageLimits.ConfigBytes ) );
            var store = new ConfigurationStore( destination );
            var current = store.Load( );
            var imported = WayscriberSettings.Read( text, current.Config );
            entries.AddRange( imported.Entries );
            if ( dryRun || ConfigurationStore.Format( current.Config ) == ConfigurationStore.Format( imported.Config ) )
            {
                return;
            }

            if ( current.HasFileError || !store.Save( imported.Config, current.Version ).Success )
            {
                entries.Add( DestinationFailure( path, destination.Config, ImportArea.Settings ) );
            }
        }
        catch ( Exception error ) when ( IsSourceFailure( error ) )
        {
            entries.Add( Failure( path, error, ImportArea.Settings ) );
        }
    }

    /// <returns>The file that could not be written, the session or the recent list, or null when both were.</returns>
    private static string? Publish( AppPaths paths, string target, string source, ImportedWork work )
    {
        try
        {
            Directory.CreateDirectory( paths.SessionsDirectory );
            var catalogue = new SessionCatalogue( paths.Catalogue );
            // A new copy preserves converted work under the storage defaults; its later saves follow the opened profile's policy.
            var operations = new SessionOperations( catalogue: catalogue, policy: SessionStorePolicy.Default );
            var saved = operations.Create( target, initial: work.Session, newAssets: work.Images, label: Label( source ) );
            using var owned = saved.Active?.Value;
            if ( !saved.Success )
            {
                return target;
            }

            return saved.CatalogueDeferred ? paths.Catalogue : null;
        }
        catch ( Exception error ) when ( error is IOException or UnauthorizedAccessException )
        {
            return target;
        }
    }

    /// <summary>The name an imported session carries, in its own file as in the recent list, since its file is named by hashes.</summary>
    private static string Label( string source )
    {
        var label = $"Wayscriber: {Path.GetFileNameWithoutExtension( source )}";
        var printable = label
            .Where( character => !char.IsControl( character ) )
            .ToArray( );

        return DocumentNames.Prefix( new string( printable ), SessionNames.MaximumLength );
    }

    private static string Destination( AppPaths paths, string source, byte[] bytes )
    {
        var sourceHash = Convert.ToHexStringLower( SHA256.HashData( Encoding.UTF8.GetBytes( Path.GetFullPath( source ) ) ) );
        var contentHash = Convert.ToHexStringLower( SHA256.HashData( bytes ) );
        var name = ImportedPrefix + sourceHash[..DigestCharacters] + "-" + contentHash[..DigestCharacters] + SessionExtension;

        return Path.Combine( paths.SessionsDirectory, name );
    }

    internal static byte[] Read( string path, long limit )
    {
        if ( NativeFiles.ResolvePath( path ) != Path.GetFullPath( path ) )
        {
            throw new IOException( );
        }

        using var handle = NativeFiles.OpenRegular( path );
        if ( NativeFiles.ResolvePath( path ) != Path.GetFullPath( path ) )
        {
            throw new IOException( );
        }

        using var stream = new FileStream( handle, FileAccess.Read );

        return Bounded( stream, limit );
    }

    private static byte[] Expand( byte[] bytes )
    {
        if ( bytes.Length < 2 || bytes[0] != 0x1f || bytes[1] != 0x8b )
        {
            return bytes;
        }

        using var input = new MemoryStream( bytes );
        using var gzip = new GZipStream( input, CompressionMode.Decompress );

        return Bounded( gzip, StorageLimits.SessionRootBytes );
    }

    private static byte[] Bounded( Stream source, long limit )
    {
        using var output = new MemoryStream( );
        var buffer = new byte[CopyBufferBytes];
        int count;
        while ( (count = source.Read( buffer )) != 0 )
        {
            if ( output.Length + count > limit )
            {
                throw new InvalidDataException( );
            }

            output.Write( buffer, 0, count );
        }

        return output.ToArray( );
    }

    /// <summary>
    /// This app's folders may share Wayscriber's: its config.json lies beside config.toml and its sessions folder inside Wayscriber's data
    /// folder. A destination is still refused when it is reached through a link, is the source config, holds or is a source folder, or lies
    /// directly in a source folder under a name the import reads there. The recent-session list has a name of its own, never sessions.json.
    /// </summary>
    private static void RefuseSourceDestinationOverlap( AppPaths destination, string config, IReadOnlyList<string> sources )
    {
        foreach ( var path in new[] { destination.Config, destination.SessionsDirectory, destination.Catalogue } )
        {
            var full = Path.GetFullPath( path );
            var resolved = NativeFiles.ResolvePath( path );
            if ( resolved != full )
            {
                throw new ImportDestinationException( full, resolved, isLink: true );
            }

            if ( OverlappedSource( full, config, sources, shared: path == destination.SessionsDirectory ) is { } source )
            {
                throw new ImportDestinationException( full, source, isLink: false );
            }
        }
    }

    /// <param name="shared">
    /// The sessions folder may be a source folder itself: Wayscriber 0.9 can keep its sessions where this app saves. The import only adds new
    /// `.wayscriber` copies there, under names it never reads, and never replaces an existing one.
    /// </param>
    private static string? OverlappedSource( string full, string config, IReadOnlyList<string> sources, bool shared )
    {
        if ( full == Path.GetFullPath( config ) )
        {
            return config;
        }

        return sources.FirstOrDefault( source => HasOverlap( full, source ) && !(shared && full == source.TrimEnd( Path.DirectorySeparatorChar )) );
    }

    private static bool HasOverlap( string destination, string source ) =>
        IsSameOrBelow( source, destination ) || IsReadInSource( destination, source );

    private static bool IsReadInSource( string destination, string source ) =>
        Path.GetDirectoryName( destination ) == source.TrimEnd( Path.DirectorySeparatorChar ) && WayscriberSources.IsReadInFolder( destination );

    private static bool IsSameOrBelow( string path, string directory )
    {
        var root = directory.TrimEnd( Path.DirectorySeparatorChar );

        return path == root || path.StartsWith( root + Path.DirectorySeparatorChar, StringComparison.Ordinal );
    }

    internal static bool IsSourceFailure( Exception error ) => error is IOException or InvalidDataException or UnauthorizedAccessException or JsonException or
        FormatException or ArgumentException or InvalidOperationException or KeyNotFoundException or OverflowException;

    internal static ImportEntry Failure( string path, Exception error, ImportArea area ) => new( path, null, ImportDisposition.Invalid )
    {
        Area = area,
        Problem = error is IOException or UnauthorizedAccessException ? ImportProblem.FileAccess : ImportProblem.InvalidData
    };

    private static ImportEntry DestinationFailure( string source, string target, ImportArea area ) => new( source, target, ImportDisposition.Invalid )
    {
        Area = area,
        Problem = ImportProblem.Destination
    };

    internal static bool IsMissing( string path )
    {
        try
        {
            File.GetAttributes( path );

            return false;
        }
        catch ( Exception error ) when ( error is FileNotFoundException or DirectoryNotFoundException )
        {
            return true;
        }
    }
}
