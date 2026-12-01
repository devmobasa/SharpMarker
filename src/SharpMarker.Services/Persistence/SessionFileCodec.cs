using System.IO.Compression;
using Microsoft.Win32.SafeHandles;
using SharpMarker.Config;
using SharpMarker.Config.Storage;

namespace SharpMarker.Services.Persistence;

/// <summary>
/// A session file's bytes on disk: the JSON root, or that root gzip-compressed. Readers recognise either by its first two bytes, whatever
/// compression is configured, and a compressed root that expands past the root limit is refused before it is decoded.
/// </summary>
public static class SessionFileCodec
{
    private const byte GzipFirstByte = 0x1f;

    private const byte GzipSecondByte = 0x8b;

    private const int ReadChunkBytes = 64 * 1024;

    public static bool IsCompressed( ReadOnlySpan<byte> stored ) => stored.Length >= 2 && stored[0] == GzipFirstByte && stored[1] == GzipSecondByte;

    /// <summary>The bytes a save writes for <paramref name="root"/> under <paramref name="policy"/>.</summary>
    public static byte[] Pack( byte[] root, SessionStorePolicy policy )
    {
        if ( !Compresses( root.LongLength, policy ) )
        {
            return root;
        }

        using var buffer = new MemoryStream( );
        using ( var gzip = new GZipStream( buffer, CompressionLevel.Optimal, leaveOpen: true ) )
        {
            gzip.Write( root );
        }

        return buffer.ToArray( );
    }

    /// <summary>
    /// The JSON root <paramref name="stored"/> holds. A damaged stream throws <see cref="InvalidDataException"/>, and one that expands past
    /// the root limit <see cref="FileTooLargeException"/>.
    /// </summary>
    public static byte[] Unpack( byte[] stored, string path )
    {
        if ( !IsCompressed( stored ) )
        {
            return stored;
        }

        using var gzip = new GZipStream( new MemoryStream( stored, writable: false ), CompressionMode.Decompress );

        return ReadBounded( gzip, StorageLimits.SessionRootBytes, path, refuseOverflow: true );
    }

    /// <summary>At most <paramref name="limit"/> bytes from the start of the JSON root a file holds, for header-only readers.</summary>
    public static byte[] ReadPrefix( SafeFileHandle handle, int limit, string path )
    {
        var start = new byte[2];
        var read = NativeFiles.ReadAt( handle, start, 0 );
        if ( !IsCompressed( start.AsSpan( 0, read ) ) )
        {
            return ReadRaw( handle, limit );
        }

        // On Windows a synchronous handle's offset moves with every read, the one at an offset above too, and a stream starts where it stands.
        using var file = new FileStream( handle, FileAccess.Read );
        file.Position = 0;
        using var gzip = new GZipStream( file, CompressionMode.Decompress );

        return ReadBounded( gzip, limit, path, refuseOverflow: false );
    }

    private static bool Compresses( long length, SessionStorePolicy policy ) => policy.Compression switch
    {
        SessionCompression.On => true,
        SessionCompression.Auto => length > policy.CompressionThresholdBytes,
        _ => false
    };

    private static byte[] ReadRaw( SafeFileHandle handle, int limit )
    {
        var bytes = new byte[limit];
        var count = 0;
        while ( count < bytes.Length )
        {
            var read = NativeFiles.ReadAt( handle, bytes.AsSpan( count ), count );
            if ( read == 0 )
            {
                break;
            }

            count += read;
        }

        return bytes[..count];
    }

    private static byte[] ReadBounded( Stream source, long limit, string path, bool refuseOverflow )
    {
        using var expanded = new MemoryStream( );
        var chunk = new byte[ReadChunkBytes];
        while ( expanded.Length < limit )
        {
            var wanted = ( int ) Math.Min( chunk.Length, limit - expanded.Length );
            var read = source.Read( chunk, 0, wanted );
            if ( read == 0 )
            {
                return expanded.ToArray( );
            }

            expanded.Write( chunk, 0, read );
        }

        if ( refuseOverflow && source.Read( chunk, 0, 1 ) > 0 )
        {
            throw new FileTooLargeException( path, limit );
        }

        return expanded.ToArray( );
    }
}
