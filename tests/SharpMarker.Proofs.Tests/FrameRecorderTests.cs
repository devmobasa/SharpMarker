using SharpMarker.Proofs.Showcases;

namespace SharpMarker.Proofs.Tests;

public sealed class FrameRecorderTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory( "sm-frame-recorder-" ).FullName;

    [Theory]
    [InlineData( 0 )]
    [InlineData( 61 )]
    public void InvalidRatesAreRejectedBeforeCreatingTheFrameFolder( int rate )
    {
        var folder = Path.Combine( _root, "frames" );
        Assert.Throws<ArgumentOutOfRangeException>( ( ) => new FrameRecorder( folder, ( _, _ ) => Task.CompletedTask, rate ) );
        Assert.False( Directory.Exists( folder ) );
    }

    [Fact]
    public void CancellationBeforeStartingCreatesNoEvidence( )
    {
        var folder = Path.Combine( _root, "frames" );
        Assert.Throws<OperationCanceledException>( ( ) => new FrameRecorder( folder, ( _, _ ) => Task.CompletedTask,
            cancellation: new CancellationToken( true ) ) );

        Assert.False( Directory.Exists( folder ) );
    }

    [Fact]
    public void ExistingEvidenceIsNeverOverwritten( )
    {
        var path = Path.Combine( _root, "kept.png" );
        File.WriteAllText( path, "original evidence" );

        Assert.Throws<ArgumentException>( ( ) => new FrameRecorder( _root, ( _, _ ) => Task.CompletedTask ) );
        Assert.Equal( "original evidence", File.ReadAllText( path ) );
    }

    [Fact]
    public async Task StopFinishesTheInflightCaptureAndKeepsItsActualMonotonicTimes( )
    {
        var started = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );
        var release = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );
        var folder = Path.Combine( _root, "frames" );
        await using var recorder = new FrameRecorder( folder, async ( path, cancellation ) =>
        {
            started.SetResult( );
            await release.Task.WaitAsync( cancellation );
            await File.WriteAllTextAsync( path, "captured frame", cancellation );
        } );

        await started.Task.WaitAsync( TimeSpan.FromSeconds( 5 ), TestContext.Current.CancellationToken );

        var stopping = recorder.Stop( );
        Assert.False( stopping.IsCompleted );
        release.SetResult( );
        await stopping.WaitAsync( TimeSpan.FromSeconds( 5 ), TestContext.Current.CancellationToken );
        var frame = Assert.Single( recorder.Frames );
        Assert.True( frame.Started >= 0 && frame.Completed >= frame.Started );
        Assert.Equal( "captured frame", File.ReadAllText( Path.Combine( folder, frame.File ) ) );
        Assert.StartsWith( "file,started_seconds,completed_seconds\n000000.png,", File.ReadAllText( Path.Combine( folder, "timestamps.csv" ) ) );
        await recorder.Stop( );
        Assert.Single( recorder.Frames );
    }

    [Fact]
    public async Task AStepChangeDuringADelayedScreenshotCannotLeaveThePreviousCaptionOnTheNewStep( )
    {
        var started = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );
        var release = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );
        var next = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );
        var switched = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );
        var resume = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );
        var finish = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );
        var captures = 0;
        await using var recorder = new FrameRecorder( Path.Combine( _root, "frames" ), async ( _, cancellation ) =>
        {
            var index = Interlocked.Increment( ref captures );
            if ( index == 1 )
            {
                started.SetResult( );
                await release.Task.WaitAsync( cancellation );
            }
            else if ( index == 2 )
            {
                next.SetResult( );
                await resume.Task.WaitAsync( cancellation );
            }
            else
            {
                switched.TrySetResult( );
                await finish.Task.WaitAsync( cancellation );
            }
        } );

        try
        {
            await started.Task.WaitAsync( TimeSpan.FromSeconds( 5 ), TestContext.Current.CancellationToken );
            recorder.Annotate( "Point at a page" );
            release.SetResult( );
            await next.Task.WaitAsync( TimeSpan.FromSeconds( 5 ), TestContext.Current.CancellationToken );
            recorder.Annotate( "Release F3 to switch" );
            resume.SetResult( );
            await switched.Task.WaitAsync( TimeSpan.FromSeconds( 5 ), TestContext.Current.CancellationToken );
            var stopping = recorder.Stop( );
            finish.SetResult( );
            await stopping;

            Assert.Equal( "", recorder.Frames[0].Caption );
            Assert.Equal( "", recorder.Frames[1].Caption );
            Assert.Equal( "Release F3 to switch", recorder.Frames[2].Caption );
        }
        finally
        {
            release.TrySetResult( );
            resume.TrySetResult( );
            finish.TrySetResult( );
        }
    }

    [Fact]
    public async Task CaptureFailureCannotProduceASuccessfulRecording( )
    {
        var recorder = new FrameRecorder( Path.Combine( _root, "frames" ), ( _, _ ) => throw new IOException( "capture failed" ) );

        var failure = await Assert.ThrowsAsync<IOException>( recorder.Stop );
        Assert.Equal( "capture failed", failure.Message );
        Assert.Empty( recorder.Frames );
        Assert.False( File.Exists( Path.Combine( _root, "frames", "timestamps.csv" ) ) );
        await Assert.ThrowsAsync<IOException>( ( ) => recorder
            .DisposeAsync( )
            .AsTask( ) );
    }

    [Fact]
    public async Task ExternalCancellationIsReportedEvenDuringACapture( )
    {
        using var cancellation = new CancellationTokenSource( );
        var recorder = new FrameRecorder( Path.Combine( _root, "frames" ), ( _, stop ) => Task.Delay( Timeout.Infinite, stop ),
            cancellation: cancellation.Token );

        cancellation.Cancel( );

        await Assert.ThrowsAnyAsync<OperationCanceledException>( recorder.Stop );
        Assert.Empty( recorder.Frames );
        await Assert.ThrowsAnyAsync<OperationCanceledException>( ( ) => recorder
            .DisposeAsync( )
            .AsTask( ) );
    }

    [Fact]
    public void EasedPointerMotionIncludesTheEndpointAndPacesEveryMove( )
    {
        var lines = Showcase
            .Motion( 20, 40, 320, 640, 300 )
            .Split( '\n', StringSplitOptions.RemoveEmptyEntries );

        Assert.Equal( 30, lines.Length );
        Assert.Equal( "warp 320 640", lines[^2] );
        Assert.Equal( 15, lines.Count( line => line == "sleep 20" ) );
        var coordinates = lines
            .Where( line => line.StartsWith( "warp ", StringComparison.Ordinal ) )
            .Select( line => int.Parse( line
                .Split( ' ' )[1], System.Globalization.CultureInfo.InvariantCulture ) )
            .ToArray( );

        Assert.Equal( coordinates.Order( ), coordinates );
        Assert.InRange( coordinates[0], 21, 30 );
        Assert.Throws<ArgumentOutOfRangeException>( ( ) => Showcase.Motion( 0, 0, 100, 100, 0 ) );
    }

    public void Dispose( ) => Directory.Delete( _root, recursive: true );
}
