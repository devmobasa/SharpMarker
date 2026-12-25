using Avalonia.Threading;
using SharpMarker.Interaction;

namespace SharpMarker.Desktop;

internal sealed partial class PreviewPanel
{
    private Acquisition? _acquisition;

    private CaptureControlsSuppression? _captureControls;

    internal IDisposable SuppressCaptureControls( )
    {
        Dispatcher.UIThread.VerifyAccess( );
        var suppression = _captureControls;
        if ( suppression is null )
        {
            suppression = new( _lifecycle.Epoch, IsVisible ) { Leases = 1 };
            _captureControls = suppression;
            if ( IsVisible )
            {
                Hide( );
            }
        }
        else
        {
            suppression.Leases++;
        }

        return new AcquisitionLease( ( ) => RestoreCaptureControls( suppression ) );
    }

    private void RestoreCaptureControls( CaptureControlsSuppression suppression )
    {
        suppression.Leases--;
        if ( suppression.Leases != 0 )
        {
            return;
        }

        _captureControls = null;
        var activated = ShowActivated;
        try
        {
            if ( suppression.Restore && !_gate.Quitting && _lifecycle.IsCurrent( suppression.Epoch ) && _lifecycle.CanShow )
            {
                ShowActivated = false;
                Show( );
            }
        }
        finally
        {
            ShowActivated = activated;
            suppression.Released.TrySetResult( );
        }
    }

    private void PreserveCaptureControlsOnDisplayChange( long previousEpoch )
    {
        if ( _captureControls is { } suppression && suppression.Epoch == previousEpoch )
        {
            suppression.Epoch = _lifecycle.Epoch;
        }
    }

    private sealed class CaptureControlsSuppression( long epoch, bool restore )
    {
        internal long Epoch { get; set; } = epoch;

        internal bool Restore { get; set; } = restore;

        internal int Leases { get; set; }

        internal TaskCompletionSource Released { get; } = new( TaskCreationOptions.RunContinuationsAsynchronously );
    }

    /// <summary>Temporarily releases native input and ink without suspending the engine or cancelling its operation.</summary>
    internal IDisposable SuppressAcquisition( )
    {
        Dispatcher.UIThread.VerifyAccess( );
        var acquisition = _acquisition;
        if ( acquisition is null )
        {
            acquisition = new( _lifecycle.Epoch, _session.Controller, _screen, _overlay.IsVisible ) { Leases = 1 };
            _acquisition = acquisition;
            CancelShowing( );
            ReleaseWindowInput( );
            _canvas.Suppress( );
            _overlay.Hide( );
            StateChanged?.Invoke( );
        }
        else
        {
            acquisition.Leases++;
        }

        return new AcquisitionLease( ( ) => ReleaseAcquisition( acquisition ) );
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

        RefreshDisplays( );
        if ( CanRestoreAcquisition( acquisition ) && _screen is { } screen && acquisition.Display?.HasSameGeometry( screen ) == true )
        {
            // Reveal directly: PrepareMode/Suspend would cancel a follow-up operation and discard retained frozen state.
            RevealOverlay( passes: PassesClicks );
            StateChanged?.Invoke( );
        }
    }

    private bool CanRestoreAcquisition( Acquisition acquisition ) => acquisition.Visible && !_gate.Quitting && !_gate.Busy &&
        _session.CanRestoreOperations && ReferenceEquals( acquisition.Controller, _session.Controller ) &&
        _lifecycle.CanShow && _lifecycle.IsCurrent( acquisition.Epoch );

    private sealed record Acquisition( long Epoch, InteractionController Controller, PreviewDisplay? Display, bool Visible )
    {
        internal int Leases { get; set; }
    }
}

/// <summary>Ends one acquisition lease once, however often it is disposed.</summary>
file sealed class AcquisitionLease( Action release ) : IDisposable
{
    private bool _released;

    public void Dispose( )
    {
        if ( _released )
        {
            return;
        }

        _released = true;
        release( );
    }
}
