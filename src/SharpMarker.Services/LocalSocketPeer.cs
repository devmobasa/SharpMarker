using System.Buffers.Binary;
using System.Net.Sockets;
using SharpMarker.Config.Native;

namespace SharpMarker.Services;

/// <summary>Kernel credentials authenticate both ends even when a symlinked profile cannot be made private.</summary>
internal static class LocalSocketPeer
{
    private const int SocketLevel = 1; // SOL_SOCKET

    private const int PeerCredentialsOption = 17; // SO_PEERCRED

    private const int PeerCredentialsBytes = 3 * sizeof( int );

    private const int UserIdOffset = sizeof( int );

    internal static bool SameUser( Socket socket )
    {
        if ( !OperatingSystem.IsLinux( ) )
        {
            throw new PlatformNotSupportedException( "The activation endpoint requires Linux." );
        }

        if ( !socket.Connected )
        {
            return false;
        }

        // Linux SO_PEERCRED: pid_t, uid_t, gid_t are three 32-bit fields on supported architectures.
        Span<byte> credentials = stackalloc byte[PeerCredentialsBytes];
        try
        {
            var length = socket.GetRawSocketOption( SocketLevel, PeerCredentialsOption, credentials );
            if ( length != PeerCredentialsBytes )
            {
                throw new IOException( "Cannot authenticate the activation endpoint." );
            }
        }
        catch ( SocketException error )
        {
            throw new IOException( "Cannot authenticate the activation endpoint.", error.ErrorCode );
        }

        var peerUserId = BinaryPrimitives.ReadUInt32LittleEndian( credentials[UserIdOffset..] );

        return peerUserId == NativeSystem.EffectiveUserId( );
    }
}
