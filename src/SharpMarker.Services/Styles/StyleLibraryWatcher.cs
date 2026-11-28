using SharpMarker.Config;

namespace SharpMarker.Services.Styles;

/// <summary>
/// Watches one style library file through <see cref="SettingsFileWatcher"/>, as the configuration is watched: through links and their
/// targets, with growing retries of a lost watch, timed by the given clock. Each settled change loads the file on the watcher's worker and
/// hands the result to <c>changed</c> when its version differs from the last one published.
/// </summary>
public sealed class StyleLibraryWatcher : IAsyncDisposable
{
    private readonly Func<SettingsReadResult<StyleLibrary>> _load;

    private readonly Action<SettingsReadResult<StyleLibrary>> _changed;

    private readonly SettingsFileWatcher _files;

    private SettingsVersion? _last;

    public StyleLibraryWatcher( string path, Func<SettingsReadResult<StyleLibrary>> load, Action<SettingsReadResult<StyleLibrary>> changed,
        SettingsVersion? known = null, TimeProvider? time = null )
    {
        var full = Path.GetFullPath( path );
        _load = load;
        _changed = changed;
        _last = known;
        _files = new( ( ) => [full], Publish, time ?? TimeProvider.System );
    }

    /// <summary>The style library has no issue list, so a lost watch is only retried, never reported.</summary>
    private Task Publish( WatchHealth health, CancellationToken stop )
    {
        SettingsReadResult<StyleLibrary> read;
        try
        {
            read = _load( );
        }
        catch ( Exception error ) when ( error is IOException or UnauthorizedAccessException or InvalidOperationException )
        {
            return Task.CompletedTask;
        }

        if ( read.Version is null || read.Version == _last || stop.IsCancellationRequested )
        {
            return Task.CompletedTask;
        }

        _last = read.Version;
        _changed( read );

        return Task.CompletedTask;
    }

    /// <summary>Stops the worker and waits for it, so <c>changed</c> runs no more once this completes.</summary>
    public ValueTask DisposeAsync( ) => _files.DisposeAsync( );
}
