using ConfigTokens = global::SharpMarker.Config;

namespace SharpMarker.Tooling;

public static class Confinement
{
    public static IReadOnlyList<string> Writable { get; } =
    [
        "HOME", EnvironmentNames.XDGRUNTIMEDIR, ConfigTokens.EnvironmentNames.XDGCONFIGHOME, ConfigTokens.EnvironmentNames.XDGDATAHOME,
        ConfigTokens.EnvironmentNames.XDGSTATEHOME, EnvironmentNames.XDGCACHEHOME, "TMPDIR"
    ];

    public static IReadOnlyList<string> Command( IEnumerable<string> arguments, IReadOnlyDictionary<string, string> environment, string root,
        bool gpu = false )
    {
        root = LinuxFiles
            .Resolve( root )
            .TrimEnd( Path.DirectorySeparatorChar );

        var result = new List<string>
        {
            "bwrap",
            LocalNames.DieWithParent,
            LocalNames.UnshareNet,
            LocalNames.RoBind,
            "/",
            "/",
            LocalNames.Dev,
            "/dev"
        };

        if ( gpu )
        {
            result.AddRange( [LocalNames.DevBind, LocalNames.GpuDevices, LocalNames.GpuDevices] );
        }

        foreach ( var key in Writable )
        {
            var path = LinuxFiles.Resolve( environment[key] );
            if ( !path.StartsWith( root + Path.DirectorySeparatorChar, StringComparison.Ordinal ) )
            {
                throw new ArgumentException( "Writable application directories must belong to the owned harness." );
            }

            result.AddRange( [LocalNames.Bind, path, path] );
        }

        result.Add( "--" );
        result.AddRange( arguments );

        return result;
    }
}

file static class LocalNames
{
    internal const string Bind = "--bind";

    internal const string Dev = "--dev";

    internal const string DevBind = "--dev-bind";

    internal const string DieWithParent = "--die-with-parent";

    internal const string GpuDevices = "/dev/dri";

    internal const string RoBind = "--ro-bind";

    internal const string UnshareNet = "--unshare-net";
}
