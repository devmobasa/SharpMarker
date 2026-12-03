using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using SharpMarker.Config.Storage;
using SharpMarker.Services.Persistence;

namespace SharpMarker.DesktopPreview.Tests;

public sealed class RecoveryShutdownTests
{
    [AvaloniaTheory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task CloseDrainsAnActiveLeaseRetryAndQuitHonorsItsDeadline( bool forQuit )
    {
        using var directory = new PreviewTemporaryDirectory( );
        using var session = new PreviewSession( );
        var time = new ReadinessTestTime( );
        var quits = 0;
        var dialogs = new SessionFeatureTests.SessionDialogs { Decision = UnsavedDecision.Discard };
        using var panel = PanelTestFactory.Create( windowed: true, ( ) => quits++, session, dialogs,
            settingsPath: directory.File( "settings.json" ), readinessTime: time );

        var recovery = await StartRecoveryWithBusyLeaseAsync( panel );
        var locked = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );
        var resume = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );
        recovery.StoreOpened = ( ) =>
        {
            locked.SetResult( );

            return resume.Task;
        };

        var retry = StartRetry( recovery, time );
        var lockPath = directory.File( "recovery.lock" );
        var deadline = TimeSpan.FromSeconds( TestTimeoutSeconds );
        var cancellation = TestContext.Current.CancellationToken;

        try
        {
            var first = await Task
                .WhenAny( locked.Task, retry )
                .WaitAsync( deadline, cancellation );

            Assert.Same( locked.Task, first );
            Assert.True( NativeFiles.IsLocked( lockPath ) );

            var closing = forQuit ? panel.RequestQuitAsync( ) : panel.CloseRecoveryAsync( );

            Assert.False( closing.IsCompleted );

            time.Advance( RecoveryShutdownTiming.DrainSeconds * MillisecondsPerSecond );
            Dispatcher.UIThread.RunJobs( );

            if ( forQuit )
            {
                await closing.WaitAsync( deadline, cancellation );

                Assert.Equal( 1, quits );
                Assert.False( retry.IsCompleted );
                Assert.True( NativeFiles.IsLocked( lockPath ) );
            }
            else
            {
                Assert.False( closing.IsCompleted );
            }

            resume.SetResult( );
            await closing.WaitAsync( deadline, cancellation );
            if ( forQuit )
            {
                await panel
                    .CloseRecoveryAsync( )
                    .WaitAsync( deadline, cancellation );
            }

            Assert.True( retry.IsCompletedSuccessfully );
            using var released = NativeFiles.TryLockOnce( lockPath );
            Assert.NotNull( released );
        }
        finally
        {
            resume.TrySetResult( );

            await panel
                .CloseRecoveryAsync( )
                .WaitAsync( deadline, cancellation );

            panel.Dispose( );
            panel.Close( );
        }
    }

    [AvaloniaTheory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task CloseDoesNotReplayAnObservedStartupOutcome( bool cancelled )
    {
        using var directory = new PreviewTemporaryDirectory( );
        using var session = new PreviewSession( );
        using var panel = PanelTestFactory.Create( windowed: true, ( ) => { }, session, settingsPath: directory.File( "settings.json" ) );
        PanelTestFactory.RecoveryOf( panel ).OpeningStore = ( ) => FailAttempt( cancelled );

        var startup = panel.InitializeRecoveryAsync( );
        await AssertFailedAttemptAsync( startup, cancelled );

        await panel.CloseRecoveryAsync( );
        await panel.CloseRecoveryAsync( );
    }

    [AvaloniaTheory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task QuitReleasesDefaultOwnershipWhenAnActiveRetryFailsOrIsCancelled( bool cancelled )
    {
        using var directory = new PreviewTemporaryDirectory( );
        using var session = new PreviewSession( );
        var time = new ReadinessTestTime( );
        var quits = 0;
        var dialogs = new SessionFeatureTests.SessionDialogs { Decision = UnsavedDecision.Discard };
        using var panel = PanelTestFactory.Create( windowed: true, ( ) => quits++, session, dialogs,
            settingsPath: directory.File( "settings.json" ), readinessTime: time );

        var recovery = await StartRecoveryWithBusyLeaseAsync( panel );
        var files = (( IPreviewRecoveryHost ) panel).SessionFiles;
        var path = files.DefaultPath;
        Directory.CreateDirectory( Path.GetDirectoryName( path )! );
        using var ownership = SessionStore.TryAcquireOwnership( path );
        Assert.NotNull( ownership );
        files.AdoptDefaultOwnership( ownership );

        var resume = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );
        recovery.StoreOpened = async ( ) =>
        {
            await resume.Task;
            await FailAttempt( cancelled );
        };

        var retry = StartRetry( recovery, time );
        var quitting = panel.RequestQuitAsync( );
        var deadline = TimeSpan.FromSeconds( TestTimeoutSeconds );
        var cancellation = TestContext.Current.CancellationToken;

        try
        {
            Assert.Equal( path, files.HeldDefaultPath );
            Assert.False( quitting.IsCompleted );

            resume.SetResult( );
            await AssertFailedAttemptAsync( retry, cancelled );
            await quitting.WaitAsync( deadline, cancellation );

            Assert.Equal( 1, quits );
            Assert.Null( files.HeldDefaultPath );
            using var released = SessionStore.TryAcquireOwnership( path );
            Assert.NotNull( released );
        }
        finally
        {
            resume.TrySetResult( );

            await panel
                .CloseRecoveryAsync( )
                .WaitAsync( deadline, cancellation );

            panel.Dispose( );
            panel.Close( );
        }
    }

    private static async Task<PreviewRecovery> StartRecoveryWithBusyLeaseAsync( PreviewPanel panel )
    {
        var recovery = PanelTestFactory.RecoveryOf( panel );
        recovery.OpeningStore = ( ) => Task.FromException( new WindowsPreviewRecoveryBusyException( ) );
        await panel.InitializeRecoveryAsync( );

        Assert.Equal( RecoveryStart.AwaitingLease, recovery.Start );
        recovery.OpeningStore = null;

        return recovery;
    }

    private static Task StartRetry( PreviewRecovery recovery, ReadinessTestTime time )
    {
        time.Advance( FirstRetryMilliseconds );
        Dispatcher.UIThread.RunJobs( );

        return recovery.LeaseRetry;
    }

    private static Task FailAttempt( bool cancelled )
    {
        if ( cancelled )
        {
            return Task.FromCanceled( new CancellationToken( canceled: true ) );
        }

        return Task.FromException( new NotSupportedException( "The recovery attempt failed." ) );
    }

    private static async Task AssertFailedAttemptAsync( Task attempt, bool cancelled )
    {
        if ( cancelled )
        {
            await Assert.ThrowsAnyAsync<OperationCanceledException>( ( ) => attempt );

            return;
        }

        await Assert.ThrowsAsync<NotSupportedException>( ( ) => attempt );
    }

    private const int FirstRetryMilliseconds = 1000;

    private const int MillisecondsPerSecond = 1000;

    private const int TestTimeoutSeconds = 10;
}
