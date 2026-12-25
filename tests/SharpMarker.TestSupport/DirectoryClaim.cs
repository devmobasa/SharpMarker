using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using SharpMarker.Foundation;

namespace SharpMarker.TestSupport;

/// <summary>Unlike Directory.CreateDirectory, mkdir reports whether this caller won a directory-name race.</summary>
[SupportedOSPlatform( OsPlatformNames.Linux )]
internal static partial class DirectoryClaim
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

    [LibraryImport( "libc", EntryPoint = "mkdir", StringMarshalling = StringMarshalling.Utf8, SetLastError = true )]
    private static partial int Mkdir( string path, uint mode );
}
