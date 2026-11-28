using SharpMarker.Config.Storage;

namespace SharpMarker.Services.Portals;

/// <summary>Resolve a chosen local link, admit a regular descriptor, and refuse changes or oversized reads.</summary>
internal static class BoundedRegularFiles
{
    internal static byte[] Read( string path, int maximum, CancellationToken stop )
    {
        var resolved = NativeFiles.ResolvePath( path );
        using var handle = NativeFiles.OpenRegular( resolved );
        var identity = NativeFiles.Identity( handle ) ?? throw new IOException( "Not a regular file" );
        if ( identity.Size > ( ulong ) maximum )
        {
            throw new IOException( "The image exceeds its encoded byte limit" );
        }

        var bytes = new byte[( int ) identity.Size];
        var offset = 0;
        while ( offset < bytes.Length )
        {
            stop.ThrowIfCancellationRequested( );
            var count = RandomAccess.Read( handle, bytes.AsSpan( offset, Math.Min( 1024 * 1024, bytes.Length - offset ) ), offset );
            if ( count == 0 )
            {
                throw new IOException( "The image changed while it was read" );
            }

            offset += count;
        }

        Span<byte> extra = stackalloc byte[1];
        if ( RandomAccess.Read( handle, extra, bytes.Length ) != 0 || NativeFiles.Identity( handle ) != identity )
        {
            throw new IOException( "The image changed while it was read" );
        }

        return bytes;
    }
}
