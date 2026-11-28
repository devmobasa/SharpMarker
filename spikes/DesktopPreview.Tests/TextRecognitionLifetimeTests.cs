using Avalonia.Headless.XUnit;
using SharpMarker.Interaction;

namespace SharpMarker.DesktopPreview.Tests;

public sealed class TextRecognitionLifetimeTests
{
    [AvaloniaTheory]
    [InlineData( "cancel" )]
    [InlineData( "replace" )]
    [InlineData( "dispose" )]
    [InlineData( "deadline" )]
    public async Task CancelledOrRetiredRecognitionCannotCopyOrPublishLateFeedback( string transition )
    {
        using var files = new ExportTestDirectory( );
        var time = new ReadinessTestTime( );
        using var session = ScreenCaptureTests.Session( new( ), files, time: time );

        var recognizer = new TestTextRecognizer { Pending = new( TaskCreationOptions.RunContinuationsAsynchronously ) };
        session.TextRecognizer = recognizer;

        var writes = 0;
        session.RecognitionTextRequested = ( _, _ ) =>
        {
            writes++;

            return Task.CompletedTask;
        };

        await TextRecognitionTests.StartAsync( session );
        await recognizer.Entered.Task.WaitAsync( TimeSpan.FromSeconds( TestTimeoutSeconds ) );
        var work = session.RecognitionWork;
        Retire( session, time, transition );
        var notice = session.Controller.State.Notices.Text;
        recognizer.Pending.SetResult( new( "Late text" ) );
        await work;

        Assert.Equal( 0, writes );
        Assert.True( recognizer.Stop.IsCancellationRequested );
        if ( transition != "dispose" )
        {
            Assert.False( session.Controller.State.Operations.IsBusy( OperationSlot.TextRecognition ) );
        }

        Assert.DoesNotContain( "Copied", session.Controller.State.Notices.Text ?? "", StringComparison.Ordinal );
        if ( transition is "replace" or "dispose" )
        {
            Assert.Equal( notice, session.Controller.State.Notices.Text );
        }

        Assert.Equal( 0, time.ActiveTimers );
        Assert.Empty( Directory.GetFiles( files.Path ) );
    }

    [AvaloniaFact]
    public async Task HideLetsAdmittedRecognitionFinishWithoutRevealingInk( )
    {
        using var files = new ExportTestDirectory( );
        using var session = ScreenCaptureTests.Session( new( ), files );

        var recognizer = new TestTextRecognizer { Pending = new( TaskCreationOptions.RunContinuationsAsynchronously ) };
        session.TextRecognizer = recognizer;

        var clipboard = new PreviewMemoryClipboard( );
        using var canvas = new PreviewCanvas( session, clipboard );

        var reveals = 0;
        session.PassthroughChanged += ( ) => reveals++;

        await TextRecognitionTests.StartAsync( session );
        await recognizer.Entered.Task.WaitAsync( TimeSpan.FromSeconds( TestTimeoutSeconds ) );
        canvas.Drawing = false;
        canvas.Pause( );
        recognizer.Pending.SetResult( new( "Hello" ) );
        await session.RecognitionWork;

        Assert.Equal( "Hello", await clipboard.ReadAsync( ) );
        Assert.Equal( UiText.English.RuntimeNotices.CopiedCharacters( 5, false ), session.Controller.State.Notices.Text );
        Assert.Equal( 0, reveals );
        Assert.False( canvas.Drawing );
    }

    [AvaloniaFact]
    public async Task RecognitionTimeoutCancelsNativeWorkAndReportsTypedFailure( )
    {
        using var files = new ExportTestDirectory( );
        var time = new ReadinessTestTime( );
        using var session = ScreenCaptureTests.Session( new( ), files, time: time );

        var recognizer = new TestTextRecognizer { Pending = new( TaskCreationOptions.RunContinuationsAsynchronously ) };
        session.TextRecognizer = recognizer;

        await TextRecognitionTests.StartAsync( session );
        await recognizer.Entered.Task.WaitAsync( TimeSpan.FromSeconds( TestTimeoutSeconds ) );
        time.Advance( RecognitionTimeoutMilliseconds );
        await session.RecognitionWork;

        Assert.True( recognizer.Stop.IsCancellationRequested );
        Assert.Equal( new FixedWorkerNotice( WorkerNoticeId.RecognitionTimeout ).Format( UiText.English ), session.Controller.State.Notices.Text );
        Assert.False( session.Controller.State.Operations.IsBusy( OperationSlot.TextRecognition ) );
        Assert.Equal( 0, time.ActiveTimers );
        recognizer.Pending.SetResult( new( "Late text" ) );
    }

    [AvaloniaFact]
    public async Task ClipboardTimeoutSettlesWhileHiddenWithoutPublishingLateSuccess( )
    {
        using var files = new ExportTestDirectory( );
        var time = new ReadinessTestTime( );
        using var session = ScreenCaptureTests.Session( new( ), files, time: time );
        session.TextRecognizer = new TestTextRecognizer( );

        var entered = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );
        var pending = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );
        session.RecognitionTextRequested = ( _, _ ) =>
        {
            session.CheckOwner( );
            entered.SetResult( );

            return pending.Task;
        };

        await TextRecognitionTests.StartAsync( session );
        await entered.Task.WaitAsync( TimeSpan.FromSeconds( TestTimeoutSeconds ) );
        session.Suspend( );
        time.Advance( ClipboardTimeoutMilliseconds );
        await session.RecognitionWork;

        var notice = new FixedWorkerNotice( WorkerNoticeId.RecognitionClipboardFailed ).Format( UiText.English );
        Assert.Equal( notice, session.Controller.State.Notices.Text );
        Assert.Equal( 0, time.ActiveTimers );
        pending.SetResult( );
        EditingTestHost.Pump( );
        Assert.Equal( notice, session.Controller.State.Notices.Text );
    }

    [AvaloniaFact]
    public async Task ExpiredRecognitionCannotCopyBeforeTheQueuedDeadlineTickRuns( )
    {
        using var files = new ExportTestDirectory( );
        var time = new DeferredRecognitionTime( );
        using var session = ScreenCaptureTests.Session( new( ), files, time: time );

        var recognizer = new TestTextRecognizer { Pending = new( TaskCreationOptions.RunContinuationsAsynchronously ) };
        session.TextRecognizer = recognizer;

        var writes = 0;
        session.RecognitionTextRequested = ( _, _ ) =>
        {
            writes++;

            return Task.CompletedTask;
        };

        await TextRecognitionTests.StartAsync( session );
        await recognizer.Entered.Task.WaitAsync( TimeSpan.FromSeconds( TestTimeoutSeconds ) );
        time.AdvanceWithoutTimerCallbacks( ExpiredRecognitionMilliseconds );
        recognizer.Pending.SetResult( new( "Late text" ) );
        await session.RecognitionWork;

        Assert.Equal( 0, writes );
        Assert.False( session.Controller.State.Operations.IsBusy( OperationSlot.TextRecognition ) );
    }

    private static void Retire( PreviewSession session, ReadinessTestTime time, string transition )
    {
        switch ( transition )
        {
            case "cancel":
                session.Controller.State.Operations.Cancel( OperationSlot.TextRecognition );
                session.Apply( Outcome.Consumed );

                break;
            case "replace":
                session.Restore( session.Snapshot );

                break;
            case "dispose":
                session.Dispose( );

                break;
            case "deadline":
                time.Advance( ExpiredRecognitionMilliseconds );
                EditingTestHost.Pump( );

                break;
        }
    }

    private const int ExpiredRecognitionMilliseconds = 41000;

    private const int RecognitionTimeoutMilliseconds = 31000;

    private const int TestTimeoutSeconds = 5;

    private const int ClipboardTimeoutMilliseconds = 6000;
}

internal sealed class DeferredRecognitionTime : TimeProvider
{
    private long _timestamp;

    public override long TimestampFrequency => TimeSpan.TicksPerSecond;

    public override long GetTimestamp( ) => _timestamp;

    internal void AdvanceWithoutTimerCallbacks( int milliseconds ) => _timestamp += TimeSpan.FromMilliseconds( milliseconds ).Ticks;
}
