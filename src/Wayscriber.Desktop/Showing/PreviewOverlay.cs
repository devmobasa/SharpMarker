using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace Wayscriber.Desktop;

internal sealed record PreviewOverlayPlatform( Window Controls, IPreviewDisplays Displays, IPreviewComposition Composition, TimeProvider Time,
    PreviewTemporaryShortcutRegister? TemporaryF6, bool Windowed );

/// <summary>
/// Draw, Pass through and Hide. Pass through is the engine's passthrough, so the window mode follows the engine: a refused passthrough,
/// such as over a board, keeps the overlay taking input as Linux does, and a change the engine makes itself, from the palette or a menu,
/// only switches the window. While the overlay changes the mode, the engine's echoes of that change are its own and are ignored.
/// </summary>
internal sealed partial class PreviewOverlay
{
    private readonly PreviewSession _session;

    private readonly PreviewCanvas _canvas;

    private readonly PanelGate _gate;

    private readonly PanelStatus _status;

    private readonly PreviewLifecycleCoordinator _lifecycle;

    private readonly PreviewShortcuts _shortcuts;

    private readonly Func<RecoveryStart> _recoveryStart;

    private readonly PreviewOverlayPlatform _platform;

    private readonly Window _window;

    private readonly PreviewForegroundReturn _foregroundReturn;

    private readonly PreviewDisplaySelection _displaySelection;

    private readonly ComboBox _displays = new( ) { HorizontalAlignment = HorizontalAlignment.Stretch };

    private readonly DrawingReadiness _readiness;

    private readonly OverlaySuppression _suppression;

    private PreviewDisplay? _screen;

    private bool _changingMode;

    // Input is released transiently by Hide/readiness. Show resumes the last chosen effective mode, not that transient flag.
    private bool _resumeDrawing;

    private bool _placingOverlay;

    private long _displayCaptureRevision;

    private bool _refreshingDisplays;

    internal PreviewOverlay( PreviewSession session, PreviewCanvas canvas, PanelGate gate, PanelStatus status, PreviewLifecycleCoordinator lifecycle,
        PreviewShortcuts shortcuts, Func<RecoveryStart> recoveryStart, PreviewOverlayPlatform platform )
    {
        ArgumentNullException.ThrowIfNull( session );
        ArgumentNullException.ThrowIfNull( canvas );
        ArgumentNullException.ThrowIfNull( gate );
        ArgumentNullException.ThrowIfNull( status );
        ArgumentNullException.ThrowIfNull( lifecycle );
        ArgumentNullException.ThrowIfNull( shortcuts );
        ArgumentNullException.ThrowIfNull( recoveryStart );
        ArgumentNullException.ThrowIfNull( platform );

        _session = session;
        _canvas = canvas;
        _gate = gate;
        _status = status;
        _lifecycle = lifecycle;
        _shortcuts = shortcuts;
        _recoveryStart = recoveryStart;
        _platform = platform;
        _displaySelection = new( platform.Displays, session, canvas );
        _window = CreateOverlay( );
        _foregroundReturn = new( this, platform.Windowed ? null : platform.TemporaryF6, _window, platform.Displays, lifecycle, platform.Windowed );
        _readiness = new( this, canvas, lifecycle, platform.Composition, platform.Time );
        _suppression = new( this, platform.Controls, session, canvas, gate, lifecycle );
        ConfigureDisplayChoices( );
    }

    internal event Action? StateChanged;

    internal event EventHandler? MonitorDiscoveryChanged;

    internal event Action? Hidden;

    internal event Action<string>? RecoveryNotice;

    internal event Action? HideControlsRequested;

    internal Window Window => _window;

    internal double RenderScaling => _window.RenderScaling;

    internal TimeProvider Time => _platform.Time;

    internal IPreviewDisplays Displays => _platform.Displays;

    internal PreviewForegroundReturn ForegroundReturn => _foregroundReturn;

    internal ComboBox DisplayChoices => _displays;

    internal PreviewDisplay? SelectedDisplay => _screen;

    internal bool IsVisible => _window.IsVisible;

    internal bool IsDrawing => _window.IsVisible && _canvas.Drawing;

    internal bool AwaitingDrawing => _readiness.AwaitingDrawing;

    internal Task? CaptureControlsReleased => _suppression.CaptureControlsReleased;

    internal bool ControlsVisibleOrDeferred => _suppression.ControlsVisibleOrDeferred;

    internal bool Quitting => _gate.Quitting;

    internal bool PlacingOverlay
    {
        get => _placingOverlay;
        set => _placingOverlay = value;
    }

    /// <summary>The window passes clicks to other apps only while the engine passes through and no drawing shortcut takes the keyboard.</summary>
    internal bool PassesClicks => _session.Controller.PassingThrough && !_session.Controller.DrawingKeyboard;

    private PreviewShortcuts Shortcuts => _shortcuts;

    internal void ShowLastMode( ) => ShowOverlay( _resumeDrawing );

    /// <param name="automatic">Shown without a request, as recovery does: a refused passthrough then stays hidden rather than taking input.</param>
    internal void ShowOverlay( bool drawing, bool automatic = false )
    {
        if ( RefuseOverlay( ) )
        {
            return;
        }

        RefreshDisplays( );
        if ( _screen is null )
        {
            _status.Set( "No display is available. Connect a display, then choose Draw." );

            return;
        }

        var starting = !_window.IsVisible;
        var returning = drawing && !starting && PassesClicks && _foregroundReturn.RequiresForegroundForReturn;
        var revealEpoch = _lifecycle.Epoch;
        PrepareMode( drawing, starting );
        if ( _gate.Quitting || !_lifecycle.CanShow || !_lifecycle.IsCurrent( revealEpoch ) )
        {
            return;
        }

        // Drawing while passing through, from the palette, takes input although the engine stays in its passthrough mode.
        var passes = PassesClicks;
        if ( automatic && !passes )
        {
            _foregroundReturn.ReleaseTemporaryF6( );
            _window.Hide( );
            RecoveryNotice?.Invoke( OverlayRefusals.RecoveredInkHidden );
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

    internal bool RefuseOverlay( )
    {
        if ( OverlayRefusal( ) is not { } refusal )
        {
            return false;
        }

        _status.Set( refusal );

        return true;
    }

    internal void RevealOverlay( bool passes, bool automatic = false )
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
            _readiness.TraceDrawRequest( );
        }

        ReleaseWindowInput( preserveTemporaryF6: passes );
        _placingOverlay = true;
        var suppressActivation = automatic && OperatingSystem.IsWindows( ) && _window.ShowActivated;
        if ( suppressActivation )
        {
            _window.ShowActivated = false;
        }

        try
        {
            PlaceOverlay( );
            _window.Show( );
            if ( CanContinueReveal( epoch ) )
            {
                _platform.Displays.Place( _window, screen, _platform.Windowed );
            }
        }
        finally
        {
            if ( suppressActivation )
            {
                _window.ShowActivated = true;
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

    internal void HideOverlay( ) => HideOverlay( displayChanged: false );

    internal void ApplyWindowMode( bool drawing )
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
        _window.ShowActivated = drawing;
        var inputEpoch = _lifecycle.Epoch;
        var inputAttempt = ShowingAttempt;
        _platform.Displays.SetInput( _window, drawing, _platform.Windowed );
        if ( inputAttempt != ShowingAttempt || !CanContinueReveal( inputEpoch ) || drawing && !_foregroundReturn.CheckReturnForeground( ) )
        {
            return;
        }

        var returned = _foregroundReturn.EndReturn( );
        _canvas.SetDrawingReady( drawing );
        if ( !_platform.Windowed && _platform.Controls.IsVisible )
        {
            _platform.Displays.ConfigurePanel( _platform.Controls );
        }

        if ( drawing )
        {
            ClearShortcutNotice( );
            if ( !returned )
            {
                _window.Activate( );
            }

            _canvas.Focus( );
            if ( !_platform.Windowed )
            {
                HideControlsRequested?.Invoke( );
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
    internal void EnginePassthroughChanged( )
    {
        if ( _gate.Quitting || _changingMode || _suppression.Acquiring || !_lifecycle.CanShow || !_window.IsVisible )
        {
            return;
        }

        if ( PassesClicks )
        {
            CancelShowing( );
            ApplyWindowMode( drawing: false );
        }
        else if ( !_canvas.Drawing && !AwaitingDrawing )
        {
            BeginDrawingReadiness( returning: !_resumeDrawing );
        }

        StateChanged?.Invoke( );
    }

    internal void ReleaseWindowInput( bool preserveTemporaryF6 = false )
    {
        if ( !preserveTemporaryF6 )
        {
            _foregroundReturn.ReleaseTemporaryF6( );
        }

        _canvas.Drawing = false;
        _window.ShowActivated = false;
        if ( !_foregroundReturn.Returning )
        {
            _platform.Displays.SetInput( _window, drawing: false, _platform.Windowed );
        }
    }

    internal void ReportStatus( string message ) => _status.Set( message );

    internal void NotifyStateChanged( ) => StateChanged?.Invoke( );

    internal void MarkResumeDrawing( ) => _resumeDrawing = true;

    private Window CreateOverlay( )
    {
        var overlay = new Window
        {
            Title = $"{PreviewBuild.AppName} — canvas",
            Width = PreviewSizes.Width,
            Height = PreviewSizes.Height,
            Content = _canvas,
            Background = Brushes.Transparent,
            TransparencyLevelHint = [WindowTransparencyLevel.Transparent],
            WindowDecorations = _platform.Windowed ? WindowDecorations.Full : WindowDecorations.None,
            ShowInTaskbar = _platform.Windowed
        };
        overlay.Closing += ( _, args ) =>
        {
            if ( !_gate.Quitting )
            {
                args.Cancel = true;
                HideOverlay( );
            }
        };
        overlay.Deactivated += ( _, _ ) => LoseFocus( );
        overlay.Resized += ( _, _ ) => OverlayGeometryChanged( );
        overlay.ScalingChanged += ( _, _ ) => OverlayGeometryChanged( );
        overlay.PositionChanged += ( _, _ ) => OverlayGeometryChanged( );

        return overlay;
    }

    private string? OverlayRefusal( ) =>
        OverlayRefusals.For( _gate.Quitting, _gate.QuitRequest, _gate.Busy, _recoveryStart( ), _suppression.Acquiring, _lifecycle.CanShow );

    private bool CanContinueReveal( long epoch ) => !_gate.Quitting && _window.IsVisible && _lifecycle.IsCurrent( epoch ) && _lifecycle.CanShow;

    private void HideOverlay( bool displayChanged )
    {
        if ( _gate.Quitting )
        {
            return;
        }

        var previousEpoch = _lifecycle.Epoch;
        _lifecycle.Invalidate( );
        ClearShortcutNotice( );
        if ( displayChanged )
        {
            _suppression.PreserveCaptureControlsOnDisplayChange( previousEpoch );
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

        _window.Hide( );
        Hidden?.Invoke( );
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
        if ( _platform.Windowed || _screen is not { } screen )
        {
            return;
        }

        _window.Position = screen.Bounds.Position;
        _window.Width = screen.LogicalSize.Width;
        _window.Height = screen.LogicalSize.Height;
    }
}
