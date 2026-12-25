using Avalonia.Threading;
using SharpMarker.Interaction;

namespace SharpMarker.Desktop;

internal sealed partial class PreviewSession
{
    internal event Func<IDisposable>? AcquisitionRequested;

    internal event Action? OperationChanged;

    internal event Action? StateApplied;

    internal bool CanRestoreOperations => !_disposed && !_replacing;

    internal bool IsDisposed => _disposed;

    internal bool IsReplacing => _replacing;

    private bool _replacing;

    internal Task RunOperation( OperationRequest request, Func<CancellationToken, Task<OperationCompletion>> worker, bool suppress = false,
        Func<CancellationToken, Task<OperationCompletion?>>? prepare = null ) =>
        _operations.Run( request, worker, suppress, prepare );

    internal void RestoreAcquisition( OperationId operation ) => _operations.RestoreAcquisition( operation );

    internal void FinishAcquisition( OperationId operation, CancellationToken stop ) => _operations.FinishAcquisition( operation, stop );

    internal IDisposable? AcquireForOperation( ) => AcquisitionRequested?.Invoke( );

    internal void NotifyOperationChanged( ) => OperationChanged?.Invoke( );

    internal Action<int, int> ReportOperationProgress( OperationId operation, CancellationToken stop )
    {
        var controller = Controller;

        return ( done, total ) => Dispatcher.UIThread.Post( ( ) =>
        {
            if ( IsOperationCurrent( controller, operation, stop ) )
            {
                Handle( new OperationProgress( Now, operation, done, total ) );
                NotifyOperationChanged( );
            }
        } );
    }

    internal bool IsOperationCurrent( InteractionController controller, OperationId operation, CancellationToken stop ) =>
        !stop.IsCancellationRequested && ReferenceEquals( controller, Controller ) && controller.State.Operations.TrySlot( operation, out _ );
}
