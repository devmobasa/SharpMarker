namespace SharpMarker.Desktop;

internal sealed partial class PreviewPanel
{
    private readonly PreviewLifecycleCoordinator _lifecycle;

    private void LifecycleAvailabilityChanged( bool unavailable )
    {
        if ( _gate.Quitting )
        {
            return;
        }

        Shortcuts.ResetForLifecycle( );
        if ( !unavailable )
        {
            RefreshDisplays( );
        }
    }

    private void ApplyLifecycleTransition( PreviewLifecycleAction action )
    {
        if ( _gate.Quitting )
        {
            return;
        }

        switch ( action )
        {
            case PreviewLifecycleAction.Hide:
            case PreviewLifecycleAction.CancelSpaceContact when _awaitingDrawing:
                // A Space change preserves settled Draw but revokes a pending request that could activate on the new Space.
                HideOverlay( );

                break;
            default:
                CancelLifecycleInput( finishText: false );

                break;
        }
    }

    /// <summary>The owner-thread cancellation boundary shared by Hide, mode changes, suspension and shutdown.</summary>
    private void CancelLifecycleInput( bool finishText )
    {
        Shortcuts.CancelInput( );
        if ( finishText )
        {
            _canvas.Pause( );
        }
        else
        {
            _canvas.CancelInput( );
        }
    }

    private void LoseFocus( )
    {
        if ( _acquisition is null )
        {
            if ( _foregroundReturn.LoseForeground( ) && _awaitingDrawing )
            {
                _foregroundReturn.CheckReturnForeground( );

                return;
            }

            _lifecycle.Handle( PreviewLifecycleSignal.FocusLost );
        }
    }

    private void DeactivateControls( )
    {
        _canvas.CancelControlsInput( );
        Shortcuts.StopRecording( );
    }
}
