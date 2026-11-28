using System.Threading.Channels;

namespace SharpMarker.Config;

/// <summary>Watches the configuration through <see cref="SettingsFileWatcher"/>; its worker publishes immutable reload values.</summary>
public sealed class ConfigurationWatcher : IAsyncDisposable
{
    private readonly ConfigurationStore _store;

    private readonly Channel<ConfigLoadResult> _reloads = Channel.CreateBounded<ConfigLoadResult>( new BoundedChannelOptions( 1 )
    {
        FullMode = BoundedChannelFullMode.DropOldest,
        SingleWriter = true
    } );

    private readonly SettingsFileWatcher _files;

    private ConfigLoadResult? _last;

    public ChannelReader<ConfigLoadResult> Reloads => _reloads.Reader;

    private int _reloadRequested;

    public void RequestReload( )
    {
        Interlocked.Exchange( ref _reloadRequested, 1 );
        _files.Wake( );
    }

    public ConfigurationWatcher( ConfigurationStore store, TimeProvider? time = null )
    {
        _store = store;
        _last = _store.Load( );

        // The worker's first publication reads again, so a change between this read and the subscription is still published.
        _files = new( ( ) => _store.WatchedPaths, PublishIfChanged, time ?? TimeProvider.System );
    }

    private async Task PublishIfChanged( WatchHealth health, CancellationToken stop )
    {
        var forced = Interlocked.Exchange( ref _reloadRequested, 0 ) != 0;
        var loaded = await _store
            .LoadAsync( )
            .WaitAsync( stop )
            .ConfigureAwait( false );

        if ( health.Lost.Length > 0 )
        {
            loaded = loaded with
            {
                Issues = loaded.Issues.AddRange( health.Lost.Select( directory => new ConfigIssue( directory, SettingsError.Io, LocalNames.Watcher ) ) )
            };
        }

        // Transient watch errors are reported once, rather than turning an unchanged file into a reload loop.
        var changed = _last is not null &&
                      (loaded.ReadVersion != _last.ReadVersion ||
                       loaded.Version != _last.Version ||
                       loaded.ReadPath != _last.ReadPath ||
                       !loaded
                           .Issues.Where( issue => issue.Key != TokenNames.Watcher )
                           .SequenceEqual( _last.Issues.Where( issue => issue.Key != TokenNames.Watcher ) ));

        if ( forced || changed || health.Lost.Length > 0 || health.Recovered )
        {
            _reloads.Writer.TryWrite( loaded );
        }

        _last = loaded;
    }

    public async ValueTask DisposeAsync( )
    {
        try
        {
            await _files
                .DisposeAsync( )
                .ConfigureAwait( false );
        }
        finally
        {
            _reloads.Writer.TryComplete( );
        }
    }
}

file static class LocalNames
{
    internal const string Watcher = "watcher";
}
