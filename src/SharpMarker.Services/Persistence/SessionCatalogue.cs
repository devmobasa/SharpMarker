using System.Collections.Immutable;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharpMarker.Config;
using SharpMarker.Config.Storage;
using ConfigTokens = global::SharpMarker.Config;

namespace SharpMarker.Services.Persistence;

public sealed record CatalogueEntry(
    Guid Id,
    string DisplayName,
    string Path,
    DateTimeOffset CreatedUtc,
    DateTimeOffset? LastOpenedUtc,
    DateTimeOffset? LastSavedUtc );

public sealed record RecentSession( CatalogueEntry Entry, bool Missing );

public sealed record CatalogueRemoval( CatalogueEntry Entry, int Index )
{
    public Guid Revision { get; init; }
}

public enum CatalogueError
{
    Locked, InvalidDocument, Io, NotFound
}

public sealed record CatalogueResult( ImmutableArray<RecentSession> Entries, CatalogueError? Error = null )
{
    public CatalogueRemoval? Removed { get; init; }

    public Guid Revision { get; init; }

    public bool Changed { get; init; }

    public bool Success => Error is null;

    public bool RecoveredFromDamage { get; init; }
}

public sealed record CatalogueDto( string Kind, int SchemaVersion, ImmutableArray<CatalogueEntry> Sessions )
{
    public Guid Revision { get; init; }
}

[JsonSourceGenerationOptions( PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, RespectNullableAnnotations = true,
    RespectRequiredConstructorParameters = true, UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow, AllowDuplicateProperties = false )]
[JsonSerializable( typeof( CatalogueDto ) )]
public partial class CatalogueJson : JsonSerializerContext;

/// <summary>The recent-file list is independent of session publication and has its own lock.</summary>
public sealed class SessionCatalogue( string path, FileOperations? files = null )
{
    /// <summary>The most sessions the recent list keeps; older entries fall off when a new one is recorded.</summary>
    public const int MaximumEntries = 20;

    /// <summary>The most recovery copies the list keeps, beside the sessions, so copies found by a scan never push a session out.</summary>
    public const int MaximumRecoveries = 10;

    /// <summary>
    /// How close a save's time may be to the one the list holds and leave the list unwritten: the list shows minutes, and an autosave every
    /// few seconds would otherwise rewrite and flush it each time.
    /// </summary>
    private static readonly TimeSpan SavedTimeResolution = TimeSpan.FromMinutes( 1 );

    private readonly string _path = System.IO.Path.GetFullPath( path );

    private readonly FileOperations _files = files ?? FileOperations.Durable;

    public CatalogueResult Load( ) => Run( null );

    public CatalogueResult Record( CatalogueEntry entry ) => Run( entries =>
    {
        Validate( [entry] );
        var previous = entries.FirstOrDefault( item => item.Path == entry.Path && item.Id == entry.Id );
        var updated = entry with
        {
            DisplayName = previous?.DisplayName ?? entry.DisplayName,
            LastOpenedUtc = entry.LastOpenedUtc ?? previous?.LastOpenedUtc,
            LastSavedUtc = SavedTime( entry.LastSavedUtc, previous?.LastSavedUtc )
        };

        return entries
            .Where( item => item.Path != entry.Path )
            .Append( updated )
            .ToImmutableArray( );
    } );

    /// <summary>
    /// Adds the session file at <paramref name="file"/> when it is not listed, from its header alone; the file is only read. One whose header
    /// does not read is left out.
    /// </summary>
    public void RecordFile( string file )
    {
        if ( Load( ).Entries.Any( item => item.Entry.Path == file ) )
        {
            return;
        }

        try
        {
            if ( NativeFiles.IsRegularFile( file ) && SessionEnvelope.Read( file )?.Info is { } info )
            {
                Record( new( info.Id, info.Name, file, info.CreatedUtc, null, File.GetLastWriteTimeUtc( file ) ) );
            }
        }
        catch ( Exception error ) when ( error is IOException or UnauthorizedAccessException or JsonException )
        {
            // The file stays where it is; opening it says what is wrong with it.
        }
    }

    /// <summary>The save time to keep: the one held while a later save comes within <see cref="SavedTimeResolution"/> of it.</summary>
    private static DateTimeOffset? SavedTime( DateTimeOffset? saved, DateTimeOffset? held )
    {
        if ( saved is { } now && held is { } then && now >= then && now - then < SavedTimeResolution )
        {
            return then;
        }

        return saved ?? held;
    }

    public CatalogueResult Remove( string path )
    {
        CatalogueRemoval? removed = null;
        var result = Run( entries =>
        {
            var fullPath = System.IO.Path.GetFullPath( path );
            var index = IndexOf( entries, fullPath );
            if ( index < 0 )
            {
                return entries;
            }

            removed = new( entries[index], index );

            return entries.RemoveAt( index );
        } );

        if ( result.Success && removed is not null )
        {
            removed = removed with { Revision = result.Revision };
        }

        return result with { Removed = result.Success ? removed : null };
    }

    private static int IndexOf( ImmutableArray<CatalogueEntry> entries, string path )
    {
        for ( var index = 0; index < entries.Length; index++ )
        {
            if ( entries[index].Path == path )
            {
                return index;
            }
        }

        return -1;
    }

    /// <summary>Restores only at the removal's revision; a successful restore or a later catalogue edit consumes the receipt.</summary>
    public CatalogueResult Restore( CatalogueRemoval removed ) => Run( entries =>
    {
        if ( entries.Any( entry => entry.Path == removed.Entry.Path ) )
        {
            return entries;
        }

        return entries.Insert( Math.Clamp( removed.Index, 0, entries.Length ), removed.Entry );
    }, removed.Revision );

    /// <summary>Changes only a known file's display name, under the catalogue's publication lock.</summary>
    public CatalogueResult RenameDisplayName( string path, string name ) => Run( entries =>
    {
        var fullPath = System.IO.Path.GetFullPath( path );
        if ( !entries.Any( entry => entry.Path == fullPath ) )
        {
            throw new CatalogueEntryMissingException( );
        }

        return entries
            .Select( entry => entry.Path == fullPath ? entry with { DisplayName = name } : entry )
            .ToImmutableArray( );
    } );

    private CatalogueResult Run( Func<ImmutableArray<CatalogueEntry>, ImmutableArray<CatalogueEntry>>? edit, Guid? expectedRevision = null )
    {
        try
        {
            Directory.CreateDirectory( System.IO.Path.GetDirectoryName( _path )! );
            using var lease = NativeFiles.TryLock( _path + ConfigTokens.PathNames.Lock );
            if ( lease is null )
            {
                return new( [], CatalogueError.Locked );
            }

            var recovered = false;
            var revision = Guid.Empty;
            var changed = false;
            ImmutableArray<CatalogueEntry> entries;
            try
            {
                var document = Read( );
                entries = document.Sessions;
                revision = document.Revision;
            }
            catch ( Exception error ) when ( error is JsonException or FileTooLargeException )
            {
                // A damaged or oversized list is set aside whole, so its bytes remain, and the list restarts empty.
                if ( NativeFiles.IsRegularFile( _path ) )
                {
                    _files.Move( _path, _path +
                                        StorageNames.Damaged +
                                        Guid
                                            .NewGuid( )
                                            .ToString( ConfigTokens.GuidFormats.Compact ), false );

                    _files.FlushDirectory( System.IO.Path.GetDirectoryName( _path )! );
                }

                entries = [];
                recovered = true;
            }

            if ( edit is not null && IsCurrentRevision( expectedRevision, revision ) )
            {
                var read = entries;
                entries = edit( entries );
                Validate( entries );
                entries = KeepMostRecent( entries );

                changed = !read.SequenceEqual( entries );
                revision = PublishChanged( read, entries, revision );
            }

            return new( entries
                .OrderByDescending( RecentTime )
                .Select( entry => new RecentSession( entry, IsMissing( entry.Path ) ) )
                .ToImmutableArray( ) )
            { RecoveredFromDamage = recovered, Revision = revision, Changed = changed };
        }
        catch ( CatalogueEntryMissingException )
        {
            return new( [], CatalogueError.NotFound );
        }
        catch ( CatalogueSchemaException )
        {
            return new( [], CatalogueError.InvalidDocument );
        }
        catch ( Exception error ) when ( error is JsonException or ArgumentException or InvalidOperationException )
        {
            return new( [], CatalogueError.InvalidDocument );
        }
        catch ( Exception error ) when ( error is IOException or UnauthorizedAccessException )
        {
            return new( [], CatalogueError.Io );
        }
    }

    /// <summary>The newest sessions and the newest recovery copies, each within its own limit, in one order.</summary>
    private static ImmutableArray<CatalogueEntry> KeepMostRecent( ImmutableArray<CatalogueEntry> entries )
    {
        var kept = ImmutableArray.CreateBuilder<CatalogueEntry>( );
        var sessions = 0;
        var recoveries = 0;
        foreach ( var entry in entries.OrderByDescending( RecentTime ) )
        {
            var fits = RecoverySessions.IsRecoveryCopy( entry.Path ) ? recoveries++ < MaximumRecoveries : sessions++ < MaximumEntries;
            if ( fits )
            {
                kept.Add( entry );
            }
        }

        return kept.ToImmutable( );
    }

    private static bool IsCurrentRevision( Guid? expected, Guid current ) => expected is null || expected != Guid.Empty && expected == current;

    /// <summary>An actual publication receives a new identity, so removing an identical entry twice cannot revive an old receipt.</summary>
    private Guid PublishChanged( ImmutableArray<CatalogueEntry> read, ImmutableArray<CatalogueEntry> entries, Guid revision )
    {
        if ( NativeFiles.Exists( _path ) && read.SequenceEqual( entries ) )
        {
            return revision;
        }

        var next = Guid.CreateVersion7( );
        var document = new CatalogueDto( LocalNames.WayscriberCatalogue, LocalNames.CurrentSchemaVersion, entries ) { Revision = next };
        _files.Publish( _path, JsonSerializer.SerializeToUtf8Bytes( document, CatalogueJson.Default.CatalogueDto ) );

        return next;
    }

    /// <summary>An entry whose root is absent, or cannot be checked, stays listed as missing.</summary>
    private static bool IsMissing( string path )
    {
        try
        {
            return !NativeFiles.IsRegularFile( path );
        }
        catch ( Exception error ) when ( error is ArgumentException or IOException or UnauthorizedAccessException )
        {
            return true;
        }
    }

    private CatalogueDto Read( )
    {
        if ( !NativeFiles.Exists( _path ) )
        {
            return new( LocalNames.WayscriberCatalogue, LocalNames.CurrentSchemaVersion, [] );
        }

        var bytes = NativeFiles.ReadRegular( _path, StorageLimits.JournalBytes );
        using var header = JsonDocument.Parse( bytes );
        if ( header.RootElement.ValueKind == JsonValueKind.Object &&
             (header.RootElement.TryGetProperty( LocalNames.Kind, out var kind ) &&
              kind.ValueKind == JsonValueKind.String &&
              kind.GetString( ) != LocalNames.WayscriberCatalogue ||
              header.RootElement.TryGetProperty( LocalNames.SchemaVersion, out var version ) &&
              (version.ValueKind != JsonValueKind.Number || !version.TryGetInt32( out var number ) || number is not 2)) )
        {
            throw new CatalogueSchemaException( );
        }

        var dto = JsonSerializer.Deserialize( bytes, CatalogueJson.Default.CatalogueDto );
        if ( dto is null or { Kind: not LocalNames.WayscriberCatalogue } or { SchemaVersion: not 2 } )
        {
            throw new JsonException( "Unsupported catalogue." );
        }

        Validate( dto.Sessions );
        if ( dto.Sessions.Length > MaximumEntries + MaximumRecoveries )
        {
            throw new JsonException( "Too many recent sessions." );
        }

        return dto;
    }

    private static DateTimeOffset RecentTime( CatalogueEntry entry ) =>
        (entry.LastOpenedUtc ?? entry.CreatedUtc) > (entry.LastSavedUtc ?? entry.CreatedUtc)
            ? entry.LastOpenedUtc ?? entry.CreatedUtc
            : entry.LastSavedUtc ?? entry.CreatedUtc;

    private static void Validate( ImmutableArray<CatalogueEntry> entries )
    {
        if ( entries.IsDefault )
        {
            throw new JsonException( "Missing sessions." );
        }

        var paths = new HashSet<string>( StringComparer.Ordinal );
        foreach ( var entry in entries )
        {
            if ( entry is null ||
                 entry.Id == Guid.Empty ||
                 !SessionNames.IsValid( entry.DisplayName ) ||
                 !System.IO.Path.IsPathFullyQualified( entry.Path ) ||
                 entry.Path != System.IO.Path.GetFullPath( entry.Path ) ||
                 !paths.Add( entry.Path ) )
            {
                throw new JsonException( "Invalid catalogue entry." );
            }
        }
    }
}

internal sealed class CatalogueSchemaException : Exception;

file static class LocalNames
{
    internal const int CurrentSchemaVersion = 2;

    internal const string Kind = "kind";

    internal const string SchemaVersion = "schemaVersion";

    internal const string WayscriberCatalogue = "wayscriber.catalogue";
}

file sealed class CatalogueEntryMissingException : Exception;
