using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Wayscriber.Foundation;

namespace Wayscriber.TestSupport;

/// <summary>Unlike Directory.CreateDirectory, mkdir reports whether this caller won a directory-name race.</summary>
[SupportedOSPlatform( OsPlatformNames.Linux )]
internal static class DirectoryClaim
{
    private const int AlreadyExists = 17; // EEXIST

    internal static bool TryCreate( string path, UnixFileMode mode )
    {
        if ( Mkdir( path, ( uint ) mode ) == 0 )
        {
            return true;
        }

        var error = Marshal.GetLastPInvokeError( );
        if ( error == AlreadyExists )
        {
            return false;
        }

        throw new IOException( "Cannot claim the competing directory.", error );
    }

    [DllImport( "libc", EntryPoint = "mkdir", SetLastError = true )]
    private static extern int Mkdir( [MarshalAs( UnmanagedType.LPUTF8Str )] string path, uint mode );
}
