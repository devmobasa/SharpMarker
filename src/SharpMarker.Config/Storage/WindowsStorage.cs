using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using Microsoft.Win32.SafeHandles;

namespace SharpMarker.Config.Storage;

/// <summary>Handle-based storage for local NTFS profiles and verified exports.</summary>
internal static partial class WindowsStorage
{
    internal static IDisposable PinParent( string path )
    {
        var parent = Path.GetDirectoryName( WindowsPathAdmission.PathOnLocalDisk( path ) );

        return PinDirectory( parent ?? path );
    }

    internal static void RequireWritableParent( string path )
    {
        var parent = Path.GetDirectoryName( WindowsPathAdmission.PathOnLocalDisk( path ) )!;
        using var pins = PinDirectory( parent );
        using var writable = RequireType( Open( parent, AddFile, ShareReadWrite ), parent, directory: true );
    }

    internal static IDisposable PinDirectory( string path )
    {
        var components = new Stack<string>( );
        for ( string? directory = Path.TrimEndingDirectorySeparator( path ); directory is not null; directory = Path.GetDirectoryName( directory ) )
        {
            components.Push( directory );
        }

        var pins = new DirectoryPins( );
        try
        {
            foreach ( var component in components )
            {
                pins.Handles.Add( OpenDirectoryEntry( component ) );
            }

            return pins;
        }
        catch
        {
            pins.Dispose( );
            throw;
        }
    }

    internal static SafeFileHandle OpenDirectory( string path )
    {
        using var parents = PinParent( path );

        return OpenDirectoryEntry( path );
    }

    private static SafeFileHandle OpenDirectoryEntry( string path )
    {
        var handle = RequireType( Open( path, Read, ShareReadWrite ), path, directory: true );
        try
        {
            if ( !CaseSensitivity( handle, FileCaseSensitiveInfo, out var flags, sizeof( uint ) ) )
            {
                throw Error( $"Cannot verify Windows directory case sensitivity at {path}", Marshal.GetLastPInvokeError( ) );
            }

            if ( (flags & CaseSensitiveDirectory) != 0 )
            {
                throw new IOException( $"Choose a Windows storage path outside case-sensitive directories: {path}" );
            }

            return handle;
        }
        catch
        {
            handle.Dispose( );
            throw;
        }
    }

    internal static string Describe( SafeFileHandle handle )
    {
        try
        {
            return FinalPath( handle );
        }
        catch ( IOException )
        {
            return "Windows file handle";
        }
    }

    internal static SafeFileHandle OpenRegular( string path, bool writable )
    {
        using var parents = PinParent( path );

        return RequireType( Open( path, writable ? ReadWrite : Read, ShareAll ), path, directory: false );
    }

    internal static SafeFileHandle OpenExport( string path, bool readContents ) => Open( path, readContents ? Read : ReadAttributes, ShareAll );

    private static SafeFileHandle RequireType( SafeFileHandle handle, string path, bool directory )
    {
        try
        {
            var status = Status( handle );
            if ( directory ? status.IsDirectory : status.IsRegularFile )
            {
                return handle;
            }

            throw new IOException( "Unexpected file type at " + path );
        }
        catch
        {
            handle.Dispose( );
            throw;
        }
    }

    internal static FileStatus? Status( string path )
    {
        try
        {
            using var parents = PinParent( path );
            using var handle = Open( path, ReadAttributes, ShareAll );

            return Status( handle );
        }
        catch ( FileNotFoundException )
        {
            return null;
        }
        catch ( DirectoryNotFoundException )
        {
            return null;
        }
    }

    internal static FileStatus Status( SafeFileHandle handle )
    {
        if ( GetFileType( handle ) != Disk ||
             !BasicInformation( handle, BasicInfoClass, out var basic, ( uint ) Marshal.SizeOf<BasicInfo>( ) ) ||
             !IdInformation( handle, FileIdInfoClass, out var id, ( uint ) Marshal.SizeOf<IdInfo>( ) ) ||
             !StandardInformation( handle, StandardInfoClass, out var standard, ( uint ) Marshal.SizeOf<StandardInfo>( ) ) )
        {
            throw Error( "Cannot inspect Windows storage handle", Marshal.GetLastPInvokeError( ) );
        }

        var mode = (basic.Attributes & ReparsePoint) != 0 ? LinkMode :
            (basic.Attributes & DirectoryAttribute) != 0 ? DirectoryMode : RegularMode;
        var changeTime = (basic.ChangeTime / TicksPerSecond, ( uint ) (basic.ChangeTime % TicksPerSecond * 100));

        return new( mode, id.Low, ( ulong ) standard.Length, ( uint ) (id.Volume >> 32), ( uint ) id.Volume, 0, changeTime )
        { FileIdHigh = id.High };
    }

    internal static string Resolve( string path )
    {
        var full = WindowsPathAdmission.PathOnLocalDisk( path );
        try
        {
            using var parents = PinParent( full );
            using var handle = Open( full, ReadAttributes, ShareAll );
            if ( Status( handle ).IsSymbolicLink )
            {
                throw new IOException( "Reparse points are unavailable in Windows storage paths: " + full );
            }

            return FinalPath( handle );
        }
        catch ( IOException error ) when ( error is FileNotFoundException or DirectoryNotFoundException )
        {
            var parent = Path.GetDirectoryName( full );

            return parent is null ? full : Path.Combine( Resolve( parent ), Path.GetFileName( full ) );
        }
    }

    internal static unsafe string FinalPath( SafeFileHandle handle )
    {
        var size = GetFinalPathNameByHandleW( handle, null, 0, 0 );
        if ( size == 0 )
        {
            throw Error( "Cannot resolve Windows storage path", Marshal.GetLastPInvokeError( ) );
        }

        var buffer = new char[size];
        fixed ( char* pointer = buffer )
        {
            var length = GetFinalPathNameByHandleW( handle, pointer, size, 0 );
            if ( length == 0 || length >= size )
            {
                throw Error( "Cannot resolve Windows storage path", Marshal.GetLastPInvokeError( ) );
            }

            var full = new string( buffer, 0, ( int ) length );
            if ( full.StartsWith( ExtendedUncPrefix, StringComparison.OrdinalIgnoreCase ) )
            {
                return $"{UncPrefix}{full[ExtendedUncPrefix.Length..]}";
            }

            return full[ExtendedPrefix.Length..];
        }
    }

    internal static SafeFileHandle? TryLock( string path, bool create )
    {
        using var parents = PinParent( path );
        var handle = RequireType( Open( path, ReadWrite, ShareReadWrite, create ? OpenAlways : OpenExisting ), path, directory: false );
        var range = new LockRange( );
        if ( LockFileEx( handle, LockExclusiveImmediately, 0, 1, 0, ref range ) )
        {
            return handle;
        }

        var error = Marshal.GetLastPInvokeError( );
        handle.Dispose( );
        if ( error != LockViolation )
        {
            throw Error( "Cannot lock Windows storage file", error );
        }

        return null;
    }

    internal static void Move( string source, string destination, bool replace )
    {
        using var sourceParent = PinParent( source );
        using var destinationParent = PinParent( destination );
        if ( Status( source ) is not { IsRegularFile: true } )
        {
            throw new IOException( "Publication requires a regular staged file." );
        }

        var existing = Status( destination );
        if ( existing is { IsSymbolicLink: true } )
        {
            throw new IOException( "Cannot publish over a reparse point." );
        }

        if ( OperatingSystem.IsWindows( ) && replace && existing is { IsRegularFile: true } )
        {
            var descriptor = new FileInfo( destination ).GetAccessControl( AccessControlSections.Access ).GetSecurityDescriptorBinaryForm( );
            var security = new FileSecurity( );
            security.SetSecurityDescriptorBinaryForm( descriptor, AccessControlSections.Access );
            new FileInfo( source ).SetAccessControl( security );
        }

        var options = replace ? WriteThrough | ReplaceExisting : WriteThrough;
        if ( !MoveFileExW( Extended( source ), Extended( destination ), options ) )
        {
            throw Error( "Cannot publish Windows storage file", Marshal.GetLastPInvokeError( ) );
        }
    }

    internal static bool TryHardLink( string source, string destination )
    {
        using var sourceParent = PinParent( source );
        using var destinationParent = PinParent( destination );

        return Status( source ) is { IsRegularFile: true } && CreateHardLinkW( Extended( destination ), Extended( source ), 0 );
    }

    private static SafeFileHandle Open( string path, uint access, uint share, uint creation = OpenExisting )
    {
        var handle = CreateFileW( Extended( path ), access, share, 0, creation, OpenReparsePoint | BackupSemantics, 0 );
        if ( !handle.IsInvalid )
        {
            return handle;
        }

        var error = Marshal.GetLastPInvokeError( );
        handle.Dispose( );
        throw Error( "Cannot open Windows storage path " + path, error );
    }

    private static string Extended( string path )
    {
        var full = Path.GetFullPath( path );
        if ( full.StartsWith( ExtendedPrefix, StringComparison.Ordinal ) )
        {
            return full;
        }

        return full.StartsWith( UncPrefix, StringComparison.Ordinal ) ? $"{ExtendedUncPrefix}{full[UncPrefix.Length..]}" : $"{ExtendedPrefix}{full}";
    }

    private static IOException Error( string message, int code ) => code switch
    {
        2 => new FileNotFoundException( message ),
        3 => new DirectoryNotFoundException( message ),
        _ => new IOException( message + ": " + new Win32Exception( code ).Message, unchecked(( int ) 0x80070000) | code )
    };

    private sealed class DirectoryPins : IDisposable
    {
        internal readonly List<SafeFileHandle> Handles = [];

        public void Dispose( )
        {
            foreach ( var handle in Handles )
            {
                handle.Dispose( );
            }
        }
    }

    [StructLayout( LayoutKind.Sequential )]
    private struct BasicInfo
    {
        internal long Creation, Access, Write, ChangeTime;

        internal uint Attributes;
    }

    [StructLayout( LayoutKind.Sequential )]
    private struct IdInfo
    {
        internal ulong Volume, Low, High;
    }

    [StructLayout( LayoutKind.Sequential )]
    private struct StandardInfo
    {
        internal long Allocation, Length;

        internal uint LinkCount;

        internal byte DeletePending, Directory;
    }

    [StructLayout( LayoutKind.Sequential )]
    private struct LockRange
    {
        internal nuint Internal, InternalHigh;

        internal uint Offset, OffsetHigh;

        internal nint Event;
    }

    private const string ExtendedPrefix = @"\\?\";

    private const string ExtendedUncPrefix = @"\\?\UNC\";

    private const string UncPrefix = @"\\";

    private const uint Read = 0x80000000;

    private const uint ReadWrite = 0xc0000000;

    private const uint ReadAttributes = 0x80;

    private const uint AddFile = 2;

    private const uint ShareReadWrite = 3;

    private const uint ShareAll = 7;

    private const uint OpenExisting = 3;

    private const uint OpenAlways = 4;

    private const uint BackupSemantics = 0x02000000;

    private const uint OpenReparsePoint = 0x00200000;

    private const uint DirectoryAttribute = 0x10;

    private const uint ReparsePoint = 0x400;

    private const ushort DirectoryMode = 0x4000;

    private const ushort RegularMode = 0x8000;

    private const ushort LinkMode = 0xa000;

    private const uint Disk = 1;

    private const int BasicInfoClass = 0;

    private const int StandardInfoClass = 1;

    private const int FileCaseSensitiveInfo = 23;

    private const uint CaseSensitiveDirectory = 1;

    private const int FileIdInfoClass = 18;

    private const long TicksPerSecond = 10_000_000;

    private const uint LockExclusiveImmediately = 3;

    private const int LockViolation = 33;

    private const uint ReplaceExisting = 1;

    private const uint WriteThrough = 8;

    [LibraryImport( "kernel32.dll", StringMarshalling = StringMarshalling.Utf16, SetLastError = true )]
    private static partial SafeFileHandle CreateFileW( string path, uint access, uint share, nint security, uint creation, uint flags, nint template );

    [LibraryImport( "kernel32.dll", SetLastError = true )]
    private static partial uint GetFileType( SafeFileHandle handle );

    [LibraryImport( "kernel32.dll", EntryPoint = "GetFileInformationByHandleEx", SetLastError = true )]
    [return: MarshalAs( UnmanagedType.Bool )]
    private static partial bool BasicInformation( SafeFileHandle handle, int kind, out BasicInfo info, uint size );

    [LibraryImport( "kernel32.dll", EntryPoint = "GetFileInformationByHandleEx", SetLastError = true )]
    [return: MarshalAs( UnmanagedType.Bool )]
    private static partial bool IdInformation( SafeFileHandle handle, int kind, out IdInfo info, uint size );

    [LibraryImport( "kernel32.dll", EntryPoint = "GetFileInformationByHandleEx", SetLastError = true )]
    [return: MarshalAs( UnmanagedType.Bool )]
    private static partial bool StandardInformation( SafeFileHandle handle, int kind, out StandardInfo info, uint size );

    [LibraryImport( "kernel32.dll", EntryPoint = "GetFileInformationByHandleEx", SetLastError = true )]
    [return: MarshalAs( UnmanagedType.Bool )]
    private static partial bool CaseSensitivity( SafeFileHandle handle, int kind, out uint flags, uint size );

    [LibraryImport( "kernel32.dll", SetLastError = true )]
    private static unsafe partial uint GetFinalPathNameByHandleW( SafeFileHandle handle, char* path, uint size, uint flags );

    [LibraryImport( "kernel32.dll", SetLastError = true )]
    [return: MarshalAs( UnmanagedType.Bool )]
    private static partial bool LockFileEx( SafeFileHandle handle, uint flags, uint reserved, uint length, uint high, ref LockRange range );

    [LibraryImport( "kernel32.dll", StringMarshalling = StringMarshalling.Utf16, SetLastError = true )]
    [return: MarshalAs( UnmanagedType.Bool )]
    private static partial bool MoveFileExW( string source, string destination, uint flags );

    [LibraryImport( "kernel32.dll", StringMarshalling = StringMarshalling.Utf16, SetLastError = true )]
    [return: MarshalAs( UnmanagedType.Bool )]
    private static partial bool CreateHardLinkW( string destination, string source, nint security );
}
