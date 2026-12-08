using System.Buffers.Binary;
using System.Diagnostics;
using System.Net.Sockets;
using System.Text;
using SharpMarker.Config.Storage;
using SharpMarker.Foundation;

namespace SharpMarker.Services;

/// <summary>A private socket addresses the lock holder directly, without PID files or toggle signals.</summary>
internal sealed partial class ActivationListener
{
    private const byte StoppingReply = ( byte ) 'X';

    private const byte ActiveOnlyReply = ( byte ) 'A';

    /// <summary>How long a connected Stop client waits for the daemon to dispatch Stop and close its endpoint.</summary>
    private static readonly TimeSpan StopReplyBudget = TimeSpan.FromSeconds( 60 );

    private readonly Socket _listener = new( AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified );

    private readonly CancellationTokenSource _stop = new( );

    private readonly TaskCompletionSource _endpointClosed = new( TaskCreationOptions.RunContinuationsAsynchronously );

    /// <summary>How long a client keeps connecting to a holder that is still starting.</summary>
    private static readonly TimeSpan StartupBudget = TimeSpan.FromSeconds( 10 );

    /// <summary>How long a holder that accepted the connection has to acknowledge the request.</summary>
    private static readonly TimeSpan ReplyBudget = TimeSpan.FromSeconds( 3 );

    private static readonly TimeSpan ClientBudget = TimeSpan.FromSeconds( 2 );

    private readonly bool _daemon;

    private Func<ControlRequest, ControlDispatchDeadline, Task<bool>>? _control;

    private TimeProvider? _dispatchClock;

    private Action<ControlRequest>? _refused;

    private Task? _work;

    private readonly string _path;

    private readonly Microsoft.Win32.SafeHandles.SafeFileHandle? _profile;

    internal ActivationListener( string directory, bool daemon )
    {
        if ( !OperatingSystem.IsLinux( ) )
        {
            throw new PlatformNotSupportedException( "The activation endpoint requires Linux." );
        }

        _daemon = daemon;
        _path = DaemonInstance.ActivationPath( directory );
        var bound = false;
        try
        {
            File.Delete( _path ); // Only the current lock holder can retire the previous endpoint.
            _profile = NativeFiles.OpenDirectory( NativeFiles.ResolvePath( directory ) );

            // Resolve the same private inode through a short descriptor path, even for long UTF-8 profiles.
            _listener.Bind( Endpoint( _profile ) );
            bound = true;
            File.SetUnixFileMode( _path, UnixFileMode.UserRead | UnixFileMode.UserWrite );
        }
        catch
        {
            _listener.Dispose( );
            _profile?.Dispose( );
            _stop.Dispose( );

            if ( bound )
            {
                File.Delete( _path );
            }

            throw;
        }
    }

    private long _lastFailure;

    private Action<Exception> _report = ReportFailure;

    private static void ReportFailure( Exception error )
    {
        // A stalled listener must never hold the application's logger or the synchronized Console.Error writer.
        using var stderr = Console.OpenStandardError( );
        var message = Encoding.UTF8.GetBytes( $"Activation request failed: {error}{Environment.NewLine}" );
        stderr.Write( message );
    }

    internal void Ready( Func<ControlRequest, ControlDispatchDeadline, Task<bool>> control, Action<Exception>? report = null,
        Action<CommandHistoryRequest>? diagnostics = null, Action<ControlRequest>? refused = null, TimeProvider? dispatchClock = null,
        Func<RemoteCommandRequest, CancellationToken, Task<RemoteCommandReply>>? remote = null )
    {
        _remote = remote;

        if ( report is not null )
        {
            _report = report;
        }

        if ( !_daemon )
        {
            ListenForActiveInstance( );

            return;
        }

        if ( Interlocked.CompareExchange( ref _control, control, null ) is not null )
        {
            return;
        }

        _diagnostics = diagnostics;
        _refused = refused;
        _dispatchClock = dispatchClock;

        // A daemon listens only once it can act. Until then its bound endpoint refuses connections and clients retry within their startup
        // budget, so a request sent while the daemon starts is delivered when it is ready instead of being accepted and then dropped.
        Listen( );
    }

    internal void ListenForActiveInstance( )
    {
        if ( !_daemon && _work is null )
        {
            Listen( );
        }
    }

    private void Listen( )
    {
        _listener.Listen( 8 );
        _work = Serve( _daemon );
    }

    private async Task Serve( bool daemon )
    {
        while ( !_stop.IsCancellationRequested )
        {
            try
            {
                using var client = await _listener
                    .AcceptAsync( _stop.Token )
                    .ConfigureAwait( false );

                await ServeClient( client, daemon )
                    .ConfigureAwait( false );
            }
            catch ( Exception error ) when ( _stop.IsCancellationRequested &&
                                             error is OperationCanceledException or ObjectDisposedException or SocketException )
            {
                return;
            }
            catch ( OperationCanceledException )
            {
                // A client that does not finish its request does not end the accept loop.
            }
            catch ( Exception error ) when ( !IsOutOfMemory( error ) )
            {
                var now = Stopwatch.GetTimestamp( );
                if ( _lastFailure == 0 || Stopwatch.GetElapsedTime( _lastFailure, now ) >= TimeSpan.FromSeconds( 5 ) )
                {
                    _lastFailure = now;
                    _report( error );
                }

                try
                {
                    await Task
                        .Delay( 100, _stop.Token )
                        .ConfigureAwait( false );
                }
                catch ( OperationCanceledException ) when ( _stop.IsCancellationRequested )
                {
                    return;
                }
            }
        }
    }

    private async Task ServeClient( Socket client, bool daemon )
    {
        if ( !LocalSocketPeer.SameUser( client ) )
        {
            return;
        }

        var clock = _dispatchClock;
        var started = clock?.GetTimestamp( ) ?? 0;
        using var deadline = clock is null ? new CancellationTokenSource( ClientBudget ) : new CancellationTokenSource( ClientBudget, clock );
        using var reading = CancellationTokenSource.CreateLinkedTokenSource( deadline.Token, _stop.Token );

        // The whole frame arrives under the deadline before anything is posted: a truncated one changes nothing.
        var first = new byte[1];
        if ( !await ReceiveAll( client, first, reading.Token )
                .ConfigureAwait( false ) )
        {
            return;
        }

        if ( first[0] == RemoteFrame.Request )
        {
            await ServeRemote( client, reading.Token ).ConfigureAwait( false );

            return;
        }

        if ( first[0] == CommandHistoryProtocol.Request )
        {
            await ServeDiagnostics( client, daemon, reading.Token, deadline.Token )
                .ConfigureAwait( false );

            return;
        }

        var request = await ReadFrame( client, first[0], reading.Token )
            .ConfigureAwait( false );

        if ( request is not { } complete )
        {
            return;
        }

        _stop.Token.ThrowIfCancellationRequested( );
        reading.Token.ThrowIfCancellationRequested( );

        if ( daemon && complete.Control == DaemonControl.ExecuteCommand && !DaemonCommands.IsCommand( complete.CommandName ) )
        {
            _refused?.Invoke( complete );
            await client
                .SendAsync( new byte[] { RejectedCommand }, SocketFlags.None, deadline.Token )
                .ConfigureAwait( false );

            return;
        }

        var waitForClose = clock is not null && complete.Control == DaemonControl.Stop;
        var dispatchDeadline = new ControlDispatchDeadline( deadline.Token, clock, started, ClientBudget );

        var reply = await ReplyFor( complete, daemon, dispatchDeadline, waitForClose )
            .ConfigureAwait( false );

        // A claimed Stop must be acknowledged even if closing the endpoint outlasts the dispatch deadline.
        await client
            .SendAsync( new byte[] { reply }, SocketFlags.None, waitForClose ? CancellationToken.None : deadline.Token )
            .ConfigureAwait( false );
    }

    private async Task<byte> ReplyFor( ControlRequest request, bool daemon, ControlDispatchDeadline deadline, bool waitForClose )
    {
        if ( !daemon )
        {
            return ActiveOnlyReply;
        }

        var dispatched = await _control!( request, deadline )
            .WaitAsync( waitForClose ? CancellationToken.None : deadline.Token )
            .ConfigureAwait( false );

        if ( !dispatched )
        {
            return StoppingReply;
        }

        if ( waitForClose )
        {
            await _endpointClosed.Task
                .ConfigureAwait( false );
        }

        return ( byte ) request.Control;
    }

    private static bool IsOutOfMemory( Exception error ) => error is OutOfMemoryException ||
                                                            error is AggregateException aggregate && aggregate.InnerExceptions.Any( IsOutOfMemory ) ||
                                                            error.InnerException is { } inner && IsOutOfMemory( inner );

    /// <summary>The known request bytes; a held-drawing request carries the client's time in the 8 bytes after it.</summary>
    private static readonly byte[] Known =
    [
        ( byte ) DaemonControl.Show, ( byte ) DaemonControl.Toggle, ( byte ) DaemonControl.Stop,
        ( byte ) DaemonControl.ToggleFrozen, ( byte ) DaemonControl.TogglePassthrough, ( byte ) DaemonControl.DrawOn, ( byte ) DaemonControl.DrawOff,
        ( byte ) DaemonControl.DrawToggle, ( byte ) DaemonControl.DrawStroke, ( byte ) DaemonControl.ExecuteCommand
    ];

    /// <summary>One complete request, or null when the bytes are unknown or the client leaves before its frame is whole.</summary>
    private static async Task<ControlRequest?> ReadFrame( Socket client, byte first, CancellationToken deadline )
    {
        var frame = new byte[TimedFrameBytes];
        frame[0] = first;
        if ( !Known.Contains( first ) )
        {
            return null;
        }

        var control = ( DaemonControl ) frame[0];
        if ( control == DaemonControl.ExecuteCommand )
        {
            return await ReadCommand( client, deadline )
                .ConfigureAwait( false );
        }

        if ( !ControlRequest.CarriesTime( control ) )
        {
            return new( control, 0 );
        }

        return await ReceiveAll( client, frame.AsMemory( 1 ), deadline )
            .ConfigureAwait( false )
            ? new( control, BinaryPrimitives.ReadInt64LittleEndian( frame.AsSpan( 1 ) ) )
            : null;
    }

    private static async Task<bool> ReceiveAll( Socket client, Memory<byte> buffer, CancellationToken deadline )
    {
        while ( buffer.Length > 0 )
        {
            var received = await client
                .ReceiveAsync( buffer, SocketFlags.None, deadline )
                .ConfigureAwait( false );

            if ( received == 0 )
            {
                return false;
            }

            buffer = buffer[received..];
        }

        return true;
    }

    internal static bool Request( string directory, ControlRequest request, Action? waiting, TimeSpan? stopReplyBudget )
    {
        using var budget = new CancellationTokenSource( StartupBudget );

        return RequestAsync( directory, request, budget, waiting, stopReplyBudget ?? StopReplyBudget )
            .GetAwaiter( )
            .GetResult( );
    }

    /// <returns><see langword="false"/> at once when no process holds the profile lock, so no instance can answer.</returns>
    /// <remarks>
    /// Connecting is retried while the holder may still be starting, but never once a byte is written: a resent request could act twice.
    /// Partial writes are finished instead.
    /// </remarks>
    private static async Task<bool> RequestAsync( string directory, ControlRequest request, CancellationTokenSource budget, Action? waiting,
        TimeSpan stopReplyBudget )
    {
        using var client = await ConnectWhileStarting( directory, budget.Token, clock: null, waiting )
            .ConfigureAwait( false );

        if ( client is null )
        {
            return false;
        }

        using var stopReply = request.Control == DaemonControl.Stop ? new CancellationTokenSource( stopReplyBudget ) : null;
        if ( stopReply is null )
        {
            budget.CancelAfter( ReplyBudget );
        }

        try
        {
            return await Exchange( client, request, stopReply?.Token ?? budget.Token )
                .ConfigureAwait( false );
        }
        catch ( SocketException error )
        {
            // Written bytes are never sent again, so a connection lost now ends the request unanswered.
            var message = RequestFailure( request, "The running Wayscriber instance closed its request unanswered." );

            throw new InvalidOperationException( message, error );
        }
    }

    private static readonly TimeSpan StartupRetryInterval = TimeSpan.FromMilliseconds( 25 );

    private static async Task<Socket?> ConnectWhileStarting( string directory, CancellationToken stop, TimeProvider? clock, Action? waiting = null )
    {
        var lockPath = Path.Combine( directory, DaemonInstance.LockFileName );
        while ( NativeFiles.IsLocked( lockPath ) )
        {
            var client = await ConnectAsync( directory, stop ).ConfigureAwait( false );
            if ( client is not null )
            {
                return client;
            }

            waiting?.Invoke( );
            var retry = clock is null ? Task.Delay( StartupRetryInterval, stop ) : Task.Delay( StartupRetryInterval, clock, stop );

            await retry.ConfigureAwait( false );
        }

        return null;
    }

    private static async Task<Socket?> ConnectAsync( string directory, CancellationToken stop )
    {
        var client = new Socket( AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified );
        using var guard = new FailureGuard<Socket>( client );
        try
        {
            using var profile = NativeFiles.OpenDirectory( NativeFiles.ResolvePath( directory ) );
            await client
                .ConnectAsync( Endpoint( profile ), stop )
                .ConfigureAwait( false );

            if ( !LocalSocketPeer.SameUser( client ) )
            {
                throw new InvalidOperationException( "The activation endpoint belongs to another user." );
            }
        }
        catch ( SocketException )
        {
            // No daemon answers there: the guard closes the socket.
            return null;
        }

        guard.Keep( );

        return client;
    }

    private static async Task<bool> Exchange( Socket client, ControlRequest request, CancellationToken stop )
    {
        var frame = WriteFrame( request );

        for ( var sent = 0; sent < frame.Length; )
        {
            sent += await client
                .SendAsync( frame.AsMemory( sent ), SocketFlags.None, stop )
                .ConfigureAwait( false );
        }

        var reply = new byte[1];
        var received = await client
            .ReceiveAsync( reply, SocketFlags.None, stop )
            .ConfigureAwait( false );

        return ReadReply( received == 1 ? reply[0] : null, request );
    }

    internal static bool ReadReply( byte? reply, ControlRequest request )
    {
        if ( reply == ( byte ) request.Control )
        {
            return true;
        }

        if ( reply == StoppingReply )
        {
            throw new DaemonControlRefusedException( DaemonControlRefusal.Stopping,
                "The running Wayscriber instance is closing. Try again after it exits." );
        }

        if ( reply == ActiveOnlyReply )
        {
            throw new DaemonControlRefusedException( DaemonControlRefusal.ActiveOnly,
                "A Wayscriber active instance is already running in this state profile." );
        }

        throw new InvalidOperationException( RequestFailure( request, "The running Wayscriber instance did not acknowledge its request." ) );
    }

    private static UnixDomainSocketEndPoint Endpoint( Microsoft.Win32.SafeHandles.SafeFileHandle profile ) =>
        new( DaemonInstance.ActivationPath( $"{LocalNames.ProcSelfFd}{profile.DangerousGetHandle( )}" ) );

    internal Task Close( )
    {
        var finished = Task.WhenAll( _stop.CancelAsync( ), _work ?? Task.CompletedTask );
        _ = finished.ContinueWith( task =>
        {
            _ = task.Exception;
            _stop.Dispose( );
        }, CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default );

        try
        {
            _listener.Dispose( );
            File.Delete( _path );
            _endpointClosed.TrySetResult( );
        }
        finally
        {
            _endpointClosed.TrySetCanceled( );
            _profile?.Dispose( );
        }

        return finished;
    }
}

file static class LocalNames
{
    internal const string ProcSelfFd = "/proc/self/fd/";
}
