using System.Text.Json;
using SharpMarker.Config;

internal static class WatcherSubscriptionsProbe
{
    internal static async Task Run( string root )
    {
        var home = Path.Combine( root, LocalNames.Home );
        for ( var project = 0; project < 40; project++ )
        {
            for ( var package = 0; package < 50; package++ )
            {
                Directory.CreateDirectory( Path.Combine( home, LocalNames.Project + project, LocalNames.NodeModules, LocalNames.Package + package ) );
            }
        }

        var paths = new AppPaths( root, root, root, root );
        var before = Count( );
        int active;
        await using ( var watcher = new ConfigurationWatcher( new ConfigurationStore( paths, Path.Combine( home, LocalNames.WayscriberJson ) ) ) )
        {
            active = Count( ) - before;
        }

        var retained = Count( ) - before;
        Console.WriteLine( JsonSerializer.Serialize( new { UnrelatedFolders = 2000, Watches = active, RetainedAfterDispose = retained } ) );
    }

    private static int Count( )
    {
        var count = 0;
        foreach ( var file in Directory.EnumerateFiles( LocalNames.ProcSelfFdinfo ) )
        {
            try
            {
                count += File
                    .ReadLines( file )
                    .Count( line => line.StartsWith( "inotify wd:", StringComparison.Ordinal ) );
            }
            catch ( IOException )
            {
            }
        }

        return count;
    }
}

file static class LocalNames
{
    internal const string Home = "home";

    internal const string NodeModules = "node_modules";

    internal const string Package = "package";

    internal const string ProcSelfFdinfo = "/proc/self/fdinfo";

    internal const string Project = "project";

    internal const string WayscriberJson = "wayscriber.json";
}
