using System.Runtime.InteropServices;

namespace SharpMarker.Config.Storage;

/// <summary>
/// The type, identity, size and change time of a file, read with <c>statx(2)</c>. .NET exposes neither the type of an
/// opened descriptor nor a file's inode, and <c>struct statx</c> has fixed-size fields, so unlike
/// <c>struct stat</c> its layout is the same on every architecture.
/// </summary>
/// <param name="Mode"><c>stx_mode</c>: the file type and permission bits.</param>
/// <param name="Inode"><c>stx_ino</c>.</param>
/// <param name="Size"><c>stx_size</c>, in bytes.</param>
/// <param name="DeviceMajor"><c>stx_dev_major</c>.</param>
/// <param name="DeviceMinor"><c>stx_dev_minor</c>.</param>
/// <param name="ChangeTime">
/// <c>stx_ctime</c> as seconds and nanoseconds: when the file's content or metadata last changed. Unlike the
/// modification time, it cannot be set back. <see langword="null"/> when the file system does not report it.
/// </param>
internal readonly partial record struct LinuxFileStatus(
    ushort Mode,
    ulong Inode,
    ulong Size,
    uint DeviceMajor,
    uint DeviceMinor,
    uint UserId,
    (long Seconds, uint Nanoseconds)? ChangeTime )
{
    private const int CurrentDirectory = -100; // AT_FDCWD

    private const int DoNotFollowLinks = 0x100; // AT_SYMLINK_NOFOLLOW

    private const int EmptyPath = 0x1000; // AT_EMPTY_PATH

    private const uint RequiredFields = 0x1 | 0x2 | 0x8 | 0x100 | 0x200; // TYPE | MODE | UID | INO | SIZE

    private const uint ChangeTimeField = 0x80; // STATX_CTIME, requested but optional

    private const uint RequestedFields = RequiredFields | ChangeTimeField;

    private const int StatxBytes = 256;

    private const int MaskOffset = 0x00;

    private const int ModeOffset = 0x1C;

    private const int InodeOffset = 0x20;

    private const int SizeOffset = 0x28;

    private const int ChangeSecondsOffset = 0x60;

    private const int ChangeNanosecondsOffset = 0x68;

    private const int DeviceMajorOffset = 0x88;

    private const int DeviceMinorOffset = 0x8C;

    private const ushort TypeMask = 0xF000;

    private const ushort RegularType = 0x8000;

    private const ushort DirectoryType = 0x4000;

    private const ushort LinkType = 0xA000;

    public bool IsRegularFile => (Mode & TypeMask) == RegularType;

    public bool IsDirectory => (Mode & TypeMask) == DirectoryType;

    public bool IsSymbolicLink => (Mode & TypeMask) == LinkType;

    /// <summary>Whether both describe the same file: the same inode on the same device.</summary>
    public bool IsSameFile( LinuxFileStatus other ) => Inode == other.Inode && DeviceMajor == other.DeviceMajor && DeviceMinor == other.DeviceMinor;

    /// <summary>The file <paramref name="path"/> names, following a symbolic link; <see langword="null"/> when it cannot be inspected.</summary>
    public static LinuxFileStatus? OfTarget( string path ) => OfPath( path, 0 );

    /// <summary>What <paramref name="path"/> itself is, a symbolic link included; <see langword="null"/> when it cannot be inspected.</summary>
    public static LinuxFileStatus? OfLink( string path ) => OfPath( path, DoNotFollowLinks );

    /// <summary>The file an open descriptor refers to; <see langword="null"/> when it cannot be inspected.</summary>
    public static unsafe LinuxFileStatus? OfDescriptor( int descriptor )
    {
        var buffer = stackalloc byte[StatxBytes];

        return Statx( descriptor, string.Empty, EmptyPath, RequestedFields, buffer ) == 0 ? Read( new ReadOnlySpan<byte>( buffer, StatxBytes ) ) : null;
    }

    private static unsafe LinuxFileStatus? OfPath( string path, int flags )
    {
        var buffer = stackalloc byte[StatxBytes];
        if ( Statx( CurrentDirectory, path, flags, RequestedFields, buffer ) == 0 )
        {
            return Read( new ReadOnlySpan<byte>( buffer, StatxBytes ) );
        }

        var error = Marshal.GetLastPInvokeError( );
        if ( error is 2 or 20 )
        {
            return null;
        }

        throw new IOException( "Cannot inspect storage path: " + path, error );
    }

    /// <summary>The status in a filled <c>struct statx</c>, or <see langword="null"/> when the file system left a needed field out.</summary>
    private static LinuxFileStatus? Read( ReadOnlySpan<byte> statx )
    {
        var reported = MemoryMarshal.Read<uint>( statx[MaskOffset..] );

        return (reported & RequiredFields) != RequiredFields
            ? null
            : new LinuxFileStatus( MemoryMarshal.Read<ushort>( statx[ModeOffset..] ), MemoryMarshal.Read<ulong>( statx[InodeOffset..] ),
                MemoryMarshal.Read<ulong>( statx[SizeOffset..] ), MemoryMarshal.Read<uint>( statx[DeviceMajorOffset..] ),
                MemoryMarshal.Read<uint>( statx[DeviceMinorOffset..] ), MemoryMarshal.Read<uint>( statx[0x14..] ),
                (reported & ChangeTimeField) == 0
                    ? null
                    : (MemoryMarshal.Read<long>( statx[ChangeSecondsOffset..] ), MemoryMarshal.Read<uint>( statx[ChangeNanosecondsOffset..] )) );
    }

    [LibraryImport( NativeNames.Libc, EntryPoint = NativeNames.Statx, StringMarshalling = StringMarshalling.Utf8, SetLastError = true )]
    private static unsafe partial int Statx( int directory, string path, int flags, uint mask, byte* buffer );
}
