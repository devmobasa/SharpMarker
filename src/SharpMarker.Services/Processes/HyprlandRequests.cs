using System.Net.Sockets;
using System.Text;

namespace SharpMarker.Services.Processes;

/// <summary>
/// Asks the running Hyprland over its request socket, <c>.socket.sock</c> in the instance directory. Hyprland reads one request, answers
/// it and closes the connection. A request with the <c>j/</c> prefix is answered in JSON.
/// </summary>
internal static class HyprlandRequests
{
    private const int MaximumReplyBytes = 8 * 1024 * 1024;

    private const int ReceiveBufferBytes = 64 * 1024;

    /// <summary>The request socket of the Hyprland instance this process runs in; null outside Hyprland.</summary>
    internal static string? SocketPath( ) => InstanceDirectory( ) is { } directory ? Path.Combine( directory, LocalNames.RequestSocket ) : null;

    /// <summary>The directory that holds the sockets of the Hyprland instance this process runs in; null outside Hyprland.</summary>
    internal static string? InstanceDirectory( )
    {
        var signature = Environment.GetEnvironmentVariable( EnvironmentNames.HYPRLANDINSTANCESIGNATURE );
        var runtime = Environment.GetEnvironmentVariable( LocalNames.XDGRUNTIMEDIR );
        if ( string.IsNullOrEmpty( signature ) || string.IsNullOrEmpty( runtime ) )
        {
            return null;
        }

        return Path.Combine( runtime, LocalNames.Hypr, signature );
    }

    /// <summary>
    /// Hyprland's whole answer to <paramref name="request"/> from the socket at <paramref name="path"/>. The caller's token bounds the wait; a
    /// socket that fails throws a <see cref="SocketException"/> or an <see cref="IOException"/>.
    /// </summary>
    internal static async Task<string> AskAsync( string path, string request, CancellationToken stop )
    {
        using var socket = new Socket( AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified );

        await socket
            .ConnectAsync( new UnixDomainSocketEndPoint( path ), stop )
            .ConfigureAwait( false );

        await socket
            .SendAsync( Encoding.ASCII.GetBytes( request ), SocketFlags.None, stop )
            .ConfigureAwait( false );

        return await ReceiveAllAsync( socket, request, stop )
            .ConfigureAwait( false );
    }

    /// <summary>Everything Hyprland sends until it closes the connection, refusing an answer larger than any real one.</summary>
    private static async Task<string> ReceiveAllAsync( Socket socket, string request, CancellationToken stop )
    {
        using var reply = new MemoryStream( );
        var buffer = new byte[ReceiveBufferBytes];
        while ( await socket
                   .ReceiveAsync( buffer, SocketFlags.None, stop )
                   .ConfigureAwait( false ) is > 0 and var read )
        {
            if ( reply.Length + read > MaximumReplyBytes )
            {
                throw new IOException( $"Hyprland's answer to {request} is too large." );
            }

            reply.Write( buffer, 0, read );
        }

        return Encoding.UTF8.GetString( reply.GetBuffer( ), 0, ( int ) reply.Length );
    }
}

file static class LocalNames
{
    internal const string Hypr = "hypr";

    internal const string RequestSocket = ".socket.sock";

    internal const string XDGRUNTIMEDIR = "XDG_RUNTIME_DIR";
}
