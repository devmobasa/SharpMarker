using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction;
using SharpMarker.Services.Capture;

namespace SharpMarker.Desktop;

internal sealed partial class PreviewSession
{
    internal event Action<MacFeatureUnavailable>? FeatureUnavailable;

    internal event Action<Effect>? SessionEffectRequested;

    internal event Action? RecoveryDismissRequested;

    internal event Action<string>? HostNoticeChanged;

    private int _recoveryNoticeCount;

    internal Func<string>? DiagnosticsRequested
    {
        get => Diagnostics.DiagnosticsRequested;
        set => Diagnostics.DiagnosticsRequested = value;
    }

    internal Func<string, CancellationToken, Task>? DebugTextRequested
    {
        get => Diagnostics.DebugTextRequested;
        set => Diagnostics.DebugTextRequested = value;
    }

    internal Task DebugInfoWork => Diagnostics.DebugInfoWork;

    internal string DescribeDebugInfo( ) => Diagnostics.DescribeDebugInfo( );

    internal Func<OperationRequest, CancellationToken, Task<OperationCompletion>>? CompanionRequested
    {
        get => Links.CompanionRequested;
        set => Links.CompanionRequested = value;
    }

    internal Task CompanionWork => Links.CompanionWork;

    internal IPreviewScreenRecording? ScreenRecording => Recording.Backend;

    internal Func<uint?, CancellationToken, Task<PreviewCaptureTarget?>>? RecordingDisplayRequested
    {
        get => Recording.RecordingDisplayRequested;
        set => Recording.RecordingDisplayRequested = value;
    }

    internal Task RecordingWork => Recording.RecordingWork;

    internal Task RecordingCleanup => Recording.RecordingCleanup;

    internal Task OfferRecordingRecoveryAsync( ) => Recording.OfferRecoveryAsync( );

    internal Task ShutdownRecordingAsync( ) => Recording.ShutdownAsync( );

    internal PreviewExportService Exports => _exports.Service;

    internal Func<(Viewport Viewport, float Scale)>? ExportGeometryRequested
    {
        get => _exports.ExportGeometryRequested;
        set => _exports.ExportGeometryRequested = value;
    }

    internal Func<PreviewVectorDestination, CancellationToken, Task<string?>>? VectorFileRequested
    {
        get => _exports.VectorFileRequested;
        set => _exports.VectorFileRequested = value;
    }

    internal Task VectorWork => _exports.VectorWork;

    internal Func<ReplayExportService> CreateReplayExporter
    {
        get => _exports.CreateReplayExporter;
        set => _exports.CreateReplayExporter = value;
    }

    internal Task ReplayWork => _exports.ReplayWork;

    internal Task RunCanvasEffect( OperationRequest request ) => _exports.RunCanvasEffect( request );

    internal IPreviewScreenCapture? ScreenCapture => Capture.ScreenCapture;

    internal Func<PreviewCaptureTarget?>? CaptureTargetRequested
    {
        get => Capture.CaptureTargetRequested;
        set => Capture.CaptureTargetRequested = value;
    }

    internal bool HasDisplayCapture => Capture.HasDisplayCapture;

    internal Func<PreviewDisplayCaptureTarget?>? DisplayCaptureTargetRequested
    {
        get => Capture.DisplayCaptureTargetRequested;
        set => Capture.DisplayCaptureTargetRequested = value;
    }

    internal Func<IDisposable?>? ExcludeDisplayCaptureWindowsRequested
    {
        get => Capture.ExcludeDisplayCaptureWindowsRequested;
        set => Capture.ExcludeDisplayCaptureWindowsRequested = value;
    }

    internal Func<PreviewDisplayCaptureTarget, bool>? DisplayRegionAlignmentRequested
    {
        get => Capture.DisplayRegionAlignmentRequested;
        set => Capture.DisplayRegionAlignmentRequested = value;
    }

    internal Func<bool>? DisplayRegionVisibleRequested
    {
        get => Capture.DisplayRegionVisibleRequested;
        set => Capture.DisplayRegionVisibleRequested = value;
    }

    internal IPreviewDisplayTextRecognizer? DisplayTextRecognizer => Capture.DisplayTextRecognizer;

    internal string DescribeDisplayTextRecognition( ) => Capture.DescribeDisplayTextRecognition( );

    internal Task CaptureWork => Capture.CaptureWork;

    internal bool CapturePermissionDenied => Capture.CapturePermissionDenied;

    internal void SetCaptureRetryCommand( string command ) => Capture.SetCaptureRetryCommand( command );

    internal void SetCapturePermissionDenied( bool denied ) => Capture.SetCapturePermissionDenied( denied );

    internal void RetryScreenCapture( ) => Capture.RetryScreenCapture( );

    internal Task OpenCaptureSettingsAsync( ) => Capture.OpenCaptureSettingsAsync( );

    internal PreviewCaptureTarget? ReadCaptureTarget( ) => Capture.ReadCaptureTarget( );

    internal static string CaptureDescription( OperationCompletion<OperationMessage> result, UiText text ) =>
        SessionCapture.CaptureDescription( result, text );

    internal Func<Task> CaptureActivationRequested
    {
        get => Capture.CaptureActivationRequested;
        set => Capture.CaptureActivationRequested = value;
    }

    internal Task CapturePermissionWork => Capture.CapturePermissionWork;

    internal bool IsCaptureAccessMissing => Capture.IsCaptureAccessMissing;

    internal PreviewCaptureSettings CaptureSettings => Capture.CaptureSettings;

    internal Task RunAuthorizedCapture( OperationRequest request, Func<CancellationToken, Task<OperationCompletion>> worker,
        bool suppress = false, Func<bool>? authorize = null ) =>
        Capture.RunAuthorizedCapture( request, worker, suppress, authorize );

    internal static AssetId NewFrozenAsset( ) => SessionCapture.NewFrozenAsset( );

    internal Task WindowWork => Capture.WindowWork;

    internal PreviewCaptureAssets CaptureDesktopAssets( Session snapshot ) => Capture.CaptureDesktopAssets( snapshot );

    internal Task RunRetainedCapture( OperationRequest request, PreviewCaptureAssets assets,
        Func<CancellationToken, Task<OperationCompletion>> worker, bool suppress = false, bool authorize = false ) =>
        Capture.RunRetainedCapture( request, assets, worker, suppress, authorize );

    internal Func<CancellationToken, Task>? SampleFrameRequested
    {
        get => Capture.SampleFrameRequested;
        set => Capture.SampleFrameRequested = value;
    }

    internal Func<Point2, PreviewCaptureTarget, PreviewSampleLocation?>? SampleLocationRequested
    {
        get => Capture.SampleLocationRequested;
        set => Capture.SampleLocationRequested = value;
    }

    internal IPreviewTextRecognizer? TextRecognizer
    {
        get => Capture.TextRecognizer;
        set => Capture.TextRecognizer = value;
    }

    internal Func<string, CancellationToken, Task>? RecognitionTextRequested
    {
        get => Capture.RecognitionTextRequested;
        set => Capture.RecognitionTextRequested = value;
    }

    internal Task RecognitionWork => Capture.RecognitionWork;

    internal bool TrySettleRecognition( InteractionController controller, OperationId operation, CancellationToken stop ) =>
        Capture.TrySettleRecognition( controller, operation, stop );

    internal void TellHostNotice( string text )
    {
        Notice = text;
        Controller.Tell( text );
        HostNoticeChanged?.Invoke( text );
        NotifyOperationChanged( );
    }

    internal void ShowRecoveryNotices( int count )
    {
        CheckOwner( );
        _recoveryNoticeCount = Math.Max( 0, count );
        Controller.ShowRecoveryNotice( _recoveryNoticeCount );
    }

    internal Task RunLaunchEffect( OperationRequest request ) => Links.RunLaunchEffect( request );

    internal void ExecuteHostEffect( Effect effect, MacEffectHandler handler )
    {
        if ( TryExecuteWorkerEffect( effect, handler ) )
        {
            return;
        }

        switch ( handler )
        {
            case MacEffectHandler.Recording:
                Recording.ExecuteEffect( effect );

                break;
            case MacEffectHandler.Host:
                ExecuteSmallHostEffect( effect );

                break;
            case MacEffectHandler.Images:
                ExecuteImageEffect( effect );

                break;
            case MacEffectHandler.Preferences:
                ApplyPreferenceEffect( effect );

                break;
            case MacEffectHandler.Sessions:
                ExecuteSessionEffect( effect );

                break;
            case MacEffectHandler.Launch:
                _ = RunLaunchEffect( ( OperationRequest ) effect );

                break;
            case MacEffectHandler.Companion:
                Links.RunCompanionEffect( ( OperationRequest ) effect );

                break;
            case MacEffectHandler.Folder:
                _ = Links.OpenSavedFolderAsync( (( OpenFolder ) effect).File );

                break;
            case MacEffectHandler.Clipboard:
                ExecuteClipboardEffect( ( OperationRequest ) effect );

                break;
            case MacEffectHandler.Release:
                (( ReleaseOperationResult ) effect).Result.Dispose( );

                break;
            case MacEffectHandler.RefusedResult:
                (( RefusedOperationResult ) effect).Result.Dispose( );
                Refuse( HostFeature.OperationCompletion );

                break;
            case MacEffectHandler.Hide:
                HideRequested?.Invoke( );

                break;
            case MacEffectHandler.Cursor:
                CursorRequested?.Invoke( (( SetCursor ) effect).Shape );

                break;
            case MacEffectHandler.Frozen:
                Frozen.ExecuteEffect( effect );

                break;
            case MacEffectHandler.Windows:
                Capture.ExecuteWindowsEffect( ( ListWindows ) effect );

                break;
            case MacEffectHandler.Cancel:
                var canceled = (( CancelOperation ) effect).Operation;
                _operations.Cancel( canceled );
                _decodes.Cancel( canceled );

                break;
            case MacEffectHandler.TrayResult:
                using ( var result = (( TrayLinkFinished ) effect).Result )
                {
                    Controller.Tell( result.Describe( Controller.UiText ) );
                }

                break;
            case MacEffectHandler.TextInput:
                // The canvas reflects the current editor after dispatch.
                break;
            default:
                throw new InvalidOperationException( "Unhandled host effect disposition." );
        }
    }

    private bool TryExecuteWorkerEffect( Effect effect, MacEffectHandler handler )
    {
        switch ( handler )
        {
            case MacEffectHandler.PdfImport:
                Imports.ImportPdf( ( ImportPdfFile ) effect );

                break;
            case MacEffectHandler.Shapes:
                Imports.SetImageWork( Clipboard.RunShapeClipboard( ( OperationRequest ) effect ) );

                break;
            case MacEffectHandler.Canvas:
                Capture.SetCaptureWork( _exports.RunCanvasEffect( ( OperationRequest ) effect ) );

                break;
            case MacEffectHandler.Regions:
                Capture.ExecuteRegionEffect( ( OperationRequest ) effect );

                break;
            case MacEffectHandler.Vector:
                _exports.ExecuteVectorEffect( ( OperationRequest ) effect );

                break;
            case MacEffectHandler.Replay:
                _exports.ExecuteReplayEffect( ( SaveReplay ) effect );

                break;
            case MacEffectHandler.Freeze:
                Capture.ExecuteFreezeEffect( ( CaptureBackground ) effect );

                break;
            case MacEffectHandler.Capture:
                Capture.ExecuteCaptureEffect( ( CaptureScreen ) effect );

                break;
            case MacEffectHandler.Sampling:
                Capture.ExecuteSamplingEffect( ( SampleScreen ) effect );

                break;
            case MacEffectHandler.Recognition:
                Capture.ExecuteRecognitionEffect( ( RecognizeText ) effect );

                break;
            default:
                return false;
        }

        return true;
    }

    private void ExecuteSmallHostEffect( Effect effect )
    {
        switch ( effect )
        {
            case DismissRecoveries:
                ShowRecoveryNotices( 0 );
                RecoveryDismissRequested?.Invoke( );

                break;
            case CheckForUpdates:
                Links.CheckUpdates( );

                break;
            case CopyDebugInfo:
                Diagnostics.StartCopyDebugInfo( );

                break;
            case FocusOutput:
                // One selected canvas owns its toolbar. Output focus is an explicit no-op until simultaneous canvases are supported.
                break;
            default:
                throw new InvalidOperationException( "Unhandled host effect." );
        }
    }

    private void ExecuteClipboardEffect( OperationRequest request )
    {
        if ( ClipboardRequested is { } clipboard )
        {
            clipboard( request );
        }
        else
        {
            Unavailable( request, HostFeature.Clipboard );
        }
    }

    private void ExecuteSessionEffect( Effect effect )
    {
        if ( SessionEffectRequested is { } sessions )
        {
            sessions( effect );
        }
        else
        {
            Unavailable( effect, HostFeature.SessionFiles );
        }
    }

    internal void Unavailable( Effect effect, HostFeature feature )
    {
        var request = effect as OperationRequest;
        var controller = Controller;
        var failure = new MacFeatureUnavailable( feature, request?.Operation );
        var text = MacFeatureUnavailable.Describe( feature, controller.UiText );
        Notice = text;
        controller.Tell( text );
        FeatureUnavailable?.Invoke( failure );
        if ( request is not null && ReferenceEquals( controller, Controller ) )
        {
            using var result = request.Fail( text );
            Apply( controller.Handle( new Completed( Now, request.Operation, result ) ) );
        }
    }
}
