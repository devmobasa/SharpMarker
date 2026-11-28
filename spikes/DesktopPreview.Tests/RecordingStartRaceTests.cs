using SharpMarker.Platform.Mac;

namespace SharpMarker.DesktopPreview.Tests;

public sealed class RecordingStartRaceTests
{
    [Fact]
    public async Task CancellationDuringCreationTransfersTheStreamToItsAwaitingOwner( )
    {
        using var stop = new CancellationTokenSource( );
        using var pending = new MacRecordingStart( stop.Token );
        var stream = new RecordingTestStream( );
        pending.Create( ( ) =>
        {
            stop.Cancel( );

            return stream;
        } );

        Assert.Same( stream, await pending.Task );
        Assert.Equal( 0, stream.Stops );
        await stream.StopAsync( );
    }

    [Fact]
    public async Task CancellationBeforeCreationDoesNotCreateAStream( )
    {
        using var stop = new CancellationTokenSource( );
        using var pending = new MacRecordingStart( stop.Token );
        stop.Cancel( );
        pending.Create( ( ) =>
        {
            throw new InvalidOperationException( "Cancelled enumeration must not create a stream." );
        } );
        await Assert.ThrowsAnyAsync<OperationCanceledException>( ( ) => pending.Task );
    }

    [Fact]
    public async Task CreationFailureAfterCancellationIsStillOwnedByTheAwaitingCaller( )
    {
        using var stop = new CancellationTokenSource( );
        using var pending = new MacRecordingStart( stop.Token );
        var failure = new IOException( "Native creation failed." );
        pending.Create( ( ) =>
        {
            stop.Cancel( );

            throw failure;
        } );

        Assert.Same( failure, await Assert.ThrowsAsync<IOException>( ( ) => pending.Task ) );
    }

    [Fact]
    public async Task CancelledCreationKeepsTakeGateAndShutdownOwnedUntilNativeStopCompletes( )
    {
        using var files = new PreviewTemporaryDirectory( );
        using var stop = new CancellationTokenSource( );
        var backend = new CancelDuringCreationBackend( stop );
        var recorder = new PreviewScreenRecording( files.Root, backend, files.Root );
        var starting = ScreenRecordingServiceTests.Start( recorder, stop: stop.Token );
        await backend.Stream.StopStarted.Task;
        var shuttingDown = recorder.ShutdownAsync( );
        var checking = recorder.FindAsync( );
        try
        {
            Assert.False( starting.IsCompleted );
            Assert.False( shuttingDown.IsCompleted );
            Assert.False( checking.IsCompleted );
            Assert.Single( Directory.GetDirectories( files.Root ) );
        }
        finally
        {
            backend.Stream.StopWait!.SetResult( );
            await Assert.ThrowsAnyAsync<OperationCanceledException>( ( ) => starting );
            await shuttingDown;
            await checking;
            await recorder.ShutdownAsync( );
        }

        Assert.Equal( 1, backend.Stream.Stops );
        Assert.Empty( Directory.GetDirectories( files.Root ) );
    }

    private sealed class CancelDuringCreationBackend( CancellationTokenSource stop ) : IMacRecordingBackend
    {
        internal RecordingTestStream Stream { get; } = new( ) { StopWait = new( TaskCreationOptions.RunContinuationsAsynchronously ) };

        public bool RequestAccessExplicit( ) => true;

        public string DisplayKey( uint display )
        {
            throw new InvalidOperationException( );
        }

        public uint ResolveDisplay( string key )
        {
            throw new InvalidOperationException( );
        }

        public async Task<IMacRecordingStream> StartAsync( MacCaptureTarget target, string path, Action ended, CancellationToken token )
        {
            using var pending = new MacRecordingStart( token );
            pending.Create( ( ) =>
            {
                File.WriteAllText( path, "unfinished" );
                stop.Cancel( );

                return Stream;
            } );

            return await pending.Task;
        }

        public Task RemuxAsync( string source, string destination, IMacRecordingFiles files, CancellationToken token )
        {
            throw new InvalidOperationException( );
        }
    }
}
