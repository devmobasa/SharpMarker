using System.Buffers.Binary;
using System.Net.Sockets;
using System.Runtime.Versioning;
using System.Text;
using SharpMarker.Services;
using SharpMarker.Services.Diagnostics;

namespace SharpMarker.Services.Tests;

/// <summary>The real one-second protocol budget needs an unstarved test host; the production timeout stays unchanged.</summary>
[CollectionDefinition( ReceivedCommandSocketCollection.Name, DisableParallelization = true )]
public sealed class ReceivedCommandSocketCollection
{
    public const string Name = "Command receipt protocol";
}

[Collection( ReceivedCommandSocketCollection.Name )]
[SupportedOSPlatform( "linux" )]
[Trait( "Category", "Linux" )]
public sealed class ReceivedCommandSocketTests
{
    /// <summary>A null performance is read as none, as from a daemon that sends no timings, rather than as an unhandled exception.</summary>
    [Fact]
    public async Task ANullPerformancePayloadMeansNoTimingsRatherThanAnUnhandledException( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-null-performance-" );
        try
        {
            using var holder = DaemonInstance.Acquire( root.FullName );
            using var listener = new Socket( AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified );
            listener.Bind( new UnixDomainSocketEndPoint( Path.Combine( root.FullName, "activation.sock" ) ) );
            listener.Listen( 1 );
            var stop = TestContext.Current.CancellationToken;
            var read = DaemonCommandHistory.ReadAsync( root.FullName, false, stop );
            using var client = await listener.AcceptAsync( stop );
            using var stream = new NetworkStream( client, ownsSocket: false );
            await stream.ReadExactlyAsync( new byte[3], stop );
            var payload = Encoding.UTF8.GetBytes( """{"state":"available","entries":[],"performance":null}""" );
            var size = new byte[4];
            BinaryPrimitives.WriteInt32LittleEndian( size, payload.Length );
            await stream.WriteAsync( size, stop );
            await stream.WriteAsync( payload, stop );

            var report = await read;
            Assert.Equal( ReceivedCommandsState.Available, report.State );
            Assert.Null( report.Performance );
        }
        finally
        {
            root.Delete( true );
        }
    }

    [Fact]
    public async Task VersionedRequestsReadAndClearTheDaemonRingWithoutRunningACommand( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-command-log-" );
        try
        {
            using var holder = DaemonInstance.TryAcquire( root.FullName, daemon: true );
            var ring = new ReceivedCommandRing( );
            ring.Add( DateTimeOffset.UnixEpoch, ReceivedCommandSource.ActivationSocket, "toggle", null );
            var controls = 0;
            var performance = new FramePerformance( [new( 0, 3, 2, 4 )], 10, 42, 99 );
            holder!.RegisterRequests( _ => controls++, diagnostics: request =>
            {
                if ( request.Clear )
                {
                    ring.Clear( );
                }

                request.Complete( request.PerformanceOnly ? [] : ring.Snapshot( ), performance );
            } );

            var read = await DaemonCommandHistory.ReadAsync( root.FullName, false, TestContext.Current.CancellationToken );
            Assert.Equal( ReceivedCommandsState.Available, read.State );
            Assert.Equal( "toggle", Assert.Single( read.Entries ).Command );
            Assert.NotNull( read.Performance );
            Assert.Equal( performance.Buckets[0], Assert.Single( read.Performance.Buckets ) );
            var frames = await DaemonCommandHistory.ReadPerformanceAsync( root.FullName, TestContext.Current.CancellationToken );
            Assert.Equal( performance.Buckets[0], Assert.Single( frames.Buckets ) );
            Assert.Equal( "toggle", Assert.Single( ring.Snapshot( ) ).Command );
            var clear = await DaemonCommandHistory.ReadAsync( root.FullName, true, TestContext.Current.CancellationToken );
            Assert.Equal( ReceivedCommandsState.Available, clear.State );
            Assert.Empty( clear.Entries );
            Assert.Equal( 0, controls );
        }
        finally
        {
            root.Delete( true );
        }
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task AnOldDaemonsUnknownByteAnswerIsUnsupportedAndNeverUsesADrawingByte( bool performanceOnly )
    {
        var root = Directory.CreateTempSubdirectory( "sm-old-command-log-" );
        try
        {
            using var holder = DaemonInstance.Acquire( root.FullName );
            using var listener = new Socket( AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified );
            listener.Bind( new UnixDomainSocketEndPoint( Path.Combine( root.FullName, "activation.sock" ) ) );
            listener.Listen( 1 );
            var read = ActivationListener.ReadHistoryAsync( root.FullName, false, TestContext.Current.CancellationToken, performanceOnly );
            using ( var client = await listener.AcceptAsync( TestContext.Current.CancellationToken ) )
            {
                var first = new byte[1];
                Assert.Equal( 1, await client.ReceiveAsync( first, SocketFlags.None, TestContext.Current.CancellationToken ) );
                Assert.DoesNotContain( first[0], Enum.GetValues<DaemonControl>( ).Select( control => ( byte ) control ) );
            }

            Assert.Equal( ReceivedCommandsState.Unsupported, (await read).State );
        }
        finally
        {
            root.Delete( true );
        }
    }

    [Fact]
    public async Task AStoppedDaemonIsDistinctFromAnOwnerThatDoesNotAnswerInOneSecond( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-command-log-timeout-" );
        try
        {
            Assert.Equal( ReceivedCommandsState.DaemonNotRunning,
                (await DaemonCommandHistory.ReadAsync( root.FullName, false, TestContext.Current.CancellationToken )).State );
            using var holder = DaemonInstance.TryAcquire( root.FullName, daemon: true );
            holder!.RegisterRequests( _ => { }, diagnostics: _ => { } );
            Assert.Equal( ReceivedCommandsState.Timeout,
                (await DaemonCommandHistory.ReadAsync( root.FullName, false, TestContext.Current.CancellationToken )).State );
        }
        finally
        {
            root.Delete( true );
        }
    }
}
