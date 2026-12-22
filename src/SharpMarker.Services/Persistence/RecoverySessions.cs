using System.Collections.Immutable;
using System.Text;
using System.Text.Json;
using SharpMarker.Config;
using SharpMarker.Config.Storage;
using SharpMarker.Services.Wire;
using ConfigTokens = global::SharpMarker.Config;

namespace SharpMarker.Services.Persistence;

/// <summary>A partial observation may offer known copies, but cannot establish that previously known copies disappeared.</summary>
public sealed record RecoveryObservation( ImmutableArray<CatalogueEntry> Entries, bool Complete );

/// <summary>Header-only discovery. Full session and asset validation remains the normal open operation.</summary>
public static class RecoverySessions
{
    public static void Acknowledge( string path )
    {
        var info = ReadHeader( path );
        FileOperations.Durable.Publish( path + LocalNames.Seen, Encoding.UTF8.GetBytes( info.Id.ToString( ConfigTokens.GuidFormats.Compact ) ) );
    }

    public static ImmutableArray<CatalogueEntry> Discover( string directory, SessionCatalogue catalogue ) => Observe( directory, catalogue ).Entries;

    public static RecoveryObservation Observe( string directory, SessionCatalogue catalogue )
    {
        var recovered = ImmutableArray.CreateBuilder<CatalogueEntry>( );
        var complete = true;
        string[] paths;
        try
        {
            paths = Directory.GetFiles( directory, "*.recovery-*.wayscriber" );
        }
        catch ( DirectoryNotFoundException )
        {
            return new( [], true );
        }
        catch ( Exception error ) when ( error is IOException or UnauthorizedAccessException )
        {
            return new( [], false );
        }

        foreach ( var path in paths.Order( StringComparer.Ordinal ) )
        {
            if ( !IsRecoveryCopy( path ) )
            {
                continue;
            }

            try
            {
                var info = ReadHeader( path );
                if ( IsSeen( path, info.Id ) )
                {
                    continue;
                }

                var entry = new CatalogueEntry( info.Id, info.Name, Path.GetFullPath( path ), info.CreatedUtc, null, File.GetLastWriteTimeUtc( path ) );
                if ( catalogue.Record( entry )
                    .Success )
                {
                    recovered.Add( entry );
                }
                else
                {
                    complete = false;
                }

                if ( recovered.Count == 20 )
                {
                    break;
                }
            }
            catch ( Exception error ) when ( error is IOException or UnauthorizedAccessException or JsonException )
            {
                // A malformed or unavailable copy must not prevent the primary session from opening.
                complete = false;
            }
        }

        return new( recovered.ToImmutable( ), complete );
    }

    /// <summary>Whether the file at <paramref name="path"/> is named as Clear and a failed final save name a recovery copy.</summary>
    internal static bool IsRecoveryCopy( string path )
    {
        var name = Path.GetFileNameWithoutExtension( path );
        var separator = name.LastIndexOf( StorageNames.Recovery, StringComparison.Ordinal );

        return separator >= 0 && Guid.TryParseExact( name[(separator + StorageNames.Recovery.Length)..], LocalNames.N, out _ );
    }

    private static bool IsSeen( string path, Guid id )
    {
        if ( !NativeFiles.Exists( path + LocalNames.Seen ) )
        {
            return false;
        }

        using var handle = NativeFiles.OpenRegular( path + LocalNames.Seen );
        Span<byte> marker = stackalloc byte[33];
        var read = NativeFiles.ReadAt( handle, marker, 0 );

        return read == 32 && Encoding.UTF8.GetString( marker[..read] ) == id.ToString( ConfigTokens.GuidFormats.Compact );
    }

    private static InfoDto ReadHeader( string path )
    {
        var info = SessionEnvelope.Read( path )?.Info;
        if ( IsNamedSession( info ) )
        {
            return info;
        }

        throw new JsonException( "Unsupported or oversized recovery header." );
    }

    private static bool IsNamedSession( [System.Diagnostics.CodeAnalysis.NotNullWhen( true )] InfoDto? info ) =>
        info is not null && info.Id != Guid.Empty && SessionNames.IsValid( info.Name );
}

file static class LocalNames
{
    internal const string N = "N";

    internal const string Seen = ".seen";
}
