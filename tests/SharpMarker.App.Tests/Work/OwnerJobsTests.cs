using Microsoft.Extensions.Logging;
using SharpMarker.App;

namespace SharpMarker.App.Tests;

public sealed class OwnerJobsTests
{
    [Fact]
    public async Task FinishCancelsAndWaitsForRunningJobs( )
    {
        var logger = new RecordingLogger( );
        using var jobs = new OwnerJobs( logger );
        var entered = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );
        var cancelled = false;

        _ = jobs.Start( OwnerJob.UpdateCheck, async stop =>
        {
            entered.SetResult( );
            try
            {
                await Task.Delay( Timeout.InfiniteTimeSpan, stop );
            }
            catch ( OperationCanceledException )
            {
                cancelled = true;

                throw;
            }
        } );

        await entered.Task.WaitAsync( TimeSpan.FromSeconds( 5 ), TestContext.Current.CancellationToken );
        Assert.Equal( [OwnerJob.UpdateCheck], jobs.Unfinished );

        jobs.Finish( TimeSpan.FromSeconds( 5 ) );

        Assert.True( cancelled );
        Assert.Empty( jobs.Unfinished );
        Assert.Empty( logger.Messages );
    }

    [Fact]
    public void FailureIsLoggedOnceWithTheJobName( )
    {
        var logger = new RecordingLogger( );
        using var jobs = new OwnerJobs( logger );

        _ = jobs.Start( OwnerJob.ReadRecentScreenshots, _ => Task.FromException( new IOException( "boom" ) ) );
        jobs.Finish( TimeSpan.FromSeconds( 5 ) );

        var message = Assert.Single( logger.Messages );
        Assert.Contains( nameof( OwnerJob.ReadRecentScreenshots ), message, StringComparison.Ordinal );
    }

    [Fact]
    public async Task TimeoutLogsUnfinishedNamesForgetsThemAndAllowsAnotherFinish( )
    {
        var logger = new RecordingLogger( );
        using var jobs = new OwnerJobs( logger );
        var release = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );
        var started = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );

        var hung = jobs.Start( OwnerJob.AbandonRecording, async _ =>
        {
            started.SetResult( );
            await release.Task;
        } );

        await started.Task.WaitAsync( TimeSpan.FromSeconds( 5 ), TestContext.Current.CancellationToken );

        Assert.Throws<TimeoutException>( ( ) => jobs.Finish( TimeSpan.FromMilliseconds( 50 ) ) );

        var message = Assert.Single( logger.Messages );
        Assert.Contains( nameof( OwnerJob.AbandonRecording ), message, StringComparison.Ordinal );
        Assert.Empty( jobs.Unfinished );

        jobs.Finish( TimeSpan.FromSeconds( 1 ) );

        release.SetResult( );
        await hung.WaitAsync( TimeSpan.FromSeconds( 5 ), TestContext.Current.CancellationToken );
    }

    [Fact]
    public void JobStartedAfterFinishStillRunsWithCancelledTokenAndIsWaitedFor( )
    {
        var logger = new RecordingLogger( );
        using var jobs = new OwnerJobs( logger );
        jobs.Finish( TimeSpan.FromSeconds( 5 ) );

        var sawCancelled = false;
        var finished = false;
        _ = jobs.Start( OwnerJob.UseRecentScreenshot, async stop =>
        {
            sawCancelled = stop.IsCancellationRequested;
            await Task.Delay( 20 );
            finished = true;
        } );

        jobs.Finish( TimeSpan.FromSeconds( 5 ) );

        Assert.True( sawCancelled );
        Assert.True( finished );
        Assert.Empty( jobs.Unfinished );
    }

    [Fact]
    public void StartAfterDisposeDoesNothing( )
    {
        var logger = new RecordingLogger( );
        var jobs = new OwnerJobs( logger );
        jobs.Dispose( );

        var ran = false;
        var task = jobs.Start( OwnerJob.UpdateCheck, _ =>
        {
            ran = true;

            return Task.CompletedTask;
        } );

        Assert.True( task.IsCompleted );
        Assert.False( ran );
        Assert.Empty( jobs.Unfinished );
    }

    [Fact]
    public void StartsFromSeveralThreadsAreAllTrackedAndWaitedFor( )
    {
        var logger = new RecordingLogger( );
        using var jobs = new OwnerJobs( logger );
        var completed = 0;

        Parallel.For( 0, 32, _ =>
        {
            jobs.Start( OwnerJob.ReadRecentScreenshots, async _ =>
            {
                await Task.Delay( 10 );
                Interlocked.Increment( ref completed );
            } );
        } );

        jobs.Finish( TimeSpan.FromSeconds( 5 ) );

        Assert.Equal( 32, completed );
        Assert.Empty( jobs.Unfinished );
        Assert.Empty( logger.Messages );
    }

    [Fact]
    public async Task CancellationWhenTokenIsNotCancelledIsLogged( )
    {
        var logger = new RecordingLogger( );
        using var jobs = new OwnerJobs( logger );

        var task = jobs.Start( OwnerJob.UpdateCheck, _ => Task.FromException( new OperationCanceledException( "internal timeout" ) ) );
        await task.WaitAsync( TimeSpan.FromSeconds( 5 ), TestContext.Current.CancellationToken );

        var message = Assert.Single( logger.Messages );
        Assert.Contains( nameof( OwnerJob.UpdateCheck ), message, StringComparison.Ordinal );
    }

    [Fact]
    public void OutOfMemoryIsNotCaught( )
    {
        var logger = new RecordingLogger( );
        using var jobs = new OwnerJobs( logger );

        var task = jobs.Start( OwnerJob.UpdateCheck, _ => Task.FromException( new OutOfMemoryException( "oom" ) ) );

        Assert.Throws<OutOfMemoryException>( ( ) => task.GetAwaiter( ).GetResult( ) );
        Assert.Empty( logger.Messages );
    }

    [Fact]
    public void TrackWaitsForAlreadyRunningWorkAndLogsItsFailure( )
    {
        var logger = new RecordingLogger( );
        using var jobs = new OwnerJobs( logger );
        var finished = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );
        var ran = false;

        _ = jobs.Track( OwnerJob.Notification, WaitAndFailAsync( finished.Task ) );
        Assert.Equal( [OwnerJob.Notification], jobs.Unfinished );

        finished.SetResult( );
        jobs.Finish( TimeSpan.FromSeconds( 5 ) );

        Assert.True( ran );
        Assert.Empty( jobs.Unfinished );
        var message = Assert.Single( logger.Messages );
        Assert.Contains( nameof( OwnerJob.Notification ), message, StringComparison.Ordinal );

        async Task WaitAndFailAsync( Task gate )
        {
            await gate;
            ran = true;

            throw new IOException( "send failed" );
        }
    }

    [Fact]
    public void TrackIsAcceptedAfterFinishAndSilencesCancellation( )
    {
        var logger = new RecordingLogger( );
        using var jobs = new OwnerJobs( logger );
        jobs.Finish( TimeSpan.FromSeconds( 5 ) );

        var completed = false;
        _ = jobs.Track( OwnerJob.ShowNotice, FinishAndCancelAsync( ) );
        jobs.Finish( TimeSpan.FromSeconds( 5 ) );

        Assert.True( completed );
        Assert.Empty( jobs.Unfinished );
        Assert.Empty( logger.Messages );

        async Task FinishAndCancelAsync( )
        {
            await Task.Delay( 20 );
            completed = true;

            throw new OperationCanceledException( );
        }
    }

    [Fact]
    public void TrackAfterDisposeDoesNothing( )
    {
        var logger = new RecordingLogger( );
        var jobs = new OwnerJobs( logger );
        jobs.Dispose( );

        var pending = new TaskCompletionSource( );
        var tracked = jobs.Track( OwnerJob.Notification, pending.Task );

        Assert.True( tracked.IsCompleted );
        Assert.Empty( jobs.Unfinished );
    }

    [Fact]
    public async Task CancelSignalsTokenWithoutWaiting( )
    {
        var logger = new RecordingLogger( );
        using var jobs = new OwnerJobs( logger );
        var cancelled = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );
        var release = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );

        var task = jobs.Start( OwnerJob.WindowList, async stop =>
        {
            using var _ = stop.Register( ( ) => cancelled.TrySetResult( ) );
            await release.Task;
        } );

        jobs.Cancel( );

        await cancelled.Task.WaitAsync( TimeSpan.FromSeconds( 5 ), TestContext.Current.CancellationToken );
        Assert.Equal( [OwnerJob.WindowList], jobs.Unfinished );

        release.SetResult( );
        await task.WaitAsync( TimeSpan.FromSeconds( 5 ), TestContext.Current.CancellationToken );
        Assert.Empty( jobs.Unfinished );
    }

    private sealed class RecordingLogger : ILogger
    {
        private readonly object _gate = new( );

        private readonly List<string> _messages = [];

        internal IReadOnlyList<string> Messages
        {
            get
            {
                lock ( _gate )
                {
                    return [.. _messages];
                }
            }
        }

        public IDisposable? BeginScope<TState>( TState state ) where TState : notnull => null;

        public bool IsEnabled( LogLevel logLevel ) => true;

        public void Log<TState>( LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter )
        {
            lock ( _gate )
            {
                _messages.Add( formatter( state, exception ) );
            }
        }
    }
}
