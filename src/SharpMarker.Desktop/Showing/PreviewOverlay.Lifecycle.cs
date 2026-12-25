using SharpMarker.Config;

namespace SharpMarker.Desktop;

internal sealed partial class PreviewOverlay : IPreviewForegroundReturnHost
{
    internal string ReturnToDrawInstruction
    {
        get
        {
            var shortcut = Shortcuts.RegisteredShortcut( PreviewShortcutAction.Toggle ) ?? Shortcuts.RegisteredShortcut( PreviewShortcutAction.Passthrough );
            var menu = OperatingSystem.IsWindows( ) ? "choose Draw from the tray" : "choose Draw from the menu";

            var keys = _foregroundReturn.HasTemporaryF6 ? "F6" : null;
            if ( shortcut is { } gesture )
            {
                keys = keys is null ? Shortcuts.DisplayShortcut( gesture ) : $"{keys} or {Shortcuts.DisplayShortcut( gesture )}";
            }

            return keys is not null ? $"Press {keys} or {menu}." : $"{char.ToUpperInvariant( menu[0] )}{menu[1..]}.";
        }
    }

    private long ShowingAttempt => _readiness.ShowingAttempt;

    internal void CancelShowing( ) => _readiness.Cancel( );

    internal void ShowingFrameComposed( PreviewFrame frame ) => _readiness.ShowingFrameComposed( frame );

    private void BeginDrawingReadiness( bool defer = false, bool returning = false ) => _readiness.Begin( defer, returning );

    internal IDisposable SuppressCaptureControls( ) => _suppression.SuppressCaptureControls( );

    internal bool TryDeferHideControls( ) => _suppression.TryDeferHideControls( );

    internal bool TryDeferShowControls( ) => _suppression.TryDeferShowControls( );

    internal IDisposable SuppressAcquisition( ) => _suppression.SuppressAcquisition( );

    internal void LifecycleAvailabilityChanged( bool unavailable )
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

    internal void ApplyLifecycleTransition( PreviewLifecycleAction action )
    {
        if ( _gate.Quitting )
        {
            return;
        }

        switch ( action )
        {
            case PreviewLifecycleAction.Hide:
            case PreviewLifecycleAction.CancelSpaceContact when AwaitingDrawing:
                // A Space change preserves settled Draw but revokes a pending request that could activate on the new Space.
                HideOverlay( );

                break;
            default:
                CancelLifecycleInput( finishText: false );

                break;
        }
    }

    /// <summary>The owner-thread cancellation boundary shared by Hide, mode changes, suspension and shutdown.</summary>
    internal void CancelLifecycleInput( bool finishText )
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

    internal void LoseFocus( )
    {
        if ( !_suppression.Acquiring )
        {
            if ( _foregroundReturn.LoseForeground( ) && AwaitingDrawing )
            {
                _foregroundReturn.CheckReturnForeground( );

                return;
            }

            _lifecycle.Handle( PreviewLifecycleSignal.FocusLost );
        }
    }

    internal void RefreshPassthroughNotice( string prefix = "" )
    {
        if ( _window.IsVisible && PassesClicks )
        {
            var f6 = _foregroundReturn.TemporaryF6Error is { } status ? $"F6 is unavailable ({PreviewShortcuts.ShortcutError( status )}). " : "";
            TellShortcutNotice( $"{prefix}Pass through is active. Clicks reach other apps. {f6}{ReturnToDrawInstruction}" );
        }
    }

    private void TellShortcutNotice( string notice )
    {
        _status.ShowShortcutNotice( notice );
        _session.Controller.Tell( notice );
        _canvas.RequestFrame( );
    }

    private void ClearShortcutNotice( ) => _status.ClearShortcutNotice( );

    internal void BeginDrawingShortcut( PreviewShortcutAction action )
    {
        if ( RefuseOverlay( ) )
        {
            return;
        }

        var epoch = _lifecycle.Epoch;
        var press = Shortcuts.BeginPress( action );
        RefreshDisplays( );
        if ( _screen is null || !IsCurrentDrawingShortcut( action, press, epoch ) )
        {
            return;
        }

        ApplyDrawingShortcut( action );
        if ( !IsCurrentDrawingShortcut( action, press, epoch ) )
        {
            return;
        }

        if ( _window.IsVisible )
        {
            EnginePassthroughChanged( );
        }
        else
        {
            RevealOverlay( PassesClicks );
        }

        _canvas.RequestFrame( );
        StateChanged?.Invoke( );
    }

    private bool IsCurrentDrawingShortcut( PreviewShortcutAction action, object press, long epoch ) =>
        OverlayRefusal( ) is null && _lifecycle.IsCurrent( epoch ) && Shortcuts.IsCurrentPress( action, press );

    private void ApplyDrawingShortcut( PreviewShortcutAction action )
    {
        _changingMode = true;
        try
        {
            if ( !_window.IsVisible )
            {
                _session.Suspend( );
                _session.Controller.ApplyShowAtStart( );
            }

            if ( action == PreviewShortcutAction.Hold )
            {
                Shortcuts.ApplyShortcutHold( );
            }
            else
            {
                var command = action == PreviewShortcutAction.Stroke ? CommandNames.PassthroughDrawStroke : CommandNames.TogglePassthrough;
                _session.Execute( command );
            }
        }
        finally
        {
            _changingMode = false;
        }
    }

    bool IPreviewForegroundReturnHost.PassesClicks => PassesClicks;

    bool IPreviewForegroundReturnHost.Quitting => _gate.Quitting;

    bool IPreviewForegroundReturnHost.Acquiring => _suppression.Acquiring;

    bool IPreviewForegroundReturnHost.CanContinueReveal( long epoch ) => CanContinueReveal( epoch );

    void IPreviewForegroundReturnHost.ReturnToDraw( )
    {
        if ( !AwaitingDrawing && Shortcuts.RecordingAction is null && OverlayRefusal( ) is null )
        {
            ShowOverlay( drawing: true );
        }
    }

    void IPreviewForegroundReturnHost.RestorePassthroughAfterFailedReturn( string reason )
    {
        CancelShowing( );
        PrepareMode( drawing: false, starting: false );
        ReleaseWindowInput( );
        _resumeDrawing = false;
        if ( _foregroundReturn.IsNativeClickThrough )
        {
            _foregroundReturn.ArmTemporaryF6( );
            RefreshPassthroughNotice( $"{reason} " );
            StateChanged?.Invoke( );

            return;
        }

        HideOverlay( );
        _session.SetPassthrough( true );
        TellShortcutNotice( $"{reason} Ink is hidden. {ReturnToDrawInstruction}" );
    }
}

/// <summary>Why ink stays hidden: a refused Draw, Pass through, Show or shortcut, checked in this order, or recovered ink. The host text is English.</summary>
internal static class OverlayRefusals
{
    internal const string RecoveredInkHidden = "Recovered ink stays hidden because Pass through is unavailable for it. Choose Draw to show it.";

    /// <param name="quitRequest">A quit that waits for the panel to go idle, which refuses as a quit does.</param>
    /// <param name="busy">An action holds the panel: the start's recovery while <paramref name="recovery"/> is restoring, else a file action or dialog.</param>
    internal static string? For( bool quitting, Task? quitRequest, bool busy, RecoveryStart recovery, bool acquiring, bool canShow )
    {
        var quit = quitting || quitRequest is { IsCompleted: false };

        return (quit, busy, recovery, acquiring, canShow) switch
        {
            (true, _, _, _, _ ) => "Quit is in progress; ink stays hidden.",
            (_, true, RecoveryStart.Restoring, _, _ ) => "Restoring the last drawing; try again in a moment.",
            (_, true, _, _, _ ) => "Finish the open file action or dialog first, then try again.",
            (_, _, _, true, _ ) => "A capture or chooser is using the screen; try again when it ends.",
            (_, _, _, _, false ) => "Ink stays hidden while the computer or its displays sleep or this session is inactive; try again after waking.",
            _ => null
        };
    }
}
