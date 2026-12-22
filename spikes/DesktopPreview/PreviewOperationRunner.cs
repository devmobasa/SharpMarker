using Avalonia.Threading;
using SharpMarker.Interaction;

namespace SharpMarker.DesktopPreview;

/// <summary>Owner-thread work identities, cancellation and deadlines continue independently of canvas visibility.</summary>
internal sealed class PreviewOperationRunner( PreviewSession session, TimeProvider time ) : IDisposable
{
    private readonly Dictionary<OperationId, Work> _pending = [];

    private ITimer? _deadline;

    private long _generation;

    private bool _disposed;

    internal Task Run( OperationRequest request, Func<CancellationToken, Task<OperationCompletion>> worker, bool suppress,
        Func<CancellationToken, Task<OperationCompletion?>>? prepare )
    {
        session.CheckOwner( );
        var controller = session.Controller;
        if ( _disposed || !controller.State.Operations.TrySlot( request.Operation, out _ ) )
        {
            return Task.CompletedTask;
        }

        Cancel( request.Operation );
        var work = new Work( controller );
        _pending.Add( request.Operation, work );
        try
        {
            if ( prepare is null && (suppress || controller.State.Operations.Unmaps( request.Operation, request.Choosing )) )
            {
                work.Suppression = session.AcquireForOperation( );
            }

            Refresh( );
            if ( !IsCurrent( request.Operation, work ) )
            {
                work.Release( );
                work.Cancellation.Dispose( );

                return Task.CompletedTask;
            }

            if ( prepare is not null )
            {
                return DeliverAsync( request, work, stop => PrepareWorkerAsync( request, work, worker, prepare, suppress, stop ) );
            }

            return DeliverAsync( request, work, worker );
        }
        catch
        {
            Cancel( request.Operation );
            work.Cancellation.Dispose( );

            throw;
        }
    }

    private async Task<OperationCompletion> PrepareWorkerAsync( OperationRequest request, Work work,
        Func<CancellationToken, Task<OperationCompletion>> worker, Func<CancellationToken, Task<OperationCompletion?>> prepare,
        bool suppress, CancellationToken stop )
    {
        var failure = await prepare( stop );
        if ( failure is not null )
        {
            return failure;
        }

        stop.ThrowIfCancellationRequested( );
        if ( suppress || work.Controller.State.Operations.Unmaps( request.Operation, request.Choosing ) )
        {
            work.Suppression = session.AcquireForOperation( );
        }

        stop.ThrowIfCancellationRequested( );

        return await worker( stop );
    }

    private async Task DeliverAsync( OperationRequest request, Work work, Func<CancellationToken, Task<OperationCompletion>> worker )
    {
        OperationCompletion completion;
        try
        {
            completion = await worker( work.Cancellation.Token )
                .ConfigureAwait( false );
        }
        catch ( PreviewClipboardException error )
        {
            completion = request.Fail( error.Notice );
        }
        catch ( OperationCanceledException )
        {
            completion = request.Fail( WorkerNoticeId.OperationCanceled );
        }
        catch ( Exception error ) when ( error is not OutOfMemoryException )
        {
            // The log keeps the operation and the error's type; its text can name a path. The user reads the catalogue's notice.
            session.Links.Failures.Report( PreviewFailureNames.Operation( request ), error );
            completion = request.Fail( WorkerNoticeId.OperationFailed );
        }

        var delivered = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );
        Dispatcher.UIThread.Post( ( ) =>
        {
            try
            {
                Complete( request, work, completion );
                delivered.SetResult( );
            }
            catch ( Exception error )
            {
                delivered.SetException( error );
            }
        } );

        await delivered.Task
            .ConfigureAwait( false );
    }

    private void Complete( OperationRequest request, Work work, OperationCompletion completion )
    {
        session.CheckOwner( );
        using ( completion )
        {
            try
            {
                // Escape leaves the shared slot cancelled until its worker acknowledges it; the engine refuses its payload.
                if ( IsCurrent( request.Operation, work ) || IsCancellationAcknowledgement( request.Operation, work ) )
                {
                    // Hold suppression through follow-up effects, so nested acquisition cannot flash the overlay.
                    _pending.Remove( request.Operation );
                    session.Handle( new Completed( session.Now, request.Operation, completion ) );
                    session.NotifyOperationChanged( );
                }
            }
            finally
            {
                if ( _pending.TryGetValue( request.Operation, out var current ) && ReferenceEquals( current, work ) )
                {
                    _pending.Remove( request.Operation );
                }

                work.Release( );
                work.Cancellation.Dispose( );
                Refresh( );
            }
        }
    }

    private bool IsCurrent( OperationId operation, Work work ) => !_disposed &&
        ReferenceEquals( work.Controller, session.Controller ) && _pending.TryGetValue( operation, out var current ) && ReferenceEquals( current, work );

    private bool IsCancellationAcknowledgement( OperationId operation, Work work ) => !_disposed &&
        ReferenceEquals( work.Controller, session.Controller ) && session.Controller.State.Operations.TrySlot( operation, out var slot ) &&
        session.Controller.State.Operations.CancelRequests( slot ).Contains( operation );

    internal void FinishAcquisition( OperationId operation, CancellationToken stop )
    {
        session.CheckOwner( );
        stop.ThrowIfCancellationRequested( );
        if ( !_pending.TryGetValue( operation, out var work ) || !IsCurrent( operation, work ) )
        {
            throw new OperationCanceledException( stop );
        }

        session.Handle( new AcquisitionFinished( session.Now, operation ) );
        work.Release( );
        stop.ThrowIfCancellationRequested( );
    }

    internal void RestoreAcquisition( OperationId operation )
    {
        session.CheckOwner( );
        if ( _pending.TryGetValue( operation, out var work ) )
        {
            work.Release( );
        }
    }

    internal void Cancel( OperationId operation )
    {
        session.CheckOwner( );
        if ( _pending.Remove( operation, out var work ) )
        {
            work.Cancellation.Cancel( );
            work.Release( );
        }

        ScheduleDeadline( );
    }

    internal void CancelAll( )
    {
        foreach ( var operation in _pending.Keys.ToArray( ) )
        {
            Cancel( operation );
        }

        StopDeadline( );
    }

    internal void Refresh( )
    {
        session.CheckOwner( );
        foreach ( var pair in _pending.ToArray( ) )
        {
            if ( !ReferenceEquals( pair.Value.Controller, session.Controller ) ||
                 !session.Controller.State.Operations.TrySlot( pair.Key, out _ ) )
            {
                Cancel( pair.Key );
            }
        }

        ScheduleDeadline( );
    }

    private void ScheduleDeadline( )
    {
        StopDeadline( );
        if ( _disposed || _pending.Count == 0 || session.Controller.State.Operations.NextDeadline is not { } deadline || deadline == long.MaxValue )
        {
            return;
        }

        var delay = time.GetElapsedTime( time.GetTimestamp( ), deadline );
        var generation = _generation;
        var due = delay > TimeSpan.Zero ? delay : TimeSpan.FromMilliseconds( MinimumTickMilliseconds );
        _deadline = time.CreateTimer( _ => Dispatcher.UIThread.Post( ( ) => Tick( generation ) ), null, due, Timeout.InfiniteTimeSpan );
    }

    private void Tick( long generation )
    {
        if ( _disposed || generation != _generation )
        {
            return;
        }

        session.Handle( new Tick( session.Now ) );
        session.NotifyOperationChanged( );
    }

    private void StopDeadline( )
    {
        _generation++;
        _deadline?.Dispose( );
        _deadline = null;
    }

    public void Dispose( )
    {
        session.CheckOwner( );
        _disposed = true;
        CancelAll( );
    }

    private sealed class Work( InteractionController controller )
    {
        internal InteractionController Controller { get; } = controller;

        internal CancellationTokenSource Cancellation { get; } = new( );

        internal IDisposable? Suppression { get; set; }

        internal void Release( )
        {
            var suppression = Suppression;
            Suppression = null;
            suppression?.Dispose( );
        }
    }

    private const int MinimumTickMilliseconds = 1;
}
