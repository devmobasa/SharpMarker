using SharpMarker.Config;
using SharpMarker.Foundation;
using SharpMarker.Services.Diagnostics;
using SharpMarker.Services.Styles;

namespace SharpMarker.Configurator;

/// <summary>
/// Watches the settings file and the style library while Settings is open, as the overlay and other programs write them too, and tells
/// <see cref="SaveFlow"/> what it finds. It runs on the UI thread between waits; the reads are the watchers' own.
/// </summary>
internal sealed class SettingsFileFollower : IAsyncDisposable
{
    private readonly CancellationTokenSource _stop = new( );

    private readonly SaveFlow _flow;

    private readonly Task _running;

    /// <param name="config">A store of its own, as the watcher reads beside the document.</param>
    internal SettingsFileFollower( ConfigurationStore config, StyleLibraryStore styles, SaveFlow flow )
    {
        _flow = flow;
        _running = RunAsync( config, styles );
    }

    /// <summary>A watch that cannot start leaves Settings as it is without one: a save still finds that the file changed.</summary>
    private async Task RunAsync( ConfigurationStore config, StyleLibraryStore styles )
    {
        try
        {
            await Task.WhenAll( FollowConfigAsync( config ), FollowStylesAsync( styles ) );
        }
        catch ( OperationCanceledException ) when ( _stop.IsCancellationRequested )
        {
        }
        catch ( Exception error ) when ( !FailureCause.IsOutOfMemory( error ) )
        {
            await Console.Error.WriteLineAsync( DocumentDiagnostics.ExceptionInvariant( error.Message ) );
        }
    }

    private async Task FollowConfigAsync( ConfigurationStore store )
    {
        // Its constructor reads the file.
        await using var watcher = await Task.Run( ( ) => new ConfigurationWatcher( store ) );

        // The file may have changed between the document's read and the watcher's.
        watcher.RequestReload( );
        await foreach ( var found in watcher.Reloads.ReadAllAsync( _stop.Token ) )
        {
            await _flow.FoundConfigAsync( found.Version );
        }
    }

    private async Task FollowStylesAsync( StyleLibraryStore store )
    {
        var changes = System.Threading.Channels.Channel.CreateUnbounded<SettingsVersion?>( );
        await using var watcher = await Task.Run( ( ) =>
            new StyleLibraryWatcher( store.WritePath, store.Load, read => changes.Writer.TryWrite( read.Version ) ) );

        await foreach ( var version in changes.Reader.ReadAllAsync( _stop.Token ) )
        {
            await _flow.FoundStylesAsync( version );
        }
    }

    /// <summary>Stops both watches and waits for them.</summary>
    public async ValueTask DisposeAsync( )
    {
        await _stop.CancelAsync( );
        await _running;
        _stop.Dispose( );
    }
}
