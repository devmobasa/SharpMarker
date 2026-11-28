namespace SharpMarker.Tooling;

/// <summary>Unix file modes for release staging, which runs on Linux only.</summary>
public static class FileModes
{
    private const string LinuxOnly = "Release packaging runs on Linux.";

    public static void Set( string path, UnixFileMode mode )
    {
        if ( !OperatingSystem.IsLinux( ) )
        {
            throw new PlatformNotSupportedException( LinuxOnly );
        }

        File.SetUnixFileMode( path, mode );
    }

    public static UnixFileMode Get( string path )
    {
        if ( !OperatingSystem.IsLinux( ) )
        {
            throw new PlatformNotSupportedException( LinuxOnly );
        }

        return File.GetUnixFileMode( path );
    }
}
