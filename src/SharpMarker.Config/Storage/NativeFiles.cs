using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace SharpMarker.Config.Storage;

/// <summary>Unix descriptors stay inside this module or in an owning SafeFileHandle.</summary>
public static partial class NativeFiles
{
    private const string DescriptorDirectory = "/proc/self/fd/";

    private const string DarwinDescriptorDirectory = "/dev/fd/";

    // Generic Linux ABI: O_NOCTTY | O_NONBLOCK | O_CLOEXEC. Check descriptor type rather than architecture-specific O_DIRECTORY.
    private const int SafeOpenFlags = 0x100 | 0x800 | 0x80000;

    private static SafeFileHandle OpenHandle( string path, int flags, uint mode = 0, bool noFollow = true )
    {
        if ( !(OperatingSystem.IsLinux( ) || OperatingSystem.IsMacOS( )) )
        {
            throw new PlatformNotSupportedException( "Durable storage requires Linux or macOS." );
        }

        var noFollowFlag = RuntimeInformation.ProcessArchitecture is Architecture.Arm or Architecture.Armv6 or Architecture.Arm64 or Architecture.Ppc64le
            ? 1 << 15
            : 1 << 17;

        var safeFlags = SafeOpenFlags;
        if ( OperatingSystem.IsMacOS( ) )
        {
            safeFlags = DarwinOpen.SafeFlags;
            noFollowFlag = DarwinOpen.NoFollow;
        }

        var openFlags = flags | safeFlags | (noFollow ? noFollowFlag : 0);
        var descriptor = OpenPlatform( path, openFlags, mode );
        if ( descriptor < 0 )
        {
            throw new IOException( "Cannot open storage file: " + path, Marshal.GetLastPInvokeError( ) );
        }

        return new SafeFileHandle( descriptor, ownsHandle: true );
    }

    private static int OpenPlatform( string path, int flags, uint mode )
    {
        if ( OperatingSystem.IsMacOS( ) )
        {
            // Darwin arm64 passes open's variadic mode on the stack. Occupy x2–x7 so the fixed P/Invoke puts it there.
            return DarwinOpenWithMode( path, flags, 0, 0, 0, 0, 0, 0, mode );
        }

        return Open( path, flags, mode );
    }

    public static string ResolvePath( string path )
    {
        if ( OperatingSystem.IsWindows( ) )
        {
            return WindowsStorage.Resolve( path );
        }

        path = Path.GetFullPath( path );
        var resolved = RealPath( path, IntPtr.Zero );
        if ( resolved != IntPtr.Zero )
        {
            try
            {
                return Marshal.PtrToStringUTF8( resolved )!;
            }
            finally
            {
                Free( resolved );
            }
        }

        var error = Marshal.GetLastPInvokeError( );
        if ( error is not (2 or 20) || FileStatus.OfLink( path ) is { IsSymbolicLink: true } )
        {
            throw new IOException( "Cannot resolve storage path.", error );
        }

        var parent = Path.GetDirectoryName( path );

        return parent is null ? path : Path.Combine( ResolvePath( parent ), Path.GetFileName( path ) );
    }

    /// <summary>Checks permission to create a sibling file without changing directory contents.</summary>
    public static void RequireWritableWindowsParent( string path ) => WindowsStorage.RequireWritableParent( path );

    /// <summary>Creates a new file for the current user and administrators with inheritance disabled.</summary>
    public static FileStream CreatePrivateWindowsFile( string path, FileShare share )
    {
        if ( !OperatingSystem.IsWindows( ) )
        {
            throw new PlatformNotSupportedException( );
        }

        using var parent = WindowsStorage.PinParent( path );

        return WindowsPrivateStorage.CreatePrivateFile( path, share );
    }

    public static FileIdentity? Identity( string path ) => FileStatus.OfLink( path ) is { IsRegularFile: true } status ? Identity( status ) : null;

    public static FileIdentity? Identity( SafeFileHandle handle ) =>
        HandleStatus( handle ) is { IsRegularFile: true } status ? Identity( status ) : null;

    /// <summary>Identifies an export at its resolved path, including Windows destinations outside profile storage.</summary>
    public static (string Path, FileIdentity Identity)? IdentifyExport( string path )
    {
        if ( !OperatingSystem.IsWindows( ) )
        {
            return Identity( path ) is { } identity ? (ResolvePath( path ), identity) : null;
        }

        using var handle = WindowsStorage.OpenExport( path, readContents: false );
        var stamp = Identity( handle );
        if ( stamp is not { ChangeSeconds: > 0 } verified || (verified.Inode == 0 && verified.FileIdHigh == 0) )
        {
            return null;
        }

        return (WindowsStorage.FinalPath( handle ), verified);
    }

    private static FileIdentity Identity( FileStatus status ) =>
        new( status.Inode, status.Size, status.DeviceMajor, status.DeviceMinor, status.ChangeTime?.Seconds, status.ChangeTime?.Nanoseconds )
        { FileIdHigh = status.FileIdHigh };

    private static FileStatus? HandleStatus( SafeFileHandle handle ) => OperatingSystem.IsWindows( )
        ? WindowsStorage.Status( handle )
        : FileStatus.OfDescriptor( ( int ) handle.DangerousGetHandle( ) );

    /// <summary>A regular file, never through a link; read-only unless <paramref name="writable"/> asks to write it too.</summary>
    public static SafeFileHandle OpenRegular( string path, bool writable = false )
    {
        if ( OperatingSystem.IsWindows( ) )
        {
            return WindowsStorage.OpenRegular( path, writable );
        }

        var handle = OpenHandle( path, writable ? 2 : 0 ); // O_RDWR or O_RDONLY.
        if ( SameFile( path, handle ) )
        {
            return handle;
        }

        handle.Dispose( );

        throw new IOException( "Storage path is not a regular file: " + path );
    }

    public static unsafe int ReadAt( SafeFileHandle handle, Span<byte> buffer, long offset )
    {
        if ( OperatingSystem.IsWindows( ) )
        {
            try
            {
                return RandomAccess.Read( handle, buffer, offset );
            }
            catch ( Exception error ) when ( error is IOException or UnauthorizedAccessException )
            {
                throw new IOException( "Cannot read retained storage file: " + WindowsStorage.Describe( handle ), error.HResult );
            }
        }

        fixed ( byte* pointer = buffer )
        {
            var read = ReadPlatform( handle, pointer, ( nuint ) buffer.Length, offset );
            if ( read < 0 )
            {
                var error = Marshal.GetLastPInvokeError( );
                var path = ReadDescriptorPath( handle );

                throw new IOException( "Cannot read retained storage file: " + path, error );
            }

            return checked(( int ) read);
        }
    }

    private static string ReadDescriptorPath( SafeFileHandle handle )
    {
        var descriptorPath = DescriptorDirectory + handle.DangerousGetHandle( );
        if ( OperatingSystem.IsMacOS( ) )
        {
            descriptorPath = DarwinDescriptorDirectory + handle.DangerousGetHandle( );
        }

        try
        {
            return new FileInfo( descriptorPath ).LinkTarget ?? descriptorPath;
        }
        catch ( Exception error ) when ( error is IOException or UnauthorizedAccessException )
        {
            // Path diagnostics must not replace the original read failure or its errno.
            return descriptorPath;
        }
    }

    private static unsafe nint ReadPlatform( SafeFileHandle handle, byte* buffer, nuint count, long offset )
    {
        if ( OperatingSystem.IsMacOS( ) )
        {
            return DarwinPRead( handle, buffer, count, offset );
        }

        return PRead( handle, buffer, count, offset );
    }

    public static bool Exists( string path ) => FileStatus.OfLink( path ) is not null;

    public static bool IsRegularFile( string path ) => FileStatus.OfLink( path ) is { IsRegularFile: true };

    public static bool IsDirectory( string path ) => FileStatus.OfLink( path ) is { IsDirectory: true };

    private static bool SameFile( string path, SafeFileHandle handle ) => FileStatus.OfLink( path ) is { } link &&
                                                                          FileStatus.OfDescriptor( ( int ) handle.DangerousGetHandle( ) ) is { } opened &&
                                                                          link.IsSameFile( opened ) &&
                                                                          link.IsRegularFile;

    /// <summary>
    /// Reads a regular file of at most <paramref name="limit"/> bytes into one buffer. The size check uses the opened descriptor,
    /// and the read stops one byte past the admitted size, so a file that grows during the read cannot pass the limit.
    /// </summary>
    /// <exception cref="FileTooLargeException">The file is, or grew to be, larger than <paramref name="limit"/>.</exception>
    public static byte[] ReadRegular( string path, long limit ) => ReadRegular( path, limit, expected: null, windowsExport: false );

    /// <summary>Reads an export only while its open handle matches the saved file's identity.</summary>
    public static byte[] ReadExport( string path, long limit, FileIdentity expected ) => ReadRegular( path, limit, expected, windowsExport: true );

    private static byte[] ReadRegular( string path, long limit, FileIdentity? expected, bool windowsExport )
    {
        ArgumentOutOfRangeException.ThrowIfNegative( limit );
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual( limit, ( long ) Array.MaxLength );
        using var handle = windowsExport && OperatingSystem.IsWindows( ) ? WindowsStorage.OpenExport( path, readContents: true ) : OpenRegular( path );

        RequireIdentity( handle, path, expected );
        var admitted = AdmitRegular( handle, path, limit );
        var bytes = ReadAdmitted( handle, path, admitted, limit );
        RequireIdentity( handle, path, expected );

        return bytes;
    }

    private static void RequireIdentity( SafeFileHandle handle, string path, FileIdentity? expected )
    {
        if ( expected is { } identity && Identity( handle ) != identity )
        {
            throw new FileNotFoundException( null, path );
        }
    }

    /// <summary>The opened descriptor's size, refused before any buffer exists when it exceeds <paramref name="limit"/>.</summary>
    internal static int AdmitRegular( SafeFileHandle handle, string path, long limit )
    {
        var size = DescriptorSize( handle );
        if ( size > ( ulong ) limit )
        {
            throw new FileTooLargeException( path, limit );
        }

        return ( int ) size;
    }

    /// <summary>
    /// Fills one buffer of the admitted size, then probes one byte past it: at most <paramref name="limit"/> + 1 bytes are read.
    /// A file that changed size meanwhile is refused; past the limit, that refusal is typed.
    /// </summary>
    internal static byte[] ReadAdmitted( SafeFileHandle handle, string path, int admitted, long limit )
    {
        var bytes = GC.AllocateUninitializedArray<byte>( admitted );
        var offset = 0;
        while ( offset < admitted )
        {
            var read = ReadAt( handle, bytes.AsSpan( offset ), offset );
            if ( read == 0 )
            {
                throw new StorageReadChangedException( "Storage file shrank while it was read." );
            }

            offset += read;
        }

        Span<byte> probe = stackalloc byte[1];
        if ( ReadAt( handle, probe, admitted ) == 0 )
        {
            return bytes;
        }

        if ( DescriptorSize( handle ) > ( ulong ) limit )
        {
            throw new FileTooLargeException( path, limit );
        }

        throw new StorageReadChangedException( "Storage file grew while it was read." );
    }

    private static ulong DescriptorSize( SafeFileHandle handle )
    {
        var status = HandleStatus( handle );
        if ( status is null )
        {
            throw new IOException( "Cannot inspect storage file." );
        }

        return status.Value.Size;
    }

    public static SafeFileHandle OpenDirectory( string path )
    {
        if ( OperatingSystem.IsWindows( ) )
        {
            return WindowsStorage.OpenDirectory( path );
        }

        var handle = OpenHandle( path, 0 );
        if ( FileStatus.OfDescriptor( ( int ) handle.DangerousGetHandle( ) ) is { IsDirectory: true } )
        {
            return handle;
        }

        handle.Dispose( );

        throw new IOException( "Storage path is not a directory." );
    }

    public static void RestrictDirectory( string path )
    {
        var resolved = ResolvePath( path );
        using var directory = OpenDirectory( resolved );
        var descriptor = ( int ) directory.DangerousGetHandle( );
        if ( FileStatus.OfDescriptor( descriptor ) is not { } status || status.UserId != GetEffectiveUserId( ) )
        {
            throw new UnauthorizedAccessException( "A private state folder must belong to the current user." );
        }

        if ( PrivateDirectoryWarning( path ) is { } warning )
        {
            Console.Error.WriteLine( warning );

            return;
        }

        if ( Fchmod( descriptor, 0x1C0 ) != 0 )
        {
            throw new IOException( "Cannot make the state folder private.", Marshal.GetLastPInvokeError( ) );
        }
    }

    public static string? PrivateDirectoryWarning( string path )
    {
        var issue = PrivateDirectoryIssue( path );

        return issue is null ? null : "State folder resolves to a shared directory; its permissions were left unchanged: " + issue.ResolvedPath;
    }

    public static DirectoryPrivacyIssue? PrivateDirectoryIssue( string path )
    {
        if ( !Directory.Exists( path ) )
        {
            return null;
        }

        var resolved = ResolvePath( path );
        var name = Path.GetFileName( resolved );
        var home = Environment.GetFolderPath( Environment.SpecialFolder.UserProfile );
        var dedicated = name is TokenNames.Wayscriber ||
                        name.EndsWith( StorageNames.Assets, StringComparison.Ordinal ) && File.Exists( Path.Combine( resolved, PathNames.Owner ) );

        return resolved != Path.GetFullPath( path ) && (resolved == home || !dedicated)
            ? new DirectoryPrivacyIssue( resolved )
            : null;
    }

    [LibraryImport( NativeNames.Libc, EntryPoint = NativeNames.Geteuid )]
    private static partial uint GetEffectiveUserId( );

    [LibraryImport( NativeNames.Libc, EntryPoint = NativeNames.Fchmod, SetLastError = true )]
    private static partial int Fchmod( int descriptor, uint mode );

    public static void FlushDirectory( string path )
    {
        if ( OperatingSystem.IsWindows( ) )
        {
            // Windows publication flushes file data and uses a write-through rename. There is no
            // equivalent directory fsync here, so this validates the directory without claiming one.
            using var directory = WindowsStorage.OpenDirectory( path );

            return;
        }

        using var handle = OpenHandle( path, 0, noFollow: false );
        var descriptor = ( int ) handle.DangerousGetHandle( );
        if ( FileStatus.OfDescriptor( descriptor ) is not { IsDirectory: true } )
        {
            throw new IOException( "Storage path is not a directory: " + path );
        }

        if ( Fsync( descriptor ) != 0 )
        {
            throw new IOException( "Directory flush failed: " + path, Marshal.GetLastPInvokeError( ) );
        }
    }

    public static bool TryHardLink( string source, string destination ) => OperatingSystem.IsWindows( )
        ? WindowsStorage.TryHardLink( source, destination )
        : Link( source, destination ) == 0;

    /// <summary>Holds a local Windows profile and its ancestors in place throughout its use.</summary>
    public static IDisposable PinWindowsProfile( string path ) => WindowsPrivateStorage.PinProfile( path );

    [LibraryImport( NativeNames.Libc, EntryPoint = "pread", SetLastError = true )]
    private static unsafe partial nint DarwinPRead( SafeFileHandle handle, byte* buffer, nuint count, long offset );

    [LibraryImport( NativeNames.Libc, EntryPoint = NativeNames.Open, StringMarshalling = StringMarshalling.Utf8, SetLastError = true )]
    private static partial int DarwinOpenWithMode( string path, int flags, nint x2, nint x3, nint x4, nint x5, nint x6, nint x7, uint mode );

    private static bool IsLockContention( int error ) => error == (OperatingSystem.IsMacOS( ) ? DarwinOpen.WouldBlock : LinuxOpen.WouldBlock);

    [LibraryImport( NativeNames.Libc, EntryPoint = NativeNames.Pread64, SetLastError = true )]
    private static unsafe partial nint PRead( SafeFileHandle handle, byte* buffer, nuint count, long offset );

    [LibraryImport( NativeNames.Libc, EntryPoint = NativeNames.Realpath, StringMarshalling = StringMarshalling.Utf8, SetLastError = true )]
    private static partial IntPtr RealPath( string path, IntPtr buffer );

    [LibraryImport( NativeNames.Libc, EntryPoint = NativeNames.Free )]
    private static partial void Free( IntPtr pointer );

    [LibraryImport( NativeNames.Libc, EntryPoint = NativeNames.Open, StringMarshalling = StringMarshalling.Utf8, SetLastError = true )]
    private static partial int Open( string path, int flags, uint mode );

    [LibraryImport( NativeNames.Libc, EntryPoint = NativeNames.Fsync, SetLastError = true )]
    private static partial int Fsync( int descriptor );

    [LibraryImport( NativeNames.Libc, EntryPoint = NativeNames.Flock, SetLastError = true )]
    private static partial int Flock( int descriptor, int operation );

    [LibraryImport( NativeNames.Libc, EntryPoint = NativeNames.Link, StringMarshalling = StringMarshalling.Utf8, SetLastError = true )]
    private static partial int Link( string source, string destination );

    private static class DarwinOpen
    {
        internal const int SafeFlags = 0x20000 | 0x4 | 0x1000000; // O_NOCTTY | O_NONBLOCK | O_CLOEXEC.

        internal const int NoFollow = 0x100;

        internal const int Create = 0x200;

        internal const int WouldBlock = 35;
    }

    private static class LinuxOpen
    {
        internal const int Create = 0x40;

        internal const int WouldBlock = 11;
    }

}

internal sealed class StorageReadChangedException( string message ) : IOException( message );
