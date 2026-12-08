using System.Buffers.Binary;
using System.Net.Sockets;
using System.Text.Json;
using SharpMarker.Config.Storage;

namespace SharpMarker.Services;

internal sealed partial class ActivationListener
{
    private Func<RemoteCommandRequest, CancellationToken, Task<RemoteCommandReply>>? _remote;

    private async Task ServeRemote( Socket client, CancellationToken stop )
    {
        var request = await ReadRemote( client, RemoteCommandJson.Default.RemoteCommandRequest, RemoteFrame.MaximumRequestBytes, stop )
            .ConfigureAwait( false );

        var handler = _remote;
        var reply = new RemoteCommandReply( RemoteReplyCode.InvalidRequest );
        if ( IsValidRemoteRequest( request ) && handler is not null )
        {
            reply = await handler( request!, stop )
                .WaitAsync( stop )
                .ConfigureAwait( false );
        }

        var payload = JsonSerializer.SerializeToUtf8Bytes( reply, RemoteCommandJson.Default.RemoteCommandReply );
        await SendRemote( client, payload, RemoteFrame.MaximumReplyBytes, stop )
            .ConfigureAwait( false );
    }

    private static bool IsValidRemoteRequest( RemoteCommandRequest? request ) => request switch
    {
        { Kind: RemoteRequestKind.Command, Command.Length: > 0 } => Enum.IsDefined( request.Origin ),
        { Kind: RemoteRequestKind.ListCommands, Command: null, Value: null } => true,
        _ => false
    };

    internal static async Task<RemoteCommandReply> RequestRemoteAsync( string directory, RemoteCommandRequest request, TimeProvider clock,
        CancellationToken stop )
    {
        if ( !OperatingSystem.IsLinux( ) || !NativeFiles.IsLocked( Path.Combine( directory, DaemonInstance.LockFileName ) ) )
        {
            return new( RemoteReplyCode.NotRunning );
        }

        var payload = JsonSerializer.SerializeToUtf8Bytes( request, RemoteCommandJson.Default.RemoteCommandRequest );
        if ( payload.Length > RemoteFrame.MaximumRequestBytes )
        {
            return new( RemoteReplyCode.InvalidRequest );
        }

        using var budget = new CancellationTokenSource( StartupBudget, clock );
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource( stop, budget.Token );
        try
        {
            using var client = await ConnectWhileStarting( directory, deadline.Token, clock )
                .ConfigureAwait( false );

            if ( client is null )
            {
                return new( RemoteReplyCode.NotRunning );
            }

            return await ExchangeRemote( client, payload, deadline.Token )
                .ConfigureAwait( false );
        }
        catch ( OperationCanceledException ) when ( !stop.IsCancellationRequested )
        {
            return new( RemoteReplyCode.Unavailable );
        }
        catch ( Exception error ) when ( error is IOException or SocketException or JsonException or UnauthorizedAccessException or InvalidOperationException )
        {
            return new( RemoteReplyCode.Unavailable );
        }
    }

    private static async Task<RemoteCommandReply> ExchangeRemote( Socket client, byte[] payload, CancellationToken stop )
    {
        await SendAll( client, new byte[] { RemoteFrame.Request }, stop )
            .ConfigureAwait( false );
        await SendRemote( client, payload, RemoteFrame.MaximumRequestBytes, stop )
            .ConfigureAwait( false );

        var reply = await ReadRemote( client, RemoteCommandJson.Default.RemoteCommandReply, RemoteFrame.MaximumReplyBytes, stop )
            .ConfigureAwait( false );

        return reply ?? new( RemoteReplyCode.Unavailable );
    }

    private static async Task<T?> ReadRemote<T>( Socket client, System.Text.Json.Serialization.Metadata.JsonTypeInfo<T> type, int limit,
        CancellationToken stop ) where T : class
    {
        var header = new byte[sizeof( int )];
        if ( !await ReceiveAll( client, header, stop ).ConfigureAwait( false ) )
        {
            return null;
        }

        var length = BinaryPrimitives.ReadInt32LittleEndian( header );
        if ( length <= 0 || length > limit )
        {
            return null;
        }

        var payload = new byte[length];
        if ( !await ReceiveAll( client, payload, stop ).ConfigureAwait( false ) )
        {
            return null;
        }

        return JsonSerializer.Deserialize( payload, type );
    }

    private static async Task SendRemote( Socket client, byte[] payload, int limit, CancellationToken stop )
    {
        if ( payload.Length > limit )
        {
            return;
        }

        var header = new byte[sizeof( int )];
        BinaryPrimitives.WriteInt32LittleEndian( header, payload.Length );
        await SendAll( client, header, stop ).ConfigureAwait( false );
        await SendAll( client, payload, stop ).ConfigureAwait( false );
    }
}

internal static class RemoteFrame
{
    internal const byte Request = ( byte ) 'R';

    internal const int MaximumRequestBytes = 16 * 1024;

    internal const int MaximumReplyBytes = 2 * 1024 * 1024;
}
