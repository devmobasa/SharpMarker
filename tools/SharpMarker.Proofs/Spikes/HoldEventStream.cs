using System.Net.Sockets;
using ConfigTokens = global::SharpMarker.Config;

namespace SharpMarker.Proofs.Spikes;

/// <summary>Private Hyprland event source; every readiness check is an echoed nonce, never a connection or time delay.</summary>
internal sealed class HoldEventStream : IDisposable
{
    private readonly Socket _socket = new( AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified );

    private StreamReader? _reader;

    public string? LastEvent { get; private set; }

    public async Task Connect( OwnedOverlay overlay, CancellationToken cancellation )
    {
        var path = overlay.Private( EnvironmentNames.XDGRUNTIMEDIR,
            Path.Combine( PathNames.Hypr, overlay.Environment[EnvironmentNames.HYPRLANDINSTANCESIGNATURE], PathNames.Socket2Sock ) );

        await _socket
            .ConnectAsync( new UnixDomainSocketEndPoint( path ), cancellation )
            .ConfigureAwait( false );

        _reader = new StreamReader( new NetworkStream( _socket, ownsSocket: false ) );
        await Ready( overlay, cancellation )
            .ConfigureAwait( false );
    }

    public async Task Ready( OwnedOverlay overlay, CancellationToken cancellation )
    {
        var marker = "wayscriber-hold-ready," +
                     Guid
                         .NewGuid( )
                         .ToString( ConfigTokens.GuidFormats.Compact );

        await overlay
            .Nested.Control( ["dispatch", $"hl.dsp.event(\"{marker}\")"], cancellation )
            .ConfigureAwait( false );

        await Expect( "custom>>" + marker, cancellation )
            .ConfigureAwait( false );
    }

    public async Task Expect( string expected, CancellationToken cancellation )
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource( cancellation );
        deadline.CancelAfter( TimeSpan.FromSeconds( 5 ) );
        var reader = _reader ?? throw new InvalidOperationException( "Event source not connected." );
        while ( await reader
                   .ReadLineAsync( deadline.Token )
                   .ConfigureAwait( false ) is { } line )
        {
            if ( line == expected )
            {
                LastEvent = line;

                return;
            }
        }

        throw new ProofFailure( "Event source closed before " + expected );
    }

    public async Task InjectEof( CancellationToken cancellation )
    {
        _socket.Shutdown( SocketShutdown.Receive );
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource( cancellation );
        deadline.CancelAfter( TimeSpan.FromSeconds( 5 ) );
        var reader = _reader ?? throw new InvalidOperationException( "Event source not connected." );
        while ( await reader
                   .ReadLineAsync( deadline.Token )
                   .ConfigureAwait( false ) is not null )
        {
            // Consume already buffered events; only an actual EOF acknowledges the injected transport failure.
        }

        LastEvent = "EOF (injected receive shutdown)";
    }

    public void Dispose( )
    {
        _reader?.Dispose( );
        _socket.Dispose( );
    }
}
