using SharpMarker.Config;

namespace SharpMarker.DesktopPreview;

/// <summary>Observes just this profile's settings, including atomic replacement and a newly created profile directory.</summary>
internal sealed class PreviewProfileMonitor : IDisposable
{
    private readonly FileSystemWatcher _watcher;

    private readonly HashSet<string> _paths;

    private readonly Action _changed;

    private int _disposed;

    internal PreviewProfileMonitor( string root, Action changed )
    {
        var paths = AppPaths.ForProfile( root );
        _paths = new( [paths.Config, paths.Ui, paths.Styles],
            OperatingSystem.IsWindows( ) ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal );
        if ( OperatingSystem.IsWindows( ) )
        {
            _paths.Add( paths.Onboarding );
        }

        _changed = changed;

        var directory = paths.StateDirectory;
        while ( !Directory.Exists( directory ) )
        {
            directory = Path.GetDirectoryName( directory )!;
        }

        _watcher = new( directory )
        {
            IncludeSubdirectories = directory != paths.StateDirectory,
            NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.Size | NotifyFilters.DirectoryName
        };
        _watcher.Changed += Changed;
        _watcher.Created += Changed;
        _watcher.Deleted += Changed;
        _watcher.Renamed += Renamed;
        _watcher.Error += ( _, _ ) => Notify( );

        _watcher.EnableRaisingEvents = true;
    }

    private void Changed( object sender, FileSystemEventArgs args )
    {
        if ( _paths.Contains( args.FullPath ) )
        {
            Notify( );
        }
    }

    private void Renamed( object sender, RenamedEventArgs args )
    {
        if ( _paths.Contains( args.FullPath ) || _paths.Contains( args.OldFullPath ) )
        {
            Notify( );
        }
    }

    private void Notify( )
    {
        if ( Volatile.Read( ref _disposed ) == 0 )
        {
            _changed( );
        }
    }

    public void Dispose( )
    {
        Interlocked.Exchange( ref _disposed, 1 );
        _watcher.Dispose( );
    }
}
