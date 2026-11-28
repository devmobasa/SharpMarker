using System.Buffers.Binary;
using System.Runtime.InteropServices;
using ConfigTokens = global::SharpMarker.Config;

namespace SharpMarker.Tooling;

public readonly record struct LinuxFile( uint User, ushort Mode, ulong Bytes )
{
    public bool Regular => (Mode & 0xf000) == 0x8000;

    public bool Directory => (Mode & 0xf000) == 0x4000;

    public bool Link => (Mode & 0xf000) == 0xa000;
}

/// <summary>Linux statx metadata without following links or opening special files.</summary>
public static partial class LinuxFiles
{
    public static unsafe LinuxFile Read( string path )
    {
        if ( !OperatingSystem.IsLinux( ) )
        {
            throw new PlatformNotSupportedException( "Tooling filesystem checks require Linux." );
        }

        Span<byte> buffer = stackalloc byte[256];
        fixed ( byte* pointer = buffer )
        {
            // AT_FDCWD, AT_SYMLINK_NOFOLLOW, STATX_BASIC_STATS. Linux statx has a stable 256-byte ABI.
            if ( Statx( -100, path, 0x100, 0x7ff, pointer ) != 0 )
            {
                throw new IOException( "Cannot inspect " + path, Marshal.GetLastPInvokeError( ) );
            }
        }

        return new( BinaryPrimitives.ReadUInt32LittleEndian( buffer[20..] ), BinaryPrimitives.ReadUInt16LittleEndian( buffer[28..] ),
            BinaryPrimitives.ReadUInt64LittleEndian( buffer[40..] ) );
    }

    public static uint CurrentUser => GetUid( );

    public static string Resolve( string path )
    {
        var full = Path.GetFullPath( path );
        var resolved = Realpath( full, IntPtr.Zero );
        if ( resolved == IntPtr.Zero )
        {
            // A missing path resolves its nearest existing ancestor and keeps the remaining names unchanged.
            var parent = Path.GetDirectoryName( full );
            if ( parent is null || parent == full )
            {
                return full;
            }

            return Path.Combine( Resolve( parent ), Path.GetFileName( full ) );
        }

        try
        {
            return Marshal.PtrToStringUTF8( resolved ) ?? throw new IOException( "Cannot resolve " + path );
        }
        finally
        {
            Free( resolved );
        }
    }

    [LibraryImport( ConfigTokens.NativeNames.Libc, EntryPoint = ConfigTokens.NativeNames.Statx, SetLastError = true,
        StringMarshalling = StringMarshalling.Utf8 )]
    private static unsafe partial int Statx( int directory, string path, int flags, uint mask, byte* result );

    [LibraryImport( ConfigTokens.NativeNames.Libc, EntryPoint = LocalNames.Getuid )]
    private static partial uint GetUid( );

    [LibraryImport( ConfigTokens.NativeNames.Libc, EntryPoint = ConfigTokens.NativeNames.Realpath, StringMarshalling = StringMarshalling.Utf8 )]
    private static partial IntPtr Realpath( string path, IntPtr output );

    [LibraryImport( ConfigTokens.NativeNames.Libc, EntryPoint = ConfigTokens.NativeNames.Free )]
    private static partial void Free( IntPtr value );
}

file static class LocalNames
{
    internal const string Getuid = "getuid";
}
