using System.Buffers.Binary;
using System.Net.Sockets;
using System.Text.Json;
using Wayscriber.Config.Storage;
using Wayscriber.Foundation;

namespace Wayscriber.Services;

internal sealed partial class ActivationListener
{
    private Action<CommandHistoryRequest>? _diagnostics;

    private async Task ServeDiagnostics( Socket client, FailureGuard<Socket> ownership, bool daemon, CancellationToken reading )
    {
        var header = new byte[CommandHistoryProtocol.HeaderBytes];
        if ( !await ReceiveAll( client, header, reading )
                 .ConfigureAwait( false ) )
        {
            return;
        }

        _stop.Token.ThrowIfCancellationRequested( );
        reading.ThrowIfCancellationRequested( );

        _remoteReplies.RemoveAll( static reply => reply.IsCompleted );
        if ( _remoteReplies.Count >= RemoteFrame.MaximumClients )
        {
            return;
        }

        // Wait for the owner off the accept loop so slow diagnostics never delay hotkey control requests.
        _remoteReplies.Add( ReplyToDiagnostics( client, daemon, header[0], header[1], _dispatchClock, _stop.Token ) );
        ownership.Keep( );
    }

    private async Task ReplyToDiagnostics( Socket client, bool daemon, byte version, byte operation, TimeProvider? clock, CancellationToken stop )
    {
        using var connection = client;
        using var budget = clock is null ? new CancellationTokenSource( ClientBudget ) : new CancellationTokenSource( ClientBudget, clock );
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource( stop, budget.Token );
        try
        {
            var response = new ReceivedCommandsReport( daemon ? ReceivedCommandsState.Unsupported : ReceivedCommandsState.DaemonNotRunning, [] );
            if ( daemon && version == CommandHistoryProtocol.Version && operation <= CommandHistoryProtocol.Shortcut && _diagnostics is { } ask )
            {
                var request = new CommandHistoryRequest( operation == CommandHistoryProtocol.Clear,
                    operation == CommandHistoryProtocol.Performance, operation == CommandHistoryProtocol.Shortcut );
                ask( request );
                response = await AnswerOrTimeout( request, deadline.Token ).ConfigureAwait( false );
            }

            var payload = JsonSerializer.SerializeToUtf8Bytes( response, DaemonJson.Default.ReceivedCommandsReport );
            if ( payload.Length > CommandHistoryProtocol.MaximumReplyBytes )
            {
                return;
            }

            var size = new byte[CommandHistoryProtocol.LengthBytes];
            BinaryPrimitives.WriteInt32LittleEndian( size, payload.Length );
            await SendAll( client, size, deadline.Token ).ConfigureAwait( false );
            await SendAll( client, payload, deadline.Token ).ConfigureAwait( false );
        }
        catch ( Exception error ) when ( error is OperationCanceledException or IOException or SocketException or ObjectDisposedException )
        {
            // A disconnected or cancelled diagnostics client no longer needs its reply.
        }
    }

    /// <summary>The owner's answer, or a timeout after the client's own deadline, so a busy owner never leaves handlers waiting.</summary>
    private static async Task<ReceivedCommandsReport> AnswerOrTimeout( CommandHistoryRequest request, CancellationToken stop )
    {
        try
        {
            return await request.Answer
                .WaitAsync( DaemonCommandHistory.Deadline, stop )
                .ConfigureAwait( false );
        }
        catch ( TimeoutException )
        {
            return new( ReceivedCommandsState.Timeout, [] );
        }
    }

    internal static async Task<ReceivedCommandsReport> ReadHistoryAsync( string directory, bool clear, CancellationToken stop,
        bool performanceOnly = false, bool shortcutOnly = false )
    {
        if ( !OperatingSystem.IsLinux( ) || !NativeFiles.IsLocked( Path.Combine( directory, DaemonInstance.LockFileName ) ) )
        {
            return new( ReceivedCommandsState.DaemonNotRunning, [] );
        }

        using var deadline = CancellationTokenSource.CreateLinkedTokenSource( stop );
        deadline.CancelAfter( DaemonCommandHistory.Deadline );
        try
        {
            using var client = await ConnectAsync( directory, deadline.Token ).ConfigureAwait( false );
            if ( client is null )
            {
                return new( ReceivedCommandsState.Unsupported, [] );
            }

            byte[] request =
            [
                CommandHistoryProtocol.Request, CommandHistoryProtocol.Version, Operation( clear, performanceOnly, shortcutOnly )
            ];
            await SendAll( client, request, deadline.Token )
                .ConfigureAwait( false );

            return await ReceiveHistory( client, deadline.Token ).ConfigureAwait( false );
        }
        catch ( OperationCanceledException ) when ( !stop.IsCancellationRequested )
        {
            return new( ReceivedCommandsState.Timeout, [] );
        }
        catch ( SocketException )
        {
            // An older listener closes an unknown request byte, sometimes with ECONNRESET because it did not consume the version bytes.
            return new( ReceivedCommandsState.Unsupported, [] );
        }
        catch ( Exception error ) when ( error is IOException or UnauthorizedAccessException or JsonException or InvalidOperationException )
        {
            return new( ReceivedCommandsState.Failed, [] );
        }
    }

    private static byte Operation( bool clear, bool performanceOnly, bool shortcutOnly )
    {
        if ( shortcutOnly )
        {
            return CommandHistoryProtocol.Shortcut;
        }

        if ( performanceOnly )
        {
            return CommandHistoryProtocol.Performance;
        }

        return clear ? CommandHistoryProtocol.Clear : CommandHistoryProtocol.Read;
    }

    private static async Task<ReceivedCommandsReport> ReceiveHistory( Socket client, CancellationToken stop )
    {
        var size = new byte[CommandHistoryProtocol.LengthBytes];
        if ( !await ReceiveAll( client, size, stop ).ConfigureAwait( false ) )
        {
            return new( ReceivedCommandsState.Unsupported, [] );
        }

        var length = BinaryPrimitives.ReadInt32LittleEndian( size );
        if ( length is <= 0 or > CommandHistoryProtocol.MaximumReplyBytes )
        {
            return new( ReceivedCommandsState.Failed, [] );
        }

        var payload = new byte[length];
        if ( !await ReceiveAll( client, payload, stop ).ConfigureAwait( false ) )
        {
            return new( ReceivedCommandsState.Failed, [] );
        }

        var report = JsonSerializer.Deserialize( payload, DaemonJson.Default.ReceivedCommandsReport );
        if ( report is null || report.Entries.IsDefault || report.Entries.Length > ReceivedCommandRing.Capacity || report.Performance is { IsValid: false } )
        {
            return new( ReceivedCommandsState.Failed, [] );
        }

        return report;
    }

    private static async Task SendAll( Socket client, ReadOnlyMemory<byte> buffer, CancellationToken stop )
    {
        while ( !buffer.IsEmpty )
        {
            var sent = await client.SendAsync( buffer, SocketFlags.None, stop ).ConfigureAwait( false );
            if ( sent == 0 )
            {
                throw new IOException( "The activation client closed its reply." );
            }

            buffer = buffer[sent..];
        }
    }
}

internal static class CommandHistoryProtocol
{
    // '?' was never an activation or drawing control. An old daemon rejects it before reading the version or clear flag.
    internal const byte Request = ( byte ) '?';

    internal const byte Version = 1;

    internal const byte Read = 0;

    internal const byte Clear = 1;

    internal const byte Performance = 2;

    internal const byte Shortcut = 3;

    internal const int HeaderBytes = 2;

    internal const int LengthBytes = 4;

    internal const int MaximumReplyBytes = 64 * 1024;
}
