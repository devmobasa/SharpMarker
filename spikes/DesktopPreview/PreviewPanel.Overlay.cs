namespace SharpMarker.DesktopPreview;

/// <summary>
/// Draw, Pass through and Hide. Pass through is the engine's passthrough, so the window mode follows the engine: a refused passthrough,
/// such as over a board, keeps the overlay taking input as Linux does, and a change the engine makes itself, from the palette or a menu,
/// only switches the window. While the panel changes the mode, the engine's echoes of that change are its own and are ignored.
/// </summary>
internal sealed partial class PreviewPanel : IPreviewForegroundReturnHost
{
    private readonly PreviewForegroundReturn _foregroundReturn;

    private bool _changingMode;

    // Input is released transiently by Hide/readiness. Show resumes the last chosen effective mode, not that transient flag.
    private bool _resumeDrawing;

    /// <param name="automatic">Shown without a request, as recovery does: a refused passthrough then stays hidden rather than taking input.</param>
    private void ShowOverlay( bool drawing, bool automatic = false )
    {
        if ( RefuseOverlay( ) )
        {
            return;
        }

        RefreshDisplays( );
        if ( _screen is null )
        {
            _status.Text = "No display is available. Connect a display, then choose Draw.";

            return;
        }

        var starting = !_overlay.IsVisible;
        var returning = drawing && !starting && PassesClicks && _foregroundReturn.RequiresForegroundForReturn;
        var revealEpoch = _lifecycle.Epoch;
        PrepareMode( drawing, starting );
        if ( _quitting || !_lifecycle.CanShow || !_lifecycle.IsCurrent( revealEpoch ) )
        {
            return;
        }

        // Drawing while passing through, from the palette, takes input although the engine stays in its passthrough mode.
        var passes = PassesClicks;
        if ( automatic && !passes )
        {
            _foregroundReturn.ReleaseTemporaryF6( );
            _overlay.Hide( );
            _recoveryStatus.Text = OverlayRefusals.RecoveredInkHidden;
            StateChanged?.Invoke( );

            return;
        }

        if ( returning && !passes )
        {
            BeginDrawingReadiness( returning: true );
        }
        else
        {
            RevealOverlay( passes, automatic );
        }

        StateChanged?.Invoke( );
    }

    private string? OverlayRefusal( ) => OverlayRefusals.For( _quitting, _quitRequest, _busy, _recovery.Start, _acquisition is not null, _lifecycle.CanShow );

    /// <summary>Answers whether ink may not be shown now; when it may not, the status line tells why.</summary>
    private bool RefuseOverlay( )
    {
        if ( OverlayRefusal( ) is not { } refusal )
        {
            return false;
        }

        _status.Text = refusal;

        return true;
    }

    /// <summary>The window passes clicks to other apps only while the engine passes through and no drawing shortcut takes the keyboard.</summary>
    private bool PassesClicks => _session.Controller.PassingThrough && !_session.Controller.DrawingKeyboard;

    private void RevealOverlay( bool passes, bool automatic = false )
    {
        _resumeDrawing = !passes;
        var epoch = _lifecycle.Epoch;
        var screen = _screen!;
        CancelShowing( );
        if ( passes )
        {
            _foregroundReturn.ArmTemporaryF6( );
        }
        else
        {
            TraceDrawRequest( );
        }

        ReleaseWindowInput( preserveTemporaryF6: passes );
        _placingOverlay = true;
        var suppressActivation = automatic && OperatingSystem.IsWindows( ) && _overlay.ShowActivated;
        if ( suppressActivation )
        {
            _overlay.ShowActivated = false;
        }

        try
        {
            PlaceOverlay( );
            _overlay.Show( );
            if ( CanContinueReveal( epoch ) )
            {
                _displayHost.Place( _overlay, screen, _windowed );
            }
        }
        finally
        {
            if ( suppressActivation )
            {
                _overlay.ShowActivated = true;
            }

            _placingOverlay = false;
        }

        if ( !CanContinueReveal( epoch ) )
        {
            return;
        }

        _canvas.Resume( );
        if ( passes )
        {
            ApplyWindowMode( drawing: false );
        }
        else
        {
            BeginDrawingReadiness( );
        }
    }

    private bool CanContinueReveal( long epoch ) => !_quitting && _overlay.IsVisible && _lifecycle.IsCurrent( epoch ) && _lifecycle.CanShow;

    internal void HideOverlay( ) => HideOverlay( displayChanged: false );

    private void HideOverlay( bool displayChanged )
    {
        if ( _quitting )
        {
            return;
        }

        var previousEpoch = _lifecycle.Epoch;
        _lifecycle.Invalidate( );
        ClearShortcutNotice( );
        if ( displayChanged )
        {
            PreserveCaptureControlsOnDisplayChange( previousEpoch );
        }

        CancelShowing( );
        ReleaseWindowInput( );
        _changingMode = true;
        try
        {
            CancelLifecycleInput( finishText: true );
        }
        finally
        {
            _changingMode = false;
        }

        _overlay.Hide( );
        _autosave.Resume( );
        StateChanged?.Invoke( );
    }

    /// <summary>Ends the current gesture and editing, applies Show at start to a new showing, and asks the engine for the mode.</summary>
    private void PrepareMode( bool drawing, bool starting )
    {
        _changingMode = true;
        try
        {
            CancelLifecycleInput( finishText: false );
            _session.Suspend( );
            if ( starting )
            {
                _session.Controller.ApplyShowAtStart( );
            }

            _session.SetPassthrough( !drawing );
        }
        finally
        {
            _changingMode = false;
        }
    }

    private void PlaceOverlay( )
    {
        if ( _windowed || _screen is not { } screen )
        {
            return;
        }

        _overlay.Position = screen.Bounds.Position;
        _overlay.Width = screen.LogicalSize.Width;
        _overlay.Height = screen.LogicalSize.Height;
    }

    private void ApplyWindowMode( bool drawing )
    {
        if ( drawing )
        {
            var epoch = _lifecycle.Epoch;
            RememberCaptureWindow( );
            if ( !CanContinueReveal( epoch ) )
            {
                return;
            }
        }

        if ( drawing && !_foregroundReturn.CheckReturnForeground( ) )
        {
            return;
        }

        if ( !drawing )
        {
            // Try registration before releasing the local F6 press or the window's native input.
            _foregroundReturn.ArmTemporaryF6( );
        }

        _resumeDrawing = drawing;
        _canvas.Drawing = false;
        _overlay.ShowActivated = drawing;
        var inputEpoch = _lifecycle.Epoch;
        var inputAttempt = _showingAttempt;
        _displayHost.SetInput( _overlay, drawing, _windowed );
        if ( inputAttempt != _showingAttempt || !CanContinueReveal( inputEpoch ) || drawing && !_foregroundReturn.CheckReturnForeground( ) )
        {
            return;
        }

        var returned = _foregroundReturn.EndReturn( );
        _canvas.SetDrawingReady( drawing );
        if ( !_windowed )
        {
            _displayHost.ConfigurePanel( this );
        }

        if ( drawing )
        {
            ClearShortcutNotice( );
            if ( !returned )
            {
                _overlay.Activate( );
            }

            _canvas.Focus( );
            if ( !_windowed )
            {
                HideControls( );
            }
        }
        else
        {
            _foregroundReturn.KeepF6OnlyWhileClickThrough( );
            RefreshPassthroughNotice( );
        }

        _canvas.RequestFrame( );
    }

    /// <summary>The engine entered or left passthrough by itself while ink shows: the window follows without another transition.</summary>
    private void EnginePassthroughChanged( )
    {
        if ( _quitting || _changingMode || _acquisition is not null || !_lifecycle.CanShow || !_overlay.IsVisible )
        {
            return;
        }

        if ( PassesClicks )
        {
            CancelShowing( );
            ApplyWindowMode( drawing: false );
        }
        else if ( !_canvas.Drawing && !_awaitingDrawing )
        {
            BeginDrawingReadiness( returning: !_resumeDrawing );
        }

        StateChanged?.Invoke( );
    }

    bool IPreviewForegroundReturnHost.PassesClicks => PassesClicks;

    bool IPreviewForegroundReturnHost.Quitting => _quitting;

    bool IPreviewForegroundReturnHost.Acquiring => _acquisition is not null;

    bool IPreviewForegroundReturnHost.CanContinueReveal( long epoch ) => CanContinueReveal( epoch );

    void IPreviewForegroundReturnHost.ReturnToDraw( )
    {
        if ( !_awaitingDrawing && Shortcuts.RecordingAction is null && OverlayRefusal( ) is null )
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
            (_, _, _, _, false ) => "Ink stays hidden while the Mac or its displays sleep or this session is inactive; try again after waking.",
            _ => null
        };
    }
}
