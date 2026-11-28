using System.ComponentModel;
using System.Runtime.InteropServices;

namespace SharpMarker.Config.Storage;

public static partial class NativeFiles
{
    private const int WorkingDirectoryDescriptor = -100; // AT_FDCWD

    private const uint RenameNoReplace = 1; // RENAME_NOREPLACE

    private const int DestinationExists = 17; // EEXIST

    private const int InvalidArgument = 22; // EINVAL

    private const int FunctionNotImplemented = 38; // ENOSYS

    private const int OperationNotSupported = 95; // EOPNOTSUPP

    private const uint PrivatePublicationMode = ( uint ) (UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);

    /// <summary>Publishes without replacement; unsupported filesystems reserve the folder and populate it without replacing files.</summary>
    public static bool TryMoveDirectoryNoReplace( string source, string destination ) =>
        TryMoveDirectoryNoReplace( source, destination, RenameWithoutReplacing );

    /// <summary>The syscall returns an errno instead of relying on thread-local last-error state across an injected call.</summary>
    internal static bool TryMoveDirectoryNoReplace( string source, string destination, Func<string, string, int> rename )
    {
        if ( !OperatingSystem.IsLinux( ) )
        {
            throw new IOException( "Atomic folder publication requires Linux." );
        }

        var errorCode = rename( source, destination );
        if ( errorCode == 0 )
        {
            return true;
        }

        if ( errorCode == DestinationExists )
        {
            return false;
        }

        if ( IsUnsupportedRename( errorCode ) )
        {
            return new DirectoryPublication( source, destination, rename ).TryPublish( );
        }

        throw PublicationError( errorCode );
    }

    private static bool IsUnsupportedRename( int error ) => error is InvalidArgument or FunctionNotImplemented or OperationNotSupported;

    private static IOException PublicationError( int error ) => new( "Cannot publish the folder: " + new Win32Exception( error ).Message, error );

    /// <summary>One exclusively reserved destination and the exact file identities this attempt placed in it.</summary>
    private sealed class DirectoryPublication( string source, string destination, Func<string, string, int> rename )
    {
        private readonly List<(string Path, LinuxFileStatus Identity)> _published = [];

        private LinuxFileStatus? _directory;

        internal bool TryPublish( )
        {
            if ( !TryReserve( ) )
            {
                return false;
            }

            try
            {
                _directory = LinuxFileStatus.OfLink( destination );
                if ( _directory is not { IsDirectory: true } )
                {
                    throw new IOException( "Cannot identify the reserved publication folder: " + destination );
                }

                foreach ( var file in Directory.GetFiles( source ) )
                {
                    PublishFile( file );
                }

                // The staged file data was already flushed; the new directory entries need their own flush.
                FlushDirectory( destination );
                Directory.Delete( source );

                return true;
            }
            catch ( Exception error )
            {
                var cleanup = RemoveCreatedEntries( );
                if ( cleanup is not null )
                {
                    throw new PublicationCleanupException( destination, error, cleanup );
                }

                throw;
            }
        }

        private bool TryReserve( )
        {
            if ( Mkdir( destination, PrivatePublicationMode ) == 0 )
            {
                return true;
            }

            var error = Marshal.GetLastPInvokeError( );
            if ( error == DestinationExists )
            {
                return false;
            }

            throw PublicationError( error );
        }

        private void PublishFile( string file )
        {
            var identity = LinuxFileStatus.OfLink( file );
            if ( identity is not { IsRegularFile: true } regular )
            {
                throw new IOException( "The staged publication entry is not a regular file: " + file );
            }

            var target = Path.Combine( destination, Path.GetFileName( file ) );
            var error = rename( file, target );
            if ( error == 0 )
            {
                _published.Add( (target, regular) );

                return;
            }

            if ( !IsUnsupportedRename( error ) )
            {
                throw PublicationError( error );
            }

            if ( Link( file, target ) != 0 )
            {
                throw PublicationError( Marshal.GetLastPInvokeError( ) );
            }

            // Own the new link before unlink: if unlink fails, rollback must remove that link too.
            _published.Add( (target, regular) );
            if ( Unlink( file ) != 0 )
            {
                throw PublicationError( Marshal.GetLastPInvokeError( ) );
            }
        }

        private Exception? RemoveCreatedEntries( )
        {
            var current = LinuxFileStatus.OfLink( destination );
            if ( _directory is not { } owned || current is not { } found || !owned.IsSameFile( found ) )
            {
                return new IOException( "The reserved publication folder changed: " + destination );
            }

            Exception? failure = null;
            foreach ( var file in _published )
            {
                try
                {
                    var entry = LinuxFileStatus.OfLink( file.Path );
                    if ( entry is { } existing && file.Identity.IsSameFile( existing ) )
                    {
                        File.Delete( file.Path );
                    }
                }
                catch ( Exception error ) when ( error is IOException or UnauthorizedAccessException )
                {
                    failure ??= error;
                }
            }

            try
            {
                // Never recurse: unrelated files introduced during publication belong to their creator.
                Directory.Delete( destination );
            }
            catch ( Exception error ) when ( error is IOException or UnauthorizedAccessException )
            {
                failure ??= error;
            }

            return failure;
        }
    }

    internal static int RenameWithoutReplacing( string source, string destination )
    {
        try
        {
            var result = RenameAt2( WorkingDirectoryDescriptor, source, WorkingDirectoryDescriptor, destination, RenameNoReplace );

            return result == 0 ? 0 : Marshal.GetLastPInvokeError( );
        }
        catch ( EntryPointNotFoundException error )
        {
            // Fail closed on older libc versions; plain rename can replace an empty destination directory.
            throw new IOException( "Atomic folder publication requires renameat2.", error );
        }

    }

    [LibraryImport( NativeNames.Libc, EntryPoint = NativeNames.Renameat2, StringMarshalling = StringMarshalling.Utf8, SetLastError = true )]
    private static partial int RenameAt2( int sourceDirectory, string source, int destinationDirectory, string destination, uint flags );

    [LibraryImport( NativeNames.Libc, EntryPoint = NativeNames.Mkdir, StringMarshalling = StringMarshalling.Utf8, SetLastError = true )]
    private static partial int Mkdir( string path, uint mode );

    [LibraryImport( NativeNames.Libc, EntryPoint = NativeNames.Unlink, StringMarshalling = StringMarshalling.Utf8, SetLastError = true )]
    private static partial int Unlink( string path );
}
