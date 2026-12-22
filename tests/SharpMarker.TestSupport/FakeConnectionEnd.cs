using System.Net.Sockets;
using static SharpMarker.TestSupport.FakeWaylandCompositor;

namespace SharpMarker.TestSupport;

/// <summary>How a compositor ends a client's connection: a <c>wl_display.error</c> event, then the closed socket.</summary>
internal static class FakeConnectionEnd
{
    private const uint DisplayId = 1;

    private const ushort ErrorEvent = 0;

    /// <summary>Reports <paramref name="code"/> on <paramref name="target"/> with the compositor's own <paramref name="text"/>, then closes.</summary>
    internal static void EndWithError( this FakeWaylandCompositor compositor, uint target, uint code, string text )
    {
        compositor.Send( DisplayId, ErrorEvent, U32( target ), U32( code ), Str( text ) );
        compositor.Dispose( );
    }

    /// <summary>The same end on a bare socket, for a client that never gets as far as a compositor that answers.</summary>
    internal static void EndWithError( this Socket peer, uint target, uint code, string text )
    {
        byte[] body = [.. U32( target ), .. U32( code ), .. Str( text )];
        var header = (( uint ) (HeaderBytes + body.Length) << 16) | ErrorEvent;

        peer.Send( [.. U32( DisplayId ), .. U32( header ), .. body] );
        ReadWhatIsLeft( peer );
        peer.Dispose( );
    }

    /// <summary>
    /// Takes no more requests and reads those that came. A socket closed over unread bytes resets the connection, and a client that
    /// writes then learns only that, not the error it was sent.
    /// </summary>
    private static void ReadWhatIsLeft( Socket peer )
    {
        peer.Shutdown( SocketShutdown.Receive );

        var unread = new byte[UnreadBytes];
        int count;
        do
        {
            count = peer.Receive( unread );
        }
        while ( count > 0 );
    }

    private const int HeaderBytes = 8;

    private const int UnreadBytes = 4096;
}
