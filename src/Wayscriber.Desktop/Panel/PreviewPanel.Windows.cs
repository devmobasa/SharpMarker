using Avalonia.Controls;
using Avalonia.Interactivity;
using Wayscriber.Interaction;
using Wayscriber.Services.Persistence;

namespace Wayscriber.Desktop;

internal sealed partial class PreviewPanel
{
    /// <summary>Starts the desktop owner even when its controls window never becomes visible.</summary>
    internal async Task InitializeOwnerAsync( bool initializeShortcuts = true )
    {
        InitializeWindows( );
        await InitializeRecoveryAsync( );
        if ( initializeShortcuts )
        {
            await Shortcuts.InitializeShortcutAsync( _profileAvailable );
        }
    }

    /// <summary>Starts the Windows owner even when its controls never become visible.</summary>
    internal Task InitializeWindowsOwnerAsync( ) => InitializeOwnerAsync( );

    private void ConnectSession( )
    {
        _session.Profile.OverlayShowing = ( ) => _overlay.IsVisible;
        _session.ExportGeometryRequested = ExportGeometry;
        _session.CaptureTargetRequested = _overlay.CaptureTarget;
        _session.DisplayCaptureTargetRequested = _overlay.ReadDisplayCaptureTarget;
        _session.DisplayRegionVisibleRequested = _overlay.IsDisplayRegionVisible;
        _session.DisplayRegionAlignmentRequested = _overlay.IsDisplayRegionAligned;
        _session.RecordingDisplayRequested = _choosers.ChooseRecordingDisplayAsync;
        _session.SampleLocationRequested = _overlay.SampleLocation;
        if ( _profileAvailable )
        {
            _session.RetainAssetsRequested = snapshot => _saver.Capture( snapshot );
            _session.ReloadImageRequested = PrepareImageReload;
        }

        _session.ImageFileRequested = _choosers.ChooseImageFileAsync;
        _session.PdfFileRequested = _choosers.ChoosePdfFileAsync;
        _session.VectorFileRequested = _choosers.ChooseVectorFileAsync;
        _session.CompanionRequested = OpenCompanionAsync;
        _session.DiagnosticsRequested = DescribeDiagnostics;
        _session.RecoveryDismissRequested += _recovery.DismissNotices;
        _session.HostNoticeChanged += ShowHostNotice;
        _session.StateApplied += _saver.OnStateApplied;
        _canvas.ShowingFrameComposed += _overlay.ShowingFrameComposed;
        _canvas.FramePresented += UpdateFrameMetrics;
        _session.HideRequested += HideOverlay;
        _session.DrawingChanged += UpdateDrawingStatus;
        _session.DrawingChanged += _saver.Observe;
        _session.SettingsChanged += _profile.SaveSettings;
        _session.SessionEffectRequested += SessionEffect;
        _session.PassthroughChanged += _overlay.EnginePassthroughChanged;
        _session.CursorRequested += _canvas.SetCursorShape;
        _session.AcquisitionRequested += SuppressAcquisition;
    }

    private void ConnectWindowEvents( )
    {
        Opened += ( _, _ ) => OnControlsOpened( );
        Screens.Changed += DisplaysChanged;
        AddHandler( KeyDownEvent, ( _, e ) => CommandKey( e, true ), RoutingStrategies.Tunnel );
        AddHandler( KeyUpEvent, ( _, e ) => CommandKey( e, false ), RoutingStrategies.Tunnel );
        Deactivated += ( _, _ ) => DeactivateControls( );
        _lifecycle.WatchApplication( this, _overlay.Window, _session.Links );
        Closing += ( _, args ) => CloseControls( args );
    }

    private void OnControlsOpened( )
    {
        InitializeWindows( );
        if ( !_windowed && !_gate.Quitting )
        {
            _overlay.Displays.ConfigurePanel( this );
        }
    }

    private void DeactivateControls( )
    {
        _canvas.CancelControlsInput( );
        Shortcuts.StopRecording( );
    }

    private Func<CancellationToken, OperationCompletion> PrepareImageReload( LoadImage request )
    {
        var policy = SessionStorePolicy.From( _session.Controller.State.Config );

        // Retry missing images at the drawing's source even before the first explicit save after recovery.
        return SessionFiles.PrepareImageReload( request, _session.Snapshot, policy, _drawingPath,
            sourceOwned: _saver.OwnsPath( _drawingPath ?? SessionFiles.ActivePath ) );
    }

    private void CloseControls( WindowClosingEventArgs args )
    {
        if ( _gate.Quitting )
        {
            return;
        }

        args.Cancel = true;
        if ( _menuAvailable )
        {
            Hide( );
        }
        else
        {
            _ = RequestQuitAsync( );
        }
    }
}
