using Avalonia.Controls;
using Avalonia.Threading;
using Wayscriber.Interaction;

namespace Wayscriber.Desktop;

internal sealed class OverlaySuppression
{
    private readonly PreviewOverlay _overlay;

    private readonly Window _controls;

    private readonly PreviewSession _session;

    private readonly PreviewCanvas _canvas;

    private readonly PanelGate _gate;

    private readonly PreviewLifecycleCoordinator _lifecycle;

    private Acquisition? _acquisition;

    private CaptureControlsSuppression? _captureControls;

    internal OverlaySuppression( PreviewOverlay overlay, Window controls, PreviewSession session, PreviewCanvas canvas, PanelGate gate,
        PreviewLifecycleCoordinator lifecycle )
    {
        ArgumentNullException.ThrowIfNull( overlay );
        ArgumentNullException.ThrowIfNull( controls );
        ArgumentNullException.ThrowIfNull( session );
        ArgumentNullException.ThrowIfNull( canvas );
        ArgumentNullException.ThrowIfNull( gate );
        ArgumentNullException.ThrowIfNull( lifecycle );

        _overlay = overlay;
        _controls = controls;
        _session = session;
        _canvas = canvas;
        _gate = gate;
        _lifecycle = lifecycle;
    }

    internal bool Acquiring => _acquisition is not null;

    internal Task? CaptureControlsReleased => _captureControls?.Released.Task;

    internal bool ControlsVisibleOrDeferred => _controls.IsVisible || _captureControls?.Restore == true;

    internal IDisposable SuppressCaptureControls( )
    {
        Dispatcher.UIThread.VerifyAccess( );
        var suppression = _captureControls;
        if ( suppression is null )
        {
            suppression = new( _lifecycle.Epoch, _controls.IsVisible ) { Leases = 1 };
            _captureControls = suppression;
            if ( _controls.IsVisible )
            {
                _controls.Hide( );
            }
        }
        else
        {
            suppression.Leases++;
        }

        return new AcquisitionLease( ( ) => RestoreCaptureControls( suppression ) );
    }

    internal bool TryDeferHideControls( )
    {
        if ( _captureControls is not { } suppression )
        {
            return false;
        }

        suppression.Restore = false;

        return true;
    }

    internal bool TryDeferShowControls( )
    {
        if ( _captureControls is not { } suppression )
        {
            return false;
        }

        suppression.Restore = true;
        suppression.Epoch = _lifecycle.Epoch;

        return true;
    }

    internal void PreserveCaptureControlsOnDisplayChange( long previousEpoch )
    {
        if ( _captureControls is { } suppression && suppression.Epoch == previousEpoch )
        {
            suppression.Epoch = _lifecycle.Epoch;
        }
    }

    /// <summary>Temporarily releases native input and ink without suspending the engine or cancelling its operation.</summary>
    internal IDisposable SuppressAcquisition( )
    {
        Dispatcher.UIThread.VerifyAccess( );
        var acquisition = _acquisition;
        if ( acquisition is null )
        {
            acquisition = new( _lifecycle.Epoch, _session.Controller, _overlay.SelectedDisplay, _overlay.IsVisible ) { Leases = 1 };
            _acquisition = acquisition;
            _overlay.CancelShowing( );
            _overlay.ReleaseWindowInput( );
            _canvas.Suppress( );
            _overlay.Window.Hide( );
            _overlay.NotifyStateChanged( );
        }
        else
        {
            acquisition.Leases++;
        }

        return new AcquisitionLease( ( ) => ReleaseAcquisition( acquisition ) );
    }

    private void RestoreCaptureControls( CaptureControlsSuppression suppression )
    {
        suppression.Leases--;
        if ( suppression.Leases != 0 )
        {
            return;
        }

        _captureControls = null;
        var activated = _controls.ShowActivated;
        try
        {
            if ( suppression.Restore && !_gate.Quitting && _lifecycle.IsCurrent( suppression.Epoch ) && _lifecycle.CanShow )
            {
                _controls.ShowActivated = false;
                _controls.Show( );
            }
        }
        finally
        {
            _controls.ShowActivated = activated;
            suppression.Released.TrySetResult( );
        }
    }

    private void ReleaseAcquisition( Acquisition acquisition )
    {
        Dispatcher.UIThread.VerifyAccess( );
        acquisition.Leases--;
        if ( acquisition.Leases != 0 || !ReferenceEquals( _acquisition, acquisition ) )
        {
            return;
        }

        _acquisition = null;
        if ( !CanRestoreAcquisition( acquisition ) )
        {
            return;
        }

        _overlay.RefreshDisplays( );
        if ( CanRestoreAcquisition( acquisition ) && _overlay.SelectedDisplay is { } screen && acquisition.Display?.HasSameGeometry( screen ) == true )
        {
            // Reveal directly: PrepareMode/Suspend would cancel a follow-up operation and discard retained frozen state.
            _overlay.RevealOverlay( passes: _overlay.PassesClicks );
            _overlay.NotifyStateChanged( );
        }
    }

    private bool CanRestoreAcquisition( Acquisition acquisition ) => acquisition.Visible && !_gate.Quitting && !_gate.Busy &&
        _session.CanRestoreOperations && ReferenceEquals( acquisition.Controller, _session.Controller ) &&
        _lifecycle.CanShow && _lifecycle.IsCurrent( acquisition.Epoch );

    private sealed class CaptureControlsSuppression
    {
        internal CaptureControlsSuppression( long epoch, bool restore )
        {
            Epoch = epoch;
            Restore = restore;
        }

        internal long Epoch { get; set; }

        internal bool Restore { get; set; }

        internal int Leases { get; set; }

        internal TaskCompletionSource Released { get; } = new( TaskCreationOptions.RunContinuationsAsynchronously );
    }

    private sealed record Acquisition( long Epoch, InteractionController Controller, PreviewDisplay? Display, bool Visible )
    {
        internal int Leases { get; set; }
    }
}

/// <summary>Ends one acquisition lease once, however often it is disposed.</summary>
file sealed class AcquisitionLease : IDisposable
{
    private readonly Action _release;

    private bool _released;

    internal AcquisitionLease( Action release )
    {
        _release = release;
    }

    public void Dispose( )
    {
        if ( _released )
        {
            return;
        }

        _released = true;
        _release( );
    }
}
