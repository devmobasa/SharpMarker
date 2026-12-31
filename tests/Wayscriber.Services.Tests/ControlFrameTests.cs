using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Net.Sockets;
using System.Runtime.Versioning;
using Wayscriber.Services;
using Wayscriber.TestSupport;

namespace Wayscriber.Services.Tests;

/// <summary>
/// Each request is a command byte plus its payload: client time for held drawing, or a bounded command name. The listener posts a
/// request only once its whole frame arrived; a truncated frame or a client that leaves early changes nothing.
/// </summary>
[SupportedOSPlatform( "linux" )]
[Collection( ReceivedCommandSocketCollection.Name )]
[Trait( "Category", "Linux" )]
public sealed partial class ControlFrameTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory( "sm-control-frames-" );

    [Theory]
    [InlineData( ( byte ) 'A', DaemonControlRefusal.ActiveOnly )]
    [InlineData( ( byte ) 'X', DaemonControlRefusal.Stopping )]
    public void ControlReplyBytesPreserveTheRefusalReason( byte reply, DaemonControlRefusal refusal )
    {
        var request = new ControlRequest( DaemonControl.Toggle, 0 );

        var error = Assert.Throws<DaemonControlRefusedException>( ( ) => ActivationListener.ReadReply( reply, request ) );

        Assert.Equal( refusal, error.Refusal );
    }

    [Theory]
    [InlineData( DaemonControl.DrawOn, 123456789L )]
    [InlineData( DaemonControl.DrawOff, -5L )]
    [InlineData( DaemonControl.DrawToggle, 0L )]
    [InlineData( DaemonControl.DrawStroke, 0L )]
    public void DrawingRequestsArriveWithTheirClientTime( DaemonControl control, long time )
    {
        using var holder = DaemonInstance.TryAcquire( _root.FullName, daemon: true );
        var requests = new ConcurrentQueue<ControlRequest>( );
        holder!.RegisterRequests( requests.Enqueue );

        Assert.True( DaemonInstance.RequestControl( _root.FullName, control, time ) );

        var request = Assert.Single( requests );
        Assert.Equal( control, request.Control );
        Assert.Equal( ControlRequest.CarriesTime( control ) ? time : 0, request.ClientTime );
    }

    [Fact]
    public void AFrameSplitAcrossWritesIsReadWhole( )
    {
        using var holder = DaemonInstance.TryAcquire( _root.FullName, daemon: true );
        var requests = new ConcurrentQueue<ControlRequest>( );
        holder!.RegisterRequests( requests.Enqueue );
        using var client = Connect( );
        var frame = Frame( DaemonControl.DrawOff, 42 );

        client.Send( frame.AsSpan( 0, 1 ) );
        Thread.Sleep( 50 );
        client.Send( frame.AsSpan( 1, 3 ) );
        Thread.Sleep( 50 );
        client.Send( frame.AsSpan( 4 ) );

        var reply = new byte[1];
        Assert.Equal( 1, client.Receive( reply ) );
        Assert.Equal( ( byte ) DaemonControl.DrawOff, reply[0] );
        Assert.Equal( new ControlRequest( DaemonControl.DrawOff, 42 ), Assert.Single( requests ) );
    }

    [Fact]
    public void AClientThatLeavesBeforeItsFrameIsWholeChangesNothing( )
    {
        using var holder = DaemonInstance.TryAcquire( _root.FullName, daemon: true );
        var requests = new ConcurrentQueue<ControlRequest>( );
        holder!.RegisterRequests( requests.Enqueue );
        using ( var client = Connect( ) )
        {
            client.Send( Frame( DaemonControl.DrawOn, 7 )
                .AsSpan( 0, 5 ) );

            client.Shutdown( SocketShutdown.Send );
            Assert.Equal( 0, client.Receive( new byte[1] ) );
        }

        Assert.Empty( requests );
        Assert.True( DaemonInstance.RequestControl( _root.FullName, DaemonControl.Show ) );
        Assert.Equal( DaemonControl.Show, Assert.Single( requests )
            .Control );
    }

    [Fact]
    public async Task ARequestSentWhileTheDaemonStartsIsDeliveredOnceItCanAct( )
    {
        using var holder = DaemonInstance.TryAcquire( _root.FullName, daemon: true );
        var requests = new ConcurrentQueue<ControlRequest>( );
        var waiting = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );
        var sent = Task.Run( ( ) => DaemonInstance.RequestControl( _root.FullName, DaemonControl.Toggle, 0, null, ( ) => waiting.TrySetResult( ) ),
            TestContext.Current.CancellationToken );
        await waiting.Task.WaitAsync( TimeSpan.FromSeconds( 5 ), TestContext.Current.CancellationToken );

        // Longer than the listener's two-second frame deadline, which once also bounded the wait for startup and then dropped the request.
        await Task.Delay( 2500, TestContext.Current.CancellationToken );
        Assert.False( sent.IsCompleted );
        holder!.RegisterRequests( requests.Enqueue );

        Assert.True( await sent.WaitAsync( TimeSpan.FromSeconds( 5 ), TestContext.Current.CancellationToken ) );
        Assert.Equal( DaemonControl.Toggle, Assert.Single( requests )
            .Control );
    }

    [Fact]
    public async Task AFramedCommandWaitsForStartupAndDispatchesOnce( )
    {
        using var holder = DaemonInstance.TryAcquire( _root.FullName, daemon: true );
        var requests = new ConcurrentQueue<RemoteCommandRequest>( );
        var clock = new ManualTimeProvider( timers: ManualTimeProvider.TimerScheduling.Manual );
        var stop = TestContext.Current.CancellationToken;
        var timeout = TimeSpan.FromSeconds( 5 );
        var request = new RemoteCommandRequest( RemoteRequestKind.Command, "toggle_freeze" );

        var sent = DaemonInstance.RequestRemoteAsync( _root.FullName, request, clock, stop );
        Assert.True( SpinWait.SpinUntil( ( ) => clock.ArmedTimers( ).Count == 2 || sent.IsCompleted, timeout ) );
        Assert.False( sent.IsCompleted );
        holder!.RegisterDispatch( static ( _, _ ) => Task.FromResult( true ), TimeProvider.System, remote: ( command, _ ) =>
        {
            requests.Enqueue( command );

            return Task.FromResult( new RemoteCommandReply( RemoteReplyCode.Done ) );
        } );
        clock.Advance( TimeSpan.FromSeconds( 1 ) );

        Assert.Equal( RemoteReplyCode.Done, (await sent.WaitAsync( timeout, stop )).Code );
        Assert.Equal( request, Assert.Single( requests ) );
    }

    [Fact]
    public async Task ADaemonThatStopsBeforeItCanActIsReportedAsNotRunning( )
    {
        var holder = DaemonInstance.TryAcquire( _root.FullName, daemon: true );
        var waiting = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );
        var sent = Task.Run( ( ) => DaemonInstance.RequestControl( _root.FullName, DaemonControl.Toggle, 0, null, ( ) => waiting.TrySetResult( ) ),
            TestContext.Current.CancellationToken );

        await waiting.Task.WaitAsync( TimeSpan.FromSeconds( 5 ), TestContext.Current.CancellationToken );

        holder!.Dispose( );

        Assert.False( await sent.WaitAsync( TimeSpan.FromSeconds( 2 ), TestContext.Current.CancellationToken ) );
    }

    [Fact]
    public async Task ADispatchedStopIsAcknowledgedAfterTheEndpointCloses( )
    {
        using var holder = DaemonInstance.TryAcquire( _root.FullName, daemon: true );
        Assert.NotNull( holder );
        var entered = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );
        var dispatched = new TaskCompletionSource<bool>( TaskCreationOptions.RunContinuationsAsynchronously );
        holder.RegisterDispatch( ( _, _ ) =>
        {
            entered.SetResult( );

            return dispatched.Task;
        }, TimeProvider.System );

        var cancel = TestContext.Current.CancellationToken;
        var timeout = TimeSpan.FromSeconds( 5 );
        var replyProbe = TimeSpan.FromSeconds( 4 );
        var sent = Task.Run( ( ) => DaemonInstance.RequestControl( _root.FullName, DaemonControl.Stop ), cancel );
        await entered.Task.WaitAsync( timeout, cancel );
        dispatched.SetResult( true );

        await Assert.ThrowsAsync<TimeoutException>( ( ) => sent.WaitAsync( replyProbe, cancel ) );

        holder.CloseActivation( );
        var acknowledged = await sent.WaitAsync( timeout, cancel );

        Assert.False( File.Exists( Path.Combine( _root.FullName, "activation.sock" ) ) );
        Assert.True( acknowledged );
    }

    [Fact]
    public void AForwardedLaunchReportsAnExplicitStoppingRefusalWithoutResending( )
    {
        using var holder = DaemonInstance.TryAcquire( _root.FullName, daemon: true );
        Assert.NotNull( holder );
        var requests = new ConcurrentQueue<ControlRequest>( );
        holder.RegisterDispatch( ( request, _ ) =>
        {
            requests.Enqueue( request );
            holder.StopActivation( );

            return Task.FromResult( false );
        }, TimeProvider.System );

        var error = Record.Exception( ( ) => DaemonInstance.AcquireLeaseOrActivate( _root.FullName, active: true ) );

        Assert.Equal( DaemonControlRefusal.Stopping, Assert.IsType<DaemonControlRefusedException>( error ).Refusal );
        Assert.Equal( DaemonControl.Show, Assert.Single( requests ).Control );
    }

    [Fact]
    public async Task ClosingTheEndpointDoesNotWaitPastTheBudgetForAStalledErrorReporter( )
    {
        using var holder = DaemonInstance.TryAcquire( _root.FullName, daemon: true );
        Assert.NotNull( holder );
        var reporting = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );
        var release = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );
        holder.RegisterControls( _ => throw new IOException( "Injected activation failure." ), _ =>
        {
            reporting.SetResult( );
            release.Task.GetAwaiter( ).GetResult( );
        } );

        using var client = Connect( );
        var cancel = TestContext.Current.CancellationToken;
        var timeout = TimeSpan.FromSeconds( 5 );
        try
        {
            client.Send( new byte[] { ( byte ) DaemonControl.Show } );
            await reporting.Task.WaitAsync( timeout, cancel );
            var close = Task.Run( ( ) => Record.Exception( ( ) => holder.CloseActivation( TimeSpan.Zero ) ), cancel );
            var error = await close.WaitAsync( timeout, cancel );

            Assert.IsType<TimeoutException>( error );
            Assert.False( File.Exists( Path.Combine( _root.FullName, "activation.sock" ) ) );
            Assert.IsType<InvalidOperationException>( Record.Exception( ( ) => DaemonInstance.Acquire( _root.FullName ).Dispose( ) ) );
        }
        finally
        {
            release.TrySetResult( );
        }
    }

    [Fact]
    public void ActiveActivationAgainstALiveHolderDoesNotWaitForTheLockRetryBudget( )
    {
        using var holder = DaemonInstance.TryAcquire( _root.FullName, daemon: true );
        Assert.NotNull( holder );
        var requests = new ConcurrentQueue<ControlRequest>( );
        holder.RegisterRequests( requests.Enqueue );

        var elapsed = System.Diagnostics.Stopwatch.StartNew( );
        var next = DaemonInstance.AcquireLeaseOrActivate( _root.FullName, active: true );
        elapsed.Stop( );

        Assert.Null( next );
        Assert.Equal( DaemonControl.Show, Assert.Single( requests ).Control );
        Assert.True( elapsed.Elapsed < TimeSpan.FromMilliseconds( 500 ), $"Expected fast activation, took {elapsed.Elapsed}." );
    }

    [Fact]
    public void TryAcquireLeaseOnceReturnsNullImmediatelyWhenHeld( )
    {
        using var holder = DaemonInstance.Acquire( _root.FullName );

        var elapsed = System.Diagnostics.Stopwatch.StartNew( );
        var second = DaemonInstance.TryAcquireLeaseOnce( _root.FullName );
        elapsed.Stop( );

        Assert.Null( second );
        Assert.True( elapsed.Elapsed < TimeSpan.FromMilliseconds( 250 ), $"Expected immediate lock probe, took {elapsed.Elapsed}." );
    }

    [Fact]
    public async Task UnansweredDiagnosticsRequestDoesNotBlockHotkeyControlRequests( )
    {
        using var holder = DaemonInstance.TryAcquire( _root.FullName, daemon: true );
        Assert.NotNull( holder );
        var controls = new ConcurrentQueue<ControlRequest>( );
        var diagnosticsEntered = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );
        holder.RegisterRequests( controls.Enqueue, diagnostics: _ => diagnosticsEntered.TrySetResult( ) );
        var cancel = TestContext.Current.CancellationToken;
        var timeout = TimeSpan.FromSeconds( 5 );

        var history = DaemonCommandHistory.ReadAsync( _root.FullName, clear: false, cancel );
        await diagnosticsEntered.Task.WaitAsync( timeout, cancel );
        var elapsed = System.Diagnostics.Stopwatch.StartNew( );
        var delivered = DaemonInstance.RequestControl( _root.FullName, DaemonControl.Toggle );
        elapsed.Stop( );

        Assert.True( delivered );
        Assert.False( history.IsCompleted );
        Assert.Equal( DaemonControl.Toggle, Assert.Single( controls ).Control );
        Assert.True( elapsed.Elapsed < TimeSpan.FromMilliseconds( 500 ), $"Control request was blocked for {elapsed.Elapsed}." );
        Assert.Equal( ReceivedCommandsState.Timeout, (await history.WaitAsync( timeout, cancel )).State );
    }

    public void Dispose( ) => _root.Delete( true );

    private Socket Connect( )
    {
        var client = new Socket( AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified ) { ReceiveTimeout = 3000 };
        client.Connect( new UnixDomainSocketEndPoint( Path.Combine( _root.FullName, "activation.sock" ) ) );

        return client;
    }

    private static byte[] Frame( DaemonControl control, long time )
    {
        var frame = new byte[9];
        frame[0] = ( byte ) control;
        BinaryPrimitives.WriteInt64LittleEndian( frame.AsSpan( 1 ), time );

        return frame;
    }
}
