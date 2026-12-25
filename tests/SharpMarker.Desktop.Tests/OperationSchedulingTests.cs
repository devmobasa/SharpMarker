using Avalonia.Headless.XUnit;
using SharpMarker.Interaction;

namespace SharpMarker.Desktop.Tests;

public sealed class OperationSchedulingTests
{
    [AvaloniaFact]
    public async Task HiddenOperationCompletesOnTheOwnerAndRetiresItsDeadline( )
    {
        var time = new ReadinessTestTime( );
        using var session = new PreviewSession( new PreviewSessionServices { Time = time } );
        var worker = new TaskCompletionSource<OperationCompletion>( TaskCreationOptions.RunContinuationsAsynchronously );
        var policy = session.Controller.State.Operations;
        var admission = policy.Admit( OperationSlot.ColorPaste, UiText.English.Operations );

        var delivery = session.RunOperation( new ColorClipboardRead( admission.Id ), _ => worker.Task );

        Assert.True( policy.IsBusy( OperationSlot.ColorPaste ) );
        Assert.True( time.ActiveTimers > 0 );
        await Task.Run( ( ) => worker.SetResult( OperationCompletion<string>.Failed( "Worker failure" ) ) );
        await delivery;
        EditingTestHost.Pump( );
        Assert.False( policy.IsBusy( OperationSlot.ColorPaste ) );
        Assert.Equal( 0, time.ActiveTimers );
    }

    [AvaloniaTheory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task AThrowingWorkerTellsTheCatalogueNoticeAndNotTheExceptionText( bool cancelled )
    {
        using var session = new PreviewSession( );
        var admission = session.Controller.State.Operations.Admit( OperationSlot.Capture, UiText.English.Operations );
        Exception error = cancelled ? new OperationCanceledException( NativeDetail ) : new IOException( NativeDetail );

        await session.RunOperation( new CaptureScreen( admission.Id, "region", "clipboard" ), _ => Task.FromException<OperationCompletion>( error ) );
        EditingTestHost.Pump( );

        var notice = cancelled ? WorkerNoticeId.OperationCanceled : WorkerNoticeId.OperationFailed;
        Assert.Equal( UiText.English.Workers.Messages[notice], session.Controller.State.Notices.Text );
    }

    [AvaloniaFact]
    public async Task HiddenDeadlineCancelsWorkerAndDisposesItsLatePayload( )
    {
        var time = new ReadinessTestTime( );
        using var session = new PreviewSession( new PreviewSessionServices { Time = time } );
        var worker = new TaskCompletionSource<OperationCompletion>( TaskCreationOptions.RunContinuationsAsynchronously );
        var policy = session.Controller.State.Operations;
        var admission = policy.Admit( OperationSlot.ColorPaste, UiText.English.Operations );
        var cancellation = CancellationToken.None;
        var delivery = session.RunOperation( new ColorClipboardRead( admission.Id ), token =>
        {
            cancellation = token;

            return worker.Task;
        } );

        time.Advance( DeadlineMilliseconds );
        EditingTestHost.Pump( );
        Assert.False( policy.IsBusy( OperationSlot.ColorPaste ) );
        Assert.True( cancellation.IsCancellationRequested );
        var payload = new DisposablePayload( );
        worker.SetResult( OperationCompletion.Of( payload ) );
        await delivery;
        EditingTestHost.Pump( );
        Assert.Equal( 1, payload.Disposals );
        Assert.Equal( 0, time.ActiveTimers );
    }

    [AvaloniaTheory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task ReplacementOrShutdownCancelsWorkAndRejectsQueuedCompletions( bool shutdown )
    {
        var time = new ReadinessTestTime( );
        using var session = new PreviewSession( new PreviewSessionServices { Time = time } );
        var worker = new TaskCompletionSource<OperationCompletion>( TaskCreationOptions.RunContinuationsAsynchronously );
        var policy = session.Controller.State.Operations;
        var admission = policy.Admit( OperationSlot.ColorPaste, UiText.English.Operations );
        var cancellation = CancellationToken.None;
        var delivery = session.RunOperation( new ColorClipboardRead( admission.Id ), token =>
        {
            cancellation = token;

            return worker.Task;
        } );

        var payload = new DisposablePayload( );
        worker.SetResult( OperationCompletion.Of( payload ) );
        if ( shutdown )
        {
            session.Dispose( );
        }
        else
        {
            session.Restore( session.Snapshot );
        }

        await delivery;
        EditingTestHost.Pump( );
        Assert.True( cancellation.IsCancellationRequested );
        Assert.Equal( 1, payload.Disposals );
        Assert.Equal( 0, time.ActiveTimers );
    }

    [AvaloniaFact]
    public async Task ExplicitCancellationSignalsTheWorkerAndReleasesSuppressionOnce( )
    {
        using var session = new PreviewSession( );
        var worker = new TaskCompletionSource<OperationCompletion>( TaskCreationOptions.RunContinuationsAsynchronously );
        var released = new DisposablePayload( );
        session.AcquisitionRequested += ( ) => released;
        var policy = session.Controller.State.Operations;
        var admission = policy.Admit( OperationSlot.Capture, UiText.English.Operations );
        var cancellation = CancellationToken.None;
        var delivery = session.RunOperation( new CaptureScreen( admission.Id, "region", "clipboard" ), token =>
        {
            cancellation = token;

            return worker.Task;
        } );

        session.Apply( Outcome.With( new CancelOperation( admission.Id ) ) );
        Assert.True( cancellation.IsCancellationRequested );
        Assert.Equal( 1, released.Disposals );
        worker.SetResult( OperationCompletion<OperationMessage>.Failed( "Cancelled" ) );
        await delivery;
        EditingTestHost.Pump( );
        Assert.Equal( 1, released.Disposals );
    }

    [AvaloniaFact]
    public async Task ReplacementDuringAcquisitionReleasesTheLeaseWithoutStartingAWorker( )
    {
        using var session = new PreviewSession( );
        var released = new DisposablePayload( );
        session.AcquisitionRequested += ( ) =>
        {
            session.Restore( session.Snapshot );

            return released;
        };

        var admission = session.Controller.State.Operations.Admit( OperationSlot.Capture, UiText.English.Operations );
        var invoked = false;
        await session.RunOperation( new CaptureScreen( admission.Id, "region", "clipboard" ), _ =>
        {
            invoked = true;

            return Task.FromResult<OperationCompletion>( OperationCompletion<OperationMessage>.Failed( "Retired" ) );
        } );

        Assert.False( invoked );
        Assert.Equal( 1, released.Disposals );
    }

    private sealed class DisposablePayload : IDisposable
    {
        internal int Disposals { get; private set; }

        public void Dispose( ) => Disposals++;
    }

    private const int DeadlineMilliseconds = 60_000;

    private const string NativeDetail = "The native video encoder or media file is unavailable.";
}
