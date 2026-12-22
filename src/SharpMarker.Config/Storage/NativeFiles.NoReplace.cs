using System.ComponentModel;
using System.Runtime.InteropServices;

namespace SharpMarker.Config.Storage;

public static partial class NativeFiles
{
    private const uint RenameExclusive = 4; // RENAME_EXCL on macOS

    private const int NotPermitted = 1; // EPERM

    private const int CrossDevice = 18; // EXDEV, on Linux and macOS alike

    /// <summary>
    /// Moves the staged file <paramref name="source"/> to <paramref name="destination"/>, a name beside it that must still be free, in one step
    /// that never replaces what is there: renameat2 with RENAME_NOREPLACE on Linux, renamex_np with RENAME_EXCL on macOS. A filesystem without
    /// that rename, such as some FUSE or network mounts, gets a hard link and then the staged name's removal, and the link fails on a taken
    /// name too; one without hard links either is refused rather than renamed over. <paramref name="beforeMove"/> runs just before the rename.
    /// </summary>
    /// <exception cref="IOException">The name is taken, the filesystem has no move that cannot replace, or the move failed.</exception>
    internal static void MoveFileNoReplace( string source, string destination, Action? beforeMove = null ) =>
        MoveFileNoReplace( source, destination, ( from, to ) =>
        {
            beforeMove?.Invoke( );

            return RenameExclusively( from, to );
        }, LinkExclusively, RemoveName );

    /// <summary>Each step returns an errno, or 0, so no thread-local last error has to survive an injected step.</summary>
    internal static void MoveFileNoReplace( string source, string destination, Func<string, string, int> rename, Func<string, string, int> link,
        Func<string, int> unlink )
    {
        var error = rename( source, destination );
        if ( error == 0 )
        {
            return;
        }

        if ( !IsUnsupportedMove( error ) )
        {
            throw MoveError( destination, error );
        }

        error = link( source, destination );
        if ( error != 0 )
        {
            throw error == NotPermitted || IsUnsupportedMove( error ) ? new IOException( $"{destination} was not saved: its filesystem offers neither " +
                                                                                         "a rename nor a hard link that cannot replace another file.", error )
                : MoveError( destination, error );
        }

        // Once linked, the file is published under its new name and is never removed again: another writer may hold that name by now. A
        // staged name that cannot be removed stays as a second name of the same file, which the staging cleanup removes later.
        _ = unlink( source );
    }

    /// <summary>
    /// Whether a move failed because its destination lies on another filesystem. A btrfs subvolume and a bind mount count as one, so two
    /// folders of the same disk can be apart.
    /// </summary>
    public static bool IsAcrossFilesystems( IOException error ) => !OperatingSystem.IsWindows( ) && error.HResult == CrossDevice;

    /// <summary>The platform's rename that fails with EEXIST on a taken name: 0 once moved, else its errno.</summary>
    internal static int RenameExclusively( string source, string destination )
    {
        try
        {
            var result = OperatingSystem.IsMacOS( )
                ? RenamexNp( source, destination, RenameExclusive )
                : RenameAt2( WorkingDirectoryDescriptor, source, WorkingDirectoryDescriptor, destination, RenameNoReplace );

            return result == 0 ? 0 : Marshal.GetLastPInvokeError( );
        }
        catch ( EntryPointNotFoundException )
        {
            // A C library without the call, such as glibc before 2.28; the hard link that follows never replaces either.
            return OperatingSystem.IsMacOS( ) ? DarwinErrors.NotImplemented : FunctionNotImplemented;
        }
    }

    /// <summary>A second name for <paramref name="source"/>, which link() never puts over an existing entry: 0 once linked, else its errno.</summary>
    internal static int LinkExclusively( string source, string destination ) => Link( source, destination ) == 0 ? 0 : Marshal.GetLastPInvokeError( );

    /// <summary>Removes one name of a file: 0 once removed, else its errno.</summary>
    internal static int RemoveName( string path ) => Unlink( path ) == 0 ? 0 : Marshal.GetLastPInvokeError( );

    private static bool IsUnsupportedMove( int error ) => OperatingSystem.IsMacOS( )
        ? error is InvalidArgument or DarwinErrors.NotSupported or DarwinErrors.NotImplemented or DarwinErrors.OperationNotSupported
        : IsUnsupportedRename( error );

    private static IOException MoveError( string destination, int error ) => error == DestinationExists
        ? new IOException( $"{destination} already exists, so it was not replaced.", error )
        : new IOException( $"Cannot save {destination}: {new Win32Exception( error ).Message}", error );

    [LibraryImport( NativeNames.Libc, EntryPoint = NativeNames.RenamexNp, StringMarshalling = StringMarshalling.Utf8, SetLastError = true )]
    private static partial int RenamexNp( string source, string destination, uint flags );

    /// <summary>The macOS errno values that differ from Linux's.</summary>
    private static class DarwinErrors
    {
        internal const int NotSupported = 45; // ENOTSUP

        internal const int NotImplemented = 78; // ENOSYS

        internal const int OperationNotSupported = 102; // EOPNOTSUPP
    }
}
