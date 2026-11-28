using System.Net.Sockets;
using System.Runtime.InteropServices;
using SharpMarker.Config;
using ConfigTokens = global::SharpMarker.Config;

namespace SharpMarker.Services;

/// <summary>Kernel credentials authenticate both ends even when a symlinked profile cannot be made private.</summary>
internal static partial class LocalSocketPeer
{
    internal static unsafe bool SameUser( Socket socket )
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
        int* credentials = stackalloc int[3];
        uint length = 3 * sizeof( int );
        if ( PeerCredentials( ( int ) socket.Handle, 1, 17, credentials, &length ) != 0 || length != 3 * sizeof( int ) )
        {
            throw new IOException( "Cannot authenticate the activation endpoint.", Marshal.GetLastPInvokeError( ) );
        }

        return ( uint ) credentials[1] == EffectiveUserId( );
    }

    [LibraryImport( ConfigTokens.NativeNames.Libc, EntryPoint = LocalNames.Getsockopt, SetLastError = true )]
    private static unsafe partial int PeerCredentials( int descriptor, int level, int option, int* credentials, uint* length );

    [LibraryImport( ConfigTokens.NativeNames.Libc, EntryPoint = ConfigTokens.NativeNames.Geteuid )]
    private static partial uint EffectiveUserId( );
}

file static class LocalNames
{
    internal const string Getsockopt = "getsockopt";
}
