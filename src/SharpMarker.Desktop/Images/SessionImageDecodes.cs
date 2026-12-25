using Avalonia.Threading;
using Microsoft.Extensions.Logging.Abstractions;
using SharpMarker.Domain;
using SharpMarker.Hosting;
using SharpMarker.Interaction;

namespace SharpMarker.Desktop;

/// <summary>Bridges the shared image decode coordinator and its dedicated workers to the preview owner thread.</summary>
internal sealed class SessionImageDecodes : IDisposable
{
    private readonly PreviewSession _session;

    private readonly ImageDecodeSlot _codec;

    private readonly TimeProvider _time;

    private OperationWorkers _workers;

    private ITimer? _timer;

    private long _epoch;

    private bool _active;

    private bool _disposed;

    internal SessionImageDecodes( PreviewSession session, ImageDecodeSlot codec, TimeProvider time )
    {
        _session = session;
        _codec = codec;
        _time = time;
        (_workers, Coordinator) = Create( session.Controller );
    }

    internal ImageDecodeCoordinator Coordinator { get; private set; }

    internal void Pause( )
    {
        _active = false;
        StopTimer( );
    }

    internal void SyncBeforeRender( )
    {
        if ( !_active )
        {
            _active = true;
            _session.Frozen.SyncToCoordinator( Coordinator );
        }

        Coordinator.ScheduleObjects( );
    }

    internal void Reset( InteractionController controller )
    {
        StopTimer( );
        _active = false;
        _workers.Dispose( );
        (_workers, Coordinator) = Create( controller );
    }

    internal void Cancel( OperationId operation ) => _workers.Cancel( operation );

    internal void InstallObject( InstallObjectPixels pixels )
    {
        if ( !_active )
        {
            Coordinator.ScheduleObjects( );
        }

        Coordinator.InstallObject( pixels );
    }

    internal void Schedule( )
    {
        StopTimer( );
        if ( _disposed || !_active || !_session.CanRestoreOperations )
        {
            return;
        }

        Coordinator.ScheduleObjects( );
        Coordinator.ScheduleBackground( );
        ArmRetry( );
    }

    private void ArmRetry( )
    {
        StopTimer( );
        if ( _disposed || !_active || Coordinator.RetryAt is not { } retryAt )
        {
            return;
        }

        var now = _time.GetTimestamp( );
        var delay = retryAt > now ? _time.GetElapsedTime( now, retryAt ) : TimeSpan.Zero;
        var epoch = _epoch;
        _timer = _time.CreateTimer( _ => Dispatcher.UIThread.Post( ( ) => Retry( epoch ) ), null, delay, Timeout.InfiniteTimeSpan );
    }

    private (OperationWorkers Workers, ImageDecodeCoordinator Coordinator) Create( InteractionController controller )
    {
        OperationWorkers? workers = null;
        ImageDecodeCoordinator? coordinator = null;
        workers = new( result =>
        {
            var service = ( ServiceCompleted ) result;
            Dispatcher.UIThread.Post( ( ) => Complete( workers!, coordinator!, controller, service ) );
        }, NullLogger.Instance );

        coordinator = new( controller, snapshot => new( _session.RetainAssetsRequested?.Invoke( snapshot ), _session.ImageAssets ), workers, _codec,
            effect => _session.Apply( Outcome.With( effect ) ), ( ) => _active && !_disposed && _session.CanRestoreOperations,
            _session.InvalidateImage, _time );

        return (workers, coordinator);
    }

    private void Complete( OperationWorkers workers, ImageDecodeCoordinator coordinator, InteractionController controller, ServiceCompleted service )
    {
        using ( service )
        {
            workers.Complete( service.Operation );
            if ( _disposed || !ReferenceEquals( workers, _workers ) || !ReferenceEquals( coordinator, Coordinator ) ||
                 !ReferenceEquals( controller, _session.Controller ) )
            {
                return;
            }

            using var completion = service.Take( );
            coordinator.ObjectCompleted( service.Operation, completion );
            coordinator.BackgroundCompleted( service.Operation, completion );
            _session.Handle( new Completed( _session.Now, service.Operation, completion ) );
            ArmRetry( );
            _session.NotifyOperationChanged( );
        }
    }

    private void Retry( long epoch )
    {
        if ( _disposed || epoch != _epoch || !_active )
        {
            return;
        }

        Schedule( );
        _session.NotifyOperationChanged( );
    }

    private void StopTimer( )
    {
        _epoch++;
        _timer?.Dispose( );
        _timer = null;
    }

    public void Dispose( )
    {
        _disposed = true;
        StopTimer( );
        _workers.Dispose( );
    }
}
