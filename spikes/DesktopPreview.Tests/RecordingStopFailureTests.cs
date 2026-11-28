using SharpMarker.Platform.Mac;

namespace SharpMarker.DesktopPreview.Tests;

// The real-timer stop proof must not compete with other test collections for its timeout continuation.
[CollectionDefinition( nameof( RecordingStopFailureTests ), DisableParallelization = true )]
[Collection( nameof( RecordingStopFailureTests ) )]
public sealed class RecordingStopFailureTests
{
    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void DisposalOnlyCancelsAnEmptyWriterBecauseCancellationDeletesItsOutput( bool hasFrames )
    {
        using var files = new PreviewTemporaryDirectory( );
        var path = files.File( "take.mp4" );
        File.WriteAllText( path, "retained fragments" );

        MacRecordingFinalization.CancelEmptyTake( hasFrames, ( ) => File.Delete( path ) );

        Assert.Equal( hasFrames, File.Exists( path ) );
    }

    [Fact]
    public async Task TimestampFailureStillFinishesFragmentsAndWaitsBeforeSurfacingTheFailure( )
    {
        var writer = new FakeWriter( );
        var stopping = MacRecordingFinalization.FinishAsync( writer.Repeat, writer.FinishAsync, OnQueue );
        Assert.True( writer.FinishStarted );
        Assert.False( stopping.IsCompleted );

        writer.Finished.SetResult( );
        var error = await Assert.ThrowsAsync<IOException>( ( ) => stopping );
        Assert.Same( writer.TimestampFailure, error );
    }

    [Fact]
    public async Task FailedFinalizationStillSurfacesTheTimestampFailure( )
    {
        var writer = new FakeWriter( );
        var stopping = MacRecordingFinalization.FinishAsync( writer.Repeat, writer.FinishAsync, OnQueue );
        writer.Finished.SetException( new IOException( "Writer failed; existing fragments remain recoverable." ) );
        var error = await Assert.ThrowsAsync<IOException>( ( ) => stopping );
        Assert.Same( writer.TimestampFailure, error );
        Assert.True( writer.FinishStarted );
    }

    [Fact]
    public async Task FinishFailureWithoutTimestampFailureIsSurfaced( )
    {
        var failure = new IOException( "Writer failed." );
        var stopping = MacRecordingFinalization.FinishAsync( ( ) => { }, ( ) => Task.FromException( failure ), OnQueue );
        Assert.Same( failure, await Assert.ThrowsAsync<IOException>( ( ) => stopping ) );
    }

    [Fact]
    public async Task AStartThatNeverAnswersHoldsTheStopOnlyUntilTheLimit( )
    {
        var start = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );

        var waiting = MacRecordingFinalization.WaitBeforeStopAsync( start.Task, Task.CompletedTask, TimeSpan.FromMilliseconds( StartWaitMilliseconds ) );

        await waiting.WaitAsync( TimeSpan.FromSeconds( TestTimeoutSeconds ), TestContext.Current.CancellationToken );
        Assert.False( start.Task.IsCompleted );
    }

    private static Task OnQueue( Action action )
    {
        action( );

        return Task.CompletedTask;
    }

    private sealed class FakeWriter
    {
        internal IOException TimestampFailure { get; } = new( "Final sample timing failed." );

        internal TaskCompletionSource Finished { get; } = new( TaskCreationOptions.RunContinuationsAsynchronously );

        internal bool FinishStarted { get; private set; }

        internal void Repeat( )
        {
            throw TimestampFailure;
        }

        internal Task FinishAsync( )
        {
            FinishStarted = true;

            return Finished.Task;
        }
    }

    private const int StartWaitMilliseconds = 50;

    private const int TestTimeoutSeconds = 10;
}
