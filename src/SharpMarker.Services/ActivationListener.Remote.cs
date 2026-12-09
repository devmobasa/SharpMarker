using System.Buffers.Binary;
using System.Net.Sockets;
using System.Text.Json;
using SharpMarker.Config.Storage;
using SharpMarker.Foundation;

namespace SharpMarker.Services;

internal sealed partial class ActivationListener
{
    private static readonly TimeSpan StatusReplyBudget = TimeSpan.FromSeconds( 8 );

    private static readonly TimeSpan QuestionReplyGrace = TimeSpan.FromSeconds( 5 );

    private Func<RemoteCommandRequest, CancellationToken, Task<RemoteCommandReply>>? _remote;

    private readonly List<Task> _remoteReplies = [];

    private async Task StartRemote( Socket client, FailureGuard<Socket> ownership, CancellationToken reading )
    {
        var request = await ReadRemote( client, RemoteCommandJson.Default.RemoteCommandRequest, RemoteFrame.MaximumRequestBytes, reading )
            .ConfigureAwait( false );

        var handler = _remote;
        var clock = _dispatchClock;
        if ( request is null || !IsValidRemoteRequest( request ) || handler is null || clock is null )
        {
            return;
        }

        _remoteReplies.RemoveAll( static reply => reply.IsCompleted );
        if ( _remoteReplies.Count >= RemoteFrame.MaximumClients )
        {
            return;
        }

        // A submitted question can publish while the owner joins its writer during shutdown.
        var stop = request.Kind == RemoteRequestKind.Question ? CancellationToken.None : _stop.Token;
        _remoteReplies.Add( ReplyToRemote( client, request, handler, clock, stop ) );
        ownership.Keep( );
    }

    private async Task ReplyToRemote( Socket client, RemoteCommandRequest request,
        Func<RemoteCommandRequest, CancellationToken, Task<RemoteCommandReply>> handler, TimeProvider clock, CancellationToken stop )
    {
        using var connection = client;
        var replyBudget = request.Wait ? Timeout.InfiniteTimeSpan : ReplyTime( request );
        using var budget = new CancellationTokenSource( replyBudget, clock );
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource( stop, budget.Token );

        try
        {
            var disconnected = client.ReceiveAsync( new byte[1].AsMemory( ), SocketFlags.None, deadline.Token ).AsTask( );
            var reportsPending = request.Question is { Now: false, ReportPending: true };
            var pending = reportsPending ? new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously ) : null;
            if ( pending is not null )
            {
                request = request with { QuestionAccepted = ( ) => pending.TrySetResult( ) };
            }

            var answer = handler( request, deadline.Token );
            if ( pending is not null )
            {
                await ReportPending( client, pending.Task, answer, disconnected, clock ).ConfigureAwait( false );
            }

            await Task.WhenAny( answer, disconnected ).ConfigureAwait( false );
            if ( !answer.IsCompleted )
            {
                await disconnected.ConfigureAwait( false );

                return;
            }

            var reply = await answer.ConfigureAwait( false );
            var payload = JsonSerializer.SerializeToUtf8Bytes( reply, RemoteCommandJson.Default.RemoteCommandReply );
            if ( reply.AfterEndpointClosed )
            {
                await SendClosingReply( client, payload, clock ).ConfigureAwait( false );
            }
            else
            {
                using var send = request.Kind == RemoteRequestKind.Question ? new CancellationTokenSource( ClientBudget, clock ) : null;
                await SendRemote( client, payload, RemoteFrame.MaximumReplyBytes, send?.Token ?? deadline.Token )
                    .ConfigureAwait( false );
            }
        }
        catch ( Exception error ) when ( error is OperationCanceledException or IOException or SocketException or ObjectDisposedException )
        {
            // A disconnected client no longer needs its answer. The owner still retires any operation already started.
        }
        finally
        {
            await deadline.CancelAsync( ).ConfigureAwait( false );
        }
    }

    private static async Task ReportPending( Socket client, Task pending, Task answer, Task disconnected, TimeProvider clock )
    {
        await Task.WhenAny( pending, answer, disconnected ).ConfigureAwait( false );
        if ( !pending.IsCompletedSuccessfully || disconnected.IsCompleted )
        {
            return;
        }

        using var send = new CancellationTokenSource( ClientBudget, clock );
        var payload = JsonSerializer.SerializeToUtf8Bytes( new RemoteCommandReply( RemoteReplyCode.QuestionPending ),
            RemoteCommandJson.Default.RemoteCommandReply );
        await SendRemote( client, payload, RemoteFrame.MaximumReplyBytes, send.Token ).ConfigureAwait( false );
    }

    private async Task SendClosingReply( Socket client, byte[] payload, TimeProvider clock )
    {
        using var send = new CancellationTokenSource( ClientBudget, clock );
        await _endpointClosed.Task.WaitAsync( send.Token ).ConfigureAwait( false );
        await SendRemote( client, payload, RemoteFrame.MaximumReplyBytes, send.Token ).ConfigureAwait( false );
    }

    private async Task FinishServing( )
    {
        if ( _work is { } serving )
        {
            await serving.ConfigureAwait( false );
        }

        await Task.WhenAll( _remoteReplies ).ConfigureAwait( false );
    }

    private static TimeSpan ReplyTime( RemoteCommandRequest request ) => request.Kind == RemoteRequestKind.Status ? StatusReplyBudget : ReplyBudget;

    private static bool IsValidRemoteRequest( RemoteCommandRequest? request ) => request switch
    {
        { Kind: RemoteRequestKind.Command, Command.Length: > 0, Question: null } => Enum.IsDefined( request.Origin ),
        { Kind: RemoteRequestKind.ListCommands or RemoteRequestKind.Status, Command: null, Value: null, Wait: false, Question: null } => true,
        { Kind: RemoteRequestKind.Question, Command: null, Value: null, Wait: true, Question.IsValid: true } => Enum.IsDefined( request.Origin ),
        _ => false
    };

    internal static async Task<RemoteCommandReply> RequestRemoteAsync( string directory, RemoteCommandRequest request, TimeProvider clock,
        CancellationToken stop, Action? pending )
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

            return await RequestReply( client, request, payload, clock, stop, pending ).ConfigureAwait( false );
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

    private static async Task<RemoteCommandReply> RequestReply( Socket client, RemoteCommandRequest request, byte[] payload, TimeProvider clock,
        CancellationToken stop, Action? pending )
    {
        var question = request.Kind == RemoteRequestKind.Question ? request.Question : null;
        var budget = question is { IsValid: true } ? TimeSpan.FromSeconds( question.TimeoutSeconds ) + QuestionReplyGrace : CommandReplyBudget( request );
        using var replyTimeout = new CancellationTokenSource( budget, clock );
        using var reply = CancellationTokenSource.CreateLinkedTokenSource( stop, replyTimeout.Token );

        return await ExchangeRemote( client, payload, reply.Token, question is { Now: false, ReportPending: true }, pending )
            .ConfigureAwait( false );
    }

    private static TimeSpan CommandReplyBudget( RemoteCommandRequest request ) => request.Wait ? Timeout.InfiniteTimeSpan : ReplyTime( request );

    private static async Task<RemoteCommandReply> ExchangeRemote( Socket client, byte[] payload, CancellationToken stop, bool reportsPending, Action? pending )
    {
        await SendAll( client, new byte[] { RemoteFrame.Request }, stop )
            .ConfigureAwait( false );
        await SendRemote( client, payload, RemoteFrame.MaximumRequestBytes, stop )
            .ConfigureAwait( false );

        var reply = await ReadRemote( client, RemoteCommandJson.Default.RemoteCommandReply, RemoteFrame.MaximumReplyBytes, stop )
            .ConfigureAwait( false );
        if ( reportsPending && reply is { Code: RemoteReplyCode.QuestionPending } )
        {
            pending?.Invoke( );
            reply = await ReadRemote( client, RemoteCommandJson.Default.RemoteCommandReply, RemoteFrame.MaximumReplyBytes, stop )
                .ConfigureAwait( false );
        }

        return reply is null or { Code: RemoteReplyCode.QuestionPending } ? new( RemoteReplyCode.Unavailable ) : reply;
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

    internal const int MaximumClients = 16;

    internal const int MaximumReplyBytes = 2 * 1024 * 1024;
}
