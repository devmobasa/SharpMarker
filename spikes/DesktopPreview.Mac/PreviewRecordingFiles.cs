using System.Buffers.Binary;
using SharpMarker.Platform.Mac;

namespace SharpMarker.DesktopPreview;

/// <summary>Copies only complete top-level fragments for AVFoundation, which rejects a partially written final mdat. The original is never truncated.</summary>
internal sealed class PreviewRecordingFiles : IMacRecordingFiles
{
    public string? PrepareRecoveryCopy( string source, CancellationToken stop )
    {
        stop.ThrowIfCancellationRequested( );
        using var input = new FileStream( source, FileMode.Open, FileAccess.Read, FileShare.Read );
        var prefix = ReadCompletePrefix( input, stop );
        if ( prefix == input.Length )
        {
            return null;
        }

        var temporary = source + BoxNames.RecoverySuffix + Guid.NewGuid( ).ToString( BoxNames.CompactGuid ) + BoxNames.MovieSuffix;
        try
        {
            CopyPrefix( input, temporary, prefix, stop );

            return temporary;
        }
        catch
        {
            File.Delete( temporary );

            throw;
        }
    }

    public void DeleteRecoveryCopy( string path ) => File.Delete( path );

    private static long ReadCompletePrefix( FileStream input, CancellationToken stop )
    {
        Span<byte> header = stackalloc byte[BoxNames.ExtendedHeaderBytes];
        long offset = 0;
        long completeEnd = 0;
        var movie = false;
        var pendingFragment = false;
        while ( offset < input.Length )
        {
            stop.ThrowIfCancellationRequested( );
            input.Position = offset;
            var size = ReadBoxSize( input, header );
            if ( size is null )
            {
                break;
            }

            var type = BinaryPrimitives.ReadUInt32BigEndian( header[sizeof( uint )..] );
            if ( type == BoxNames.Movie )
            {
                movie = true;
            }

            if ( type == BoxNames.MovieFragment )
            {
                if ( pendingFragment )
                {
                    break;
                }

                pendingFragment = true;
            }

            if ( type == BoxNames.MediaData && pendingFragment )
            {
                // A size of zero extends to EOF, so an open writer has not established this payload's complete extent.
                if ( BinaryPrimitives.ReadUInt32BigEndian( header ) == 0 )
                {
                    break;
                }

                completeEnd = offset + size.Value;
                pendingFragment = false;
            }

            offset += size.Value;
        }

        if ( offset == input.Length && !pendingFragment )
        {
            return offset;
        }

        if ( !movie || completeEnd == 0 )
        {
            throw new IOException( "The retained recording has no complete recoverable movie fragment. Keep it or explicitly discard it." );
        }

        return completeEnd;
    }

    private static long? ReadBoxSize( FileStream input, Span<byte> header )
    {
        var remaining = input.Length - input.Position;
        if ( remaining < BoxNames.HeaderBytes )
        {
            return null;
        }

        input.ReadExactly( header[..BoxNames.HeaderBytes] );
        ulong size = BinaryPrimitives.ReadUInt32BigEndian( header );
        var minimum = BoxNames.HeaderBytes;
        if ( size == BoxNames.ExtendedSize )
        {
            if ( remaining < BoxNames.ExtendedHeaderBytes )
            {
                return null;
            }

            input.ReadExactly( header[BoxNames.HeaderBytes..BoxNames.ExtendedHeaderBytes] );
            size = BinaryPrimitives.ReadUInt64BigEndian( header[BoxNames.HeaderBytes..] );
            minimum = BoxNames.ExtendedHeaderBytes;
        }
        else if ( size == 0 )
        {
            size = checked(( ulong ) remaining);
        }

        if ( size < ( ulong ) minimum || size > ( ulong ) remaining )
        {
            return null;
        }

        return checked(( long ) size);
    }

    private static void CopyPrefix( FileStream input, string path, long length, CancellationToken stop )
    {
        input.Position = 0;
        var buffer = new byte[BoxNames.CopyChunkBytes];
        using var output = new FileStream( path, FileMode.CreateNew, FileAccess.Write, FileShare.None );
        while ( length > 0 )
        {
            stop.ThrowIfCancellationRequested( );
            var count = checked(( int ) Math.Min( length, buffer.Length ));
            input.ReadExactly( buffer.AsSpan( 0, count ) );
            output.Write( buffer, 0, count );
            length -= count;
        }

        stop.ThrowIfCancellationRequested( );
        output.Flush( flushToDisk: true );
    }

    private static class BoxNames
    {
        internal const int HeaderBytes = 8;

        internal const int ExtendedHeaderBytes = 16;

        internal const uint ExtendedSize = 1;

        internal const uint Movie = 0x6d6f6f76;

        internal const uint MovieFragment = 0x6d6f6f66;

        internal const uint MediaData = 0x6d646174;

        internal const int CopyChunkBytes = 128 * 1024;

        internal const string RecoverySuffix = ".recover-";

        internal const string MovieSuffix = ".mp4";

        internal const string CompactGuid = "N";
    }
}
