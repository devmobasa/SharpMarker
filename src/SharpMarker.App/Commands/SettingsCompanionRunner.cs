using System.Collections.Immutable;
using System.Threading.Channels;
using SharpMarker.Config;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Platform.Wayland;
using SharpMarker.Services.Images;

namespace SharpMarker.App;

/// <summary>
/// Settings' output-only discovery lives for its companion process, including while the overlay is hidden. App resolves the current draft
/// against copied output snapshots; only versioned discovery data crosses the pipe. Draft requests never save or apply configuration.
/// </summary>
internal sealed class SettingsCompanionRunner
{
    internal Task<CompanionResult> RunAsync( HelperCommand command, CancellationToken stop )
    {
        var discovery = new Discovery( );
        var runner = new ConfiguratorRunner( feed: discovery.Feed, receivedLine: discovery.Receive );

        return runner.RunAsync( command, stop );
    }

    private sealed class Discovery
    {
        private readonly object _gate = new( );

        private readonly Channel<MonitorDiscovery> _messages =
            Channel.CreateBounded<MonitorDiscovery>( new BoundedChannelOptions( 1 ) { FullMode = BoundedChannelFullMode.DropOldest } );

        private MonitorsConfig _draft = new( );

        private ImmutableArray<ConnectedMonitor>? _connected;

        private MonitorDiscovery? _previous;

        internal void Receive( string line )
        {
            if ( MonitorDiscoveryProtocol.ReadRequest( line ) is { } request )
            {
                var draft = request.Monitors.Normalize( );
                lock ( _gate )
                {
                    _draft = draft;
                    PublishCurrent( );
                }
            }
        }

        internal async Task Feed( Stream stream, CancellationToken stop )
        {
            using var ended = CancellationTokenSource.CreateLinkedTokenSource( stop );
            var watching = Task.Run( ( ) => Watch( ended.Token ), ended.Token );
            try
            {
                using var writer = new StreamWriter( stream, leaveOpen: true );
                await foreach ( var message in _messages.Reader.ReadAllAsync( stop ).ConfigureAwait( false ) )
                {
                    await writer
                        .WriteLineAsync( MonitorDiscoveryProtocol.Write( message ).AsMemory( ), stop )
                        .ConfigureAwait( false );
                    await writer
                        .FlushAsync( stop )
                        .ConfigureAwait( false );
                }

                // Discovery can fail while Settings remains useful. Keep its owner-liveness pipe open until the companion ends.
                await Task.Delay( Timeout.Infinite, stop ).ConfigureAwait( false );
            }
            finally
            {
                ended.Cancel( );
                await watching.ConfigureAwait( false );
            }
        }

        private void Watch( CancellationToken stop )
        {
            try
            {
                WaylandMonitorDiscovery.Watch( Publish, stop );
            }
            catch ( OperationCanceledException ) when ( stop.IsCancellationRequested )
            {
            }
            catch ( Exception error ) when ( error is IOException or TimeoutException )
            {
                lock ( _gate )
                {
                    _connected = null;
                    _messages.Writer.TryWrite( new( MonitorDiscoveryProtocol.Version, false, [] ) );
                }
            }
            finally
            {
                _messages.Writer.TryComplete( );
            }
        }

        private void Publish( ImmutableArray<ConnectedMonitor> connected )
        {
            lock ( _gate )
            {
                _connected = connected;
                PublishCurrent( );
            }
        }

        private void PublishCurrent( )
        {
            if ( _connected is not { } connected )
            {
                return;
            }

            var next = ArrangementResolver.Discover( _draft, connected );
            if ( _previous is null || !_previous.Outputs.SequenceEqual( next.Outputs ) )
            {
                _messages.Writer.TryWrite( next );
                _previous = next;
            }
        }
    }
}
