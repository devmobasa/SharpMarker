namespace SharpMarker.Config.Storage;

/// <summary>The common descriptor/status contract; platform adapters preserve type, ownership, identity and change time.</summary>
internal readonly record struct FileStatus(
    ushort Mode, ulong Inode, ulong Size, uint DeviceMajor, uint DeviceMinor, uint UserId, (long Seconds, uint Nanoseconds)? ChangeTime )
{
    private const ushort TypeMask = 0xF000;

    private const ushort RegularType = 0x8000;

    private const ushort DirectoryType = 0x4000;

    private const ushort LinkType = 0xA000;

    public bool IsRegularFile => (Mode & TypeMask) == RegularType;

    public bool IsDirectory => (Mode & TypeMask) == DirectoryType;

    public bool IsSymbolicLink => (Mode & TypeMask) == LinkType;

    internal ulong FileIdHigh { get; init; }

    public bool IsSameFile( FileStatus other ) => Inode == other.Inode && FileIdHigh == other.FileIdHigh &&
                                                DeviceMajor == other.DeviceMajor && DeviceMinor == other.DeviceMinor;

    public static FileStatus? OfLink( string path )
    {
        if ( OperatingSystem.IsWindows( ) )
        {
            return WindowsStorage.Status( path );
        }

        if ( OperatingSystem.IsMacOS( ) )
        {
            return DarwinFileStatus.OfLink( path );
        }

        return FromLinux( LinuxFileStatus.OfLink( path ) );
    }

    public static FileStatus? OfDescriptor( int descriptor )
    {
        if ( OperatingSystem.IsMacOS( ) )
        {
            return DarwinFileStatus.OfDescriptor( descriptor );
        }

        return FromLinux( LinuxFileStatus.OfDescriptor( descriptor ) );
    }

    private static FileStatus? FromLinux( LinuxFileStatus? status )
    {
        if ( status is not { } value )
        {
            return null;
        }

        return new( value.Mode, value.Inode, value.Size, value.DeviceMajor, value.DeviceMinor, value.UserId, value.ChangeTime );
    }
}
