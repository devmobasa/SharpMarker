using System.Runtime.InteropServices;

namespace SharpMarker.Config.Storage;

/// <summary>Public Darwin arm64 stat ABI from the SDK's sys/stat.h. No Linux layout or statx call reaches Darwin.</summary>
internal static partial class DarwinFileStatus
{
    private const int StatBytes = 144;

    private const int DeviceOffset = 0;

    private const int ModeOffset = 4;

    private const int InodeOffset = 8;

    private const int UserOffset = 16;

    private const int ChangeSecondsOffset = 64;

    private const int ChangeNanosecondsOffset = 72;

    private const int SizeOffset = 96;

    private const int DeviceMajorShift = 24;

    private const uint DeviceMinorMask = 0xFFFFFF;

    public static FileStatus? OfLink( string path )
    {
        EnsureArm64( );
        Span<byte> buffer = stackalloc byte[StatBytes];
        if ( LStat( path, buffer ) == 0 )
        {
            return Read( buffer );
        }

        var error = Marshal.GetLastPInvokeError( );
        if ( error is 2 or 20 )
        {
            return null;
        }

        throw new IOException( "Cannot inspect storage path.", error );
    }

    public static FileStatus? OfDescriptor( int descriptor )
    {
        EnsureArm64( );
        Span<byte> buffer = stackalloc byte[StatBytes];

        return FStat( descriptor, buffer ) == 0 ? Read( buffer ) : null;
    }

    private static FileStatus Read( ReadOnlySpan<byte> buffer )
    {
        var device = MemoryMarshal.Read<uint>( buffer[DeviceOffset..] );
        var change = (MemoryMarshal.Read<long>( buffer[ChangeSecondsOffset..] ),
            checked(( uint ) MemoryMarshal.Read<long>( buffer[ChangeNanosecondsOffset..] )));

        return new( MemoryMarshal.Read<ushort>( buffer[ModeOffset..] ), MemoryMarshal.Read<ulong>( buffer[InodeOffset..] ),
            checked(( ulong ) MemoryMarshal.Read<long>( buffer[SizeOffset..] )), device >> DeviceMajorShift, device & DeviceMinorMask,
            MemoryMarshal.Read<uint>( buffer[UserOffset..] ), change );
    }

    private static void EnsureArm64( )
    {
        if ( RuntimeInformation.ProcessArchitecture != Architecture.Arm64 )
        {
            throw new PlatformNotSupportedException( "Darwin storage currently supports arm64." );
        }
    }

    [LibraryImport( NativeNames.Libc, EntryPoint = "lstat", StringMarshalling = StringMarshalling.Utf8, SetLastError = true )]
    private static partial int LStat( string path, Span<byte> buffer );

    [LibraryImport( NativeNames.Libc, EntryPoint = "fstat", SetLastError = true )]
    private static partial int FStat( int descriptor, Span<byte> buffer );
}
