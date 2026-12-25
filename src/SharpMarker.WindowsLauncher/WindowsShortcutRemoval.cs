using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Microsoft.Win32.SafeHandles;
using SharpMarker.Foundation;

namespace SharpMarker.WindowsLauncher;

/// <summary>Holds the shortcut against writes and replacement until the verified handle can be deleted.</summary>
[SupportedOSPlatform( OsPlatformNames.Windows )]
internal static partial class WindowsShortcutRemoval
{
    internal static SafeFileHandle? Open( string path )
    {
        var handle = CreateFile( $"{ExtendedPath}{path}", Read | Delete, ShareRead, 0, OpenExisting, OpenReparsePoint | BackupSemantics, 0 );
        if ( !handle.IsInvalid )
        {
            return handle;
        }

        var error = Marshal.GetLastPInvokeError( );
        handle.Dispose( );
        if ( error is FileNotFound or PathNotFound )
        {
            return null;
        }

        throw new IOException( "The Startup shortcut could not be opened for removal.", new Win32Exception( error ) );
    }

    internal static bool Remove( SafeFileHandle handle )
    {
        var flags = DeleteFile | PosixSemantics;
        if ( SetFileInformationByHandle( handle, DispositionInfoEx, in flags, sizeof( int ) ) )
        {
            return true;
        }

        var error = Marshal.GetLastPInvokeError( );
        if ( error is not (InvalidFunction or NotSupported or InvalidParameter) )
        {
            throw RemovalError( error );
        }

        var delete = DeleteFile;
        if ( !SetFileInformationByHandle( handle, DispositionInfo, in delete, sizeof( int ) ) )
        {
            throw RemovalError( Marshal.GetLastPInvokeError( ) );
        }

        return false;
    }

    internal static bool IsDeletePending( string path, bool justRequested = false )
    {
        using var handle = CreateFile( $"{ExtendedPath}{path}", ReadAttributes, ShareAll, 0, OpenExisting, OpenReparsePoint | BackupSemantics, 0 );
        if ( !handle.IsInvalid )
        {
            return false;
        }

        var error = Marshal.GetLastPInvokeError( );

        return error == DeletePending || justRequested && error == AccessDenied;
    }

    private static IOException RemovalError( int error ) =>
        new( "The Startup shortcut could not be removed.", new Win32Exception( error ) );

    private const string ExtendedPath = @"\\?\";

    private const uint Read = 0x80000000;

    private const uint Delete = 0x00010000;

    private const uint ReadAttributes = 0x00000080;

    private const uint ShareRead = 1;

    private const uint ShareAll = 7;

    private const uint OpenExisting = 3;

    private const uint BackupSemantics = 0x02000000;

    private const uint OpenReparsePoint = 0x00200000;

    private const int DispositionInfo = 4;

    private const int DispositionInfoEx = 21;

    private const int DeleteFile = 1;

    private const int PosixSemantics = 2;

    private const int InvalidFunction = 1;

    private const int FileNotFound = 2;

    private const int PathNotFound = 3;

    private const int AccessDenied = 5;

    private const int NotSupported = 50;

    private const int InvalidParameter = 87;

    private const int DeletePending = 303;

    [LibraryImport( "kernel32.dll", EntryPoint = "CreateFileW", StringMarshalling = StringMarshalling.Utf16, SetLastError = true )]
    private static partial SafeFileHandle CreateFile( string path, uint access, uint share, nint security, uint mode, uint flags, nint template );

    [LibraryImport( "kernel32.dll", SetLastError = true )]
    [return: MarshalAs( UnmanagedType.Bool )]
    private static partial bool SetFileInformationByHandle( SafeFileHandle handle, int informationClass, in int value, uint size );
}
