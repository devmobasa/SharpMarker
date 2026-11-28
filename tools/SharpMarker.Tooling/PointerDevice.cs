using System.Diagnostics;
using System.Globalization;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace SharpMarker.Tooling;

/// <summary>Guarded inputs, at most two motions outstanding, and unconditional modifier/button release before EOF.</summary>
public sealed class PointerDevice : IAsyncDisposable
{
    private readonly Process _child;

    private readonly string _log;

    private readonly Action _requireAlive;

    private readonly InputGuard _guard;

    private readonly MotionFlow _flow;

    private long _barrier;

    private bool _disposed;

    public PointerDevice( Process child, string log, Func<OverlayReadiness> readiness, Action requireAlive )
    {
        _child = child;
        _log = log;
        _requireAlive = requireAlive;
        _guard = new( readiness, Write );
        _flow = new( Send, log, requireAlive );
    }

    private async Task Write( string command, CancellationToken cancellation )
    {
        if ( _child.HasExited )
        {
            throw new BaselineAborted( "Virtual input helper exited; inspect its retained trace." );
        }

        await _child
            .StandardInput.WriteLineAsync( command.AsMemory( ), cancellation )
            .ConfigureAwait( false );

        await _child
            .StandardInput.FlushAsync( cancellation )
            .ConfigureAwait( false );
    }

    public async Task Send( string command, CancellationToken cancellation = default )
    {
        _requireAlive( );
        await _guard
            .Send( command, cancellation )
            .ConfigureAwait( false );
    }

    internal Task Calibrate( string command, CancellationToken cancellation ) => Write( command, cancellation );

    public Task Motion( string command, CancellationToken cancellation = default ) => _flow.Send( command, cancellation );

    public JsonObject InjectionReceipt( ) => _flow.Receipt( );

    public void ResetMotion( ) => _flow.Reset( );

    public async Task<double> Barrier( CancellationToken cancellation = default )
    {
        var label = ProtocolNames.Smtool +
                    Interlocked
                        .Increment( ref _barrier )
                        .ToString( CultureInfo.InvariantCulture );

        await Write( LocalNames.Barrier + label, cancellation )
            .ConfigureAwait( false );

        var start = Stopwatch.GetTimestamp( );
        var deadline = TimeSpan.FromSeconds( _flow.BarrierSeconds );
        while ( Stopwatch.GetElapsedTime( start ) < deadline )
        {
            cancellation.ThrowIfCancellationRequested( );
            _requireAlive( );
            if ( _child.HasExited )
            {
                throw new BaselineAborted( "Virtual input helper exited before its barrier acknowledgement." );
            }

            if ( File.Exists( _log ) )
            {
                var match = Regex.Match( File.ReadAllText( _log ), $@"(?m)^{label} (\d+)\r?$" );
                if ( match.Success )
                {
                    return long.Parse( match.Groups[1].Value, CultureInfo.InvariantCulture ) / 1e6 % 86400;
                }
            }

            await Task
                .Delay( 10, cancellation )
                .ConfigureAwait( false );
        }

        throw new PointerBarrierTimeout( "Pointer barrier was not acknowledged within its 3–10 second budget." );
    }

    public async ValueTask DisposeAsync( )
    {
        if ( _disposed )
        {
            return;
        }

        try
        {
            if ( !_child.HasExited )
            {
                using var release = new CancellationTokenSource( TimeSpan.FromSeconds( 1 ) );
                foreach ( var command in new[] { "mods none", "up", "up middle", "up right" } )
                {
                    await Write( command, release.Token )
                        .ConfigureAwait( false );
                }
            }
        }
        catch ( Exception error ) when ( error is IOException or OperationCanceledException or BaselineAborted )
        {
            // The native helper also releases every held input on EOF or signal.
        }
        finally
        {
            _child.StandardInput.Close( );
            try
            {
                await _child
                    .WaitForExitAsync( )
                    .WaitAsync( TimeSpan.FromSeconds( 1 ) )
                    .ConfigureAwait( false );
            }
            catch ( TimeoutException )
            {
                // The parent performs token-authorized group cleanup only after this EOF grace window.
            }

            _disposed = true;
        }
    }
}

file static class LocalNames
{
    internal const string Barrier = "barrier ";
}
