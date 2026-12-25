using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using SharpMarker.Interaction;
using SharpMarker.Services.Persistence;

namespace SharpMarker.Desktop;

internal sealed partial class PreviewPanel
{
    /// <summary>Starts the Windows owner even when its controls never become visible.</summary>
    internal async Task InitializeWindowsOwnerAsync( )
    {
        InitializeWindows( );
        await InitializeRecoveryAsync( );
        await Shortcuts.InitializeShortcutAsync( _profileAvailable );
    }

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
            WindowDecorations = _windowed ? WindowDecorations.Full : WindowDecorations.None,
            ShowInTaskbar = _windowed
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

    private void ConnectSession( )
    {
        _session.Profile.OverlayShowing = ( ) => _overlay.IsVisible;
        _session.ExportGeometryRequested = ExportGeometry;
        _session.CaptureTargetRequested = CaptureTarget;
        _session.DisplayCaptureTargetRequested = ReadDisplayCaptureTarget;
        _session.DisplayRegionVisibleRequested = ( ) => !_windowed && _overlay.IsVisible && _lifecycle.CanShow;
        _session.DisplayRegionAlignmentRequested = target => !_windowed && _displayHost.IsValid( _overlay, target.Display, windowed: false );
        _session.RecordingDisplayRequested = _choosers.ChooseRecordingDisplayAsync;
        _session.SampleLocationRequested = SampleLocation;
        if ( _profileAvailable )
        {
            _session.RetainAssetsRequested = snapshot => SessionFiles.Capture( snapshot );
            _session.ReloadImageRequested = PrepareImageReload;
        }

        _session.ImageFileRequested = _choosers.ChooseImageFileAsync;
        _session.PdfFileRequested = _choosers.ChoosePdfFileAsync;
        _session.VectorFileRequested = _choosers.ChooseVectorFileAsync;
        _session.CompanionRequested = OpenCompanionAsync;
        _session.DiagnosticsRequested = DescribeDiagnostics;
        _session.RecoveryDismissRequested += _recovery.DismissNotices;
        _session.HostNoticeChanged += ShowHostNotice;
        _canvas.ShowingFrameComposed += ShowingFrameComposed;
        _canvas.FramePresented += UpdateFrameMetrics;
        _session.HideRequested += HideOverlay;
        _session.DrawingChanged += UpdateDrawingStatus;
        _session.DrawingChanged += _recovery.Schedule;
        _session.SettingsChanged += _profile.SaveSettings;
        _session.SessionEffectRequested += SessionEffect;
        _session.PassthroughChanged += EnginePassthroughChanged;
        _session.CursorRequested += _canvas.SetCursorShape;
        _session.AcquisitionRequested += SuppressAcquisition;
    }

    private void ConnectWindowEvents( )
    {
        Opened += ( _, _ ) => InitializeWindows( );
        Screens.Changed += DisplaysChanged;
        AddHandler( KeyDownEvent, ( _, e ) => CommandKey( e, true ), RoutingStrategies.Tunnel );
        AddHandler( KeyUpEvent, ( _, e ) => CommandKey( e, false ), RoutingStrategies.Tunnel );
        Deactivated += ( _, _ ) => DeactivateControls( );
        _lifecycle.WatchApplication( this, _overlay, _session.Links );
        Closing += ( _, args ) => CloseControls( args );
    }

    private Func<CancellationToken, OperationCompletion> PrepareImageReload( LoadImage request )
    {
        var policy = SessionStorePolicy.From( _session.Controller.State.Config );

        // Retry missing images at the drawing's source even before the first explicit save after recovery.
        return SessionFiles.PrepareImageReload( request, _session.Snapshot, policy, _drawingPath );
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
