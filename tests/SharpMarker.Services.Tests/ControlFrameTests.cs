using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Net.Sockets;
using System.Runtime.Versioning;
using SharpMarker.Services;

namespace SharpMarker.Services.Tests;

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
    public async Task ADaemonThatStopsBeforeItCanActIsReportedAsNotRunning( )
    {
        var holder = DaemonInstance.TryAcquire( _root.FullName, daemon: true );
        var sent = Task.Run( ( ) => DaemonInstance.RequestControl( _root.FullName, DaemonControl.Toggle ), TestContext.Current.CancellationToken );
        await Task.Delay( 200, TestContext.Current.CancellationToken );

        holder!.Dispose( );

        Assert.False( await sent.WaitAsync( TimeSpan.FromSeconds( 2 ), TestContext.Current.CancellationToken ) );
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
