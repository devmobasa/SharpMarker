using System.Buffers.Binary;
using System.Net.Sockets;
using SharpMarker.Config.Storage;
using SharpMarker.Foundation;

namespace SharpMarker.Services;

/// <summary>A private socket addresses the lock holder directly, without PID files or toggle signals.</summary>
internal sealed partial class ActivationListener : IDisposable
{
    private readonly Socket _listener = new( AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified );

    private readonly CancellationTokenSource _stop = new( );

    /// <summary>How long a client keeps connecting to a holder that is still starting.</summary>
    private static readonly TimeSpan StartupBudget = TimeSpan.FromSeconds( 10 );

    /// <summary>How long a holder that accepted the connection has to acknowledge the request.</summary>
    private static readonly TimeSpan ReplyBudget = TimeSpan.FromSeconds( 3 );

    private readonly bool _daemon;

    private Action<ControlRequest>? _control;

    private Action<ControlRequest>? _refused;

    private Task _work = Task.CompletedTask;

    private readonly string _path;

    private readonly Microsoft.Win32.SafeHandles.SafeFileHandle? _profile;

    internal ActivationListener( string directory, bool daemon )
    {
        if ( !OperatingSystem.IsLinux( ) )
        {
            throw new PlatformNotSupportedException( "The activation endpoint requires Linux." );
        }

        _daemon = daemon;
        _path = Path.Combine( directory, LocalNames.ActivationSock );
        try
        {
            File.Delete( _path ); // Only the current lock holder can retire the previous endpoint.
            _profile = NativeFiles.OpenDirectory( NativeFiles.ResolvePath( directory ) );

            // Resolve the same private inode through a short descriptor path, even for long UTF-8 profiles.
            _listener.Bind( Endpoint( _profile ) );
            File.SetUnixFileMode( _path, UnixFileMode.UserRead | UnixFileMode.UserWrite );
            if ( !daemon )
            {
                // An active instance only answers that it is running, which needs nothing from its startup.
                Listen( );
            }
        }
        catch
        {
            _listener.Dispose( );
            _profile?.Dispose( );
            _stop.Dispose( );

            throw;
        }
    }

    private long _lastFailure;

    private Action<Exception> _report = error => Console.Error.WriteLine( "Activation request failed: " + error );

    internal void Ready( Action<ControlRequest> control, Action<Exception>? report = null, Action<CommandHistoryRequest>? diagnostics = null,
        Action<ControlRequest>? refused = null )
    {
        if ( report is not null )
        {
            _report = report;
        }

        if ( !_daemon || Interlocked.CompareExchange( ref _control, control, null ) is not null )
        {
            return;
        }

        _diagnostics = diagnostics;
        _refused = refused;

        // A daemon listens only once it can act. Until then its bound endpoint refuses connections and clients retry within their startup
        // budget, so a request sent while the daemon starts is delivered when it is ready instead of being accepted and then dropped.
        Listen( );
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
                var now = System.Diagnostics.Stopwatch.GetTimestamp( );
                if ( _lastFailure == 0 || System.Diagnostics.Stopwatch.GetElapsedTime( _lastFailure, now ) >= TimeSpan.FromSeconds( 5 ) )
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

        using var deadline = CancellationTokenSource.CreateLinkedTokenSource( _stop.Token );
        deadline.CancelAfter( TimeSpan.FromSeconds( 2 ) );
        // The whole frame arrives under the deadline before anything is posted: a truncated one changes nothing.
        var first = new byte[1];
        if ( !await ReceiveAll( client, first, deadline.Token ).ConfigureAwait( false ) )
        {
            return;
        }

        if ( first[0] == CommandHistoryProtocol.Request )
        {
            await ServeDiagnostics( client, daemon, deadline.Token ).ConfigureAwait( false );

            return;
        }

        var request = await ReadFrame( client, first[0], deadline.Token )
            .ConfigureAwait( false );

        if ( request is not { } complete )
        {
            return;
        }

        if ( daemon && complete.Control == DaemonControl.ExecuteCommand && !DaemonCommands.IsCommand( complete.CommandName ) )
        {
            _refused?.Invoke( complete );
            await client
                .SendAsync( new byte[] { RejectedCommand }, SocketFlags.None, deadline.Token )
                .ConfigureAwait( false );

            return;
        }

        if ( daemon )
        {
            _control!( complete );
        }

        await client
            .SendAsync( new byte[] { daemon ? ( byte ) complete.Control : ( byte ) 'A' }, SocketFlags.None, deadline.Token )
            .ConfigureAwait( false );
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

    internal static bool Request( string directory, ControlRequest request, Action? waiting = null )
    {
        using var budget = new CancellationTokenSource( StartupBudget );

        return RequestAsync( directory, request, budget, waiting )
            .GetAwaiter( )
            .GetResult( );
    }

    /// <returns><see langword="false"/> at once when no process holds the profile lock, so no instance can answer.</returns>
    /// <remarks>
    /// Connecting is retried while the holder may still be starting, but never once a byte is written: a resent request could act twice.
    /// Partial writes are finished instead.
    /// </remarks>
    private static async Task<bool> RequestAsync( string directory, ControlRequest request, CancellationTokenSource budget, Action? waiting )
    {
        var lockPath = Path.Combine( directory, DaemonInstance.LockFileName );
        while ( true )
        {
            if ( !NativeFiles.IsLocked( lockPath ) )
            {
                return false;
            }

            if ( await ConnectAsync( directory, budget.Token )
                    .ConfigureAwait( false ) is not { } client )
            {
                // The holder may still be starting. Retry only within the startup budget: once it is spent, the delay below ends the
                // request as unanswered, also when the last connect failed just as the budget ran out.
                waiting?.Invoke( );
                await Task
                    .Delay( 25, budget.Token )
                    .ConfigureAwait( false );

                continue;
            }

            using ( client )
            {
                // A holder accepts connections once it can act, so the rest of the request has its own short reply budget.
                budget.CancelAfter( ReplyBudget );
                try
                {
                    return await Exchange( client, request, budget.Token )
                        .ConfigureAwait( false );
                }
                catch ( SocketException error )
                {
                    // Written bytes are never sent again, so a connection lost now ends the request unanswered.
                    var message = RequestFailure( request, "The running Wayscriber instance closed its request unanswered." );

                    throw new InvalidOperationException( message, error );
                }
            }
        }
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

        if ( received == 1 && reply[0] == ( byte ) request.Control )
        {
            return true;
        }

        throw new InvalidOperationException( received == 1 && reply[0] == ( byte ) 'A'
            ? "A Wayscriber active instance is already running in this state profile."
            : RequestFailure( request, "The running Wayscriber instance did not acknowledge its request." ) );
    }

    private static UnixDomainSocketEndPoint Endpoint( Microsoft.Win32.SafeHandles.SafeFileHandle profile ) =>
        new( LocalNames.ProcSelfFd + profile.DangerousGetHandle( ) + LocalNames.PathNamesActivationSock );

    public void Dispose( )
    {
        _stop.Cancel( );
        _listener.Dispose( );
        try
        {
            _work
                .GetAwaiter( )
                .GetResult( );
        }
        finally
        {
            File.Delete( _path );
            _profile?.Dispose( );
            _stop.Dispose( );
        }
    }
}

file static class LocalNames
{
    internal const string ActivationSock = "activation.sock";

    internal const string PathNamesActivationSock = "/activation.sock";

    internal const string ProcSelfFd = "/proc/self/fd/";
}
