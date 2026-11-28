using System.Text.RegularExpressions;
using ConfigTokens = global::SharpMarker.Config;

namespace SharpMarker.Tooling;

/// <summary>Timing logs stay on verified tmpfs until their stopped writers' evidence is archived.</summary>
public sealed class TmpfsTraces
{
    private readonly string _output;

    private bool _closed;

    public TmpfsTraces( string output )
    {
        if ( !OperatingSystem.IsLinux( ) )
        {
            throw new PlatformNotSupportedException( "Protocol timing requires Linux tmpfs." );
        }

        Require( LocalNames.DevShm );
        _output = System.IO.Path.GetFullPath( output );
        Root = Directory.CreateDirectory( System.IO.Path.Combine( LocalNames.DevShm, LocalNames.SmnextTraces +
                                                                                     Guid
                                                                                         .NewGuid( )
                                                                                         .ToString( ConfigTokens.GuidFormats.Compact ) ) ).FullName;

        File.SetUnixFileMode( Root, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute );
    }

    public string Root { get; }

    public static void Require( string path, string? mountInfo = null )
    {
        path = LinuxFiles.Resolve( path );
        string? kind = null;
        var deepest = -1;
        foreach ( var line in (mountInfo ?? File.ReadAllText( LocalNames.ProcSelfMountinfo )).Split( '\n', StringSplitOptions.RemoveEmptyEntries ) )
        {
            var parts = line.Split( " - ", 2, StringSplitOptions.None );
            var fields = parts[0]
                .Split( ' ', StringSplitOptions.RemoveEmptyEntries );

            var mount = Regex.Replace( fields[4], LocalNames.Value073, match => (( char ) Convert.ToInt32( match.Groups[1].Value, 8 )).ToString( ) );
            var prefix = mount.EndsWith( "/", StringComparison.Ordinal ) ? mount : mount + "/";
            if ( (path == mount || path.StartsWith( prefix, StringComparison.Ordinal )) && mount.Length > deepest )
            {
                deepest = mount.Length;
                kind = parts[1]
                    .Split( ' ', StringSplitOptions.RemoveEmptyEntries )[0];
            }
        }

        if ( kind != TokenNames.Tmpfs )
        {
            throw new IOException( "Protocol timing requires tmpfs; refusing disk-backed tracing." );
        }
    }

    public string PathFor( string name )
    {
        if ( _closed ||
             string.IsNullOrEmpty( name ) ||
             name is ConfigTokens.StorageNames.CurrentDirectory or StorageNames.ParentDirectory ||
             System.IO.Path.GetFileName( name ) != name )
        {
            throw new ArgumentException( "Invalid or retired trace destination.", nameof( name ) );
        }

        return System.IO.Path.Combine( Root, name );
    }

    /// <summary>The owner calls this only after every writer has exited and closed its handles.</summary>
    public void Archive( )
    {
        if ( _closed )
        {
            return;
        }

        foreach ( var path in Directory.EnumerateFiles( Root ) )
        {
            File.Copy( path, System.IO.Path.Combine( _output, System.IO.Path.GetFileName( path ) ), overwrite: true );
        }

        Directory.Delete( Root, recursive: true );
        _closed = true;
    }
}

file static class LocalNames
{
    internal const string DevShm = "/dev/shm";

    internal const string ProcSelfMountinfo = "/proc/self/mountinfo";

    internal const string SmnextTraces = "smnext-traces-";

    internal const string Value073 = "\\\\([0-7]{3})";
}
