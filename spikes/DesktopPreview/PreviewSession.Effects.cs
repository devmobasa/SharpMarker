using SharpMarker.Interaction;

namespace SharpMarker.DesktopPreview;

internal sealed partial class PreviewSession
{
    internal event Action<MacFeatureUnavailable>? FeatureUnavailable;

    internal event Action<Effect>? SessionEffectRequested;

    internal event Action? RecoveryDismissRequested;

    private int _recoveryNoticeCount;

    internal void ShowRecoveryNotices( int count )
    {
        CheckOwner( );
        _recoveryNoticeCount = Math.Max( 0, count );
        Controller.ShowRecoveryNotice( _recoveryNoticeCount );
    }

    internal Task RunLaunchEffect( OperationRequest request ) => _links.RunLaunchEffect( request );

    internal void ExecuteHostEffect( Effect effect, MacEffectHandler handler )
    {
        if ( TryExecuteWorkerEffect( effect, handler ) )
        {
            return;
        }

        switch ( handler )
        {
            case MacEffectHandler.Recording:
                ExecuteRecordingEffect( effect );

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
                CompanionWork = RunCompanionEffect( ( OperationRequest ) effect );

                break;
            case MacEffectHandler.Folder:
                _ = _links.OpenSavedFolderAsync( (( OpenFolder ) effect).File );

                break;
            case MacEffectHandler.Clipboard:
                ExecuteClipboardEffect( ( OperationRequest ) effect );

                break;
            case MacEffectHandler.Release:
                (( ReleaseOperationResult ) effect).Result.Dispose( );

                break;
            case MacEffectHandler.RefusedResult:
                (( RefusedOperationResult ) effect).Result.Dispose( );
                Refuse( "Operation completion" );

                break;
            case MacEffectHandler.Hide:
                HideRequested?.Invoke( );

                break;
            case MacEffectHandler.Cursor:
                CursorRequested?.Invoke( (( SetCursor ) effect).Shape );

                break;
            case MacEffectHandler.Frozen:
                ExecuteFrozenEffect( effect );

                break;
            case MacEffectHandler.Windows:
                WindowWork = ListPickerWindowsAsync( ( ListWindows ) effect );

                break;
            case MacEffectHandler.Cancel:
                _operations.Cancel( (( CancelOperation ) effect).Operation );

                break;
            case MacEffectHandler.TrayResult:
                using ( var result = (( TrayLinkFinished ) effect).Result )
                {
                    Controller.Tell( result.Describe( UiText.English ) );
                }

                break;
            case MacEffectHandler.TextInput:
                // The canvas reflects the current editor after dispatch.
                break;
            default:
                throw new InvalidOperationException( "Unhandled Mac effect disposition." );
        }
    }

    private bool TryExecuteWorkerEffect( Effect effect, MacEffectHandler handler )
    {
        switch ( handler )
        {
            case MacEffectHandler.PdfImport:
                PdfWork = ImportPdfAsync( ( ImportPdfFile ) effect );

                break;
            case MacEffectHandler.Shapes:
                ImageWork = RunShapeClipboard( ( OperationRequest ) effect );

                break;
            case MacEffectHandler.Canvas:
                CaptureWork = RunCanvasEffect( ( OperationRequest ) effect );

                break;
            case MacEffectHandler.Regions:
                CaptureWork = RunRegionEffect( ( OperationRequest ) effect );

                break;
            case MacEffectHandler.Vector:
                VectorWork = RunVectorEffect( ( OperationRequest ) effect );

                break;
            case MacEffectHandler.Replay:
                ReplayWork = RunReplayEffect( ( SaveReplay ) effect );

                break;
            case MacEffectHandler.Freeze:
                CaptureWork = RunBackgroundCapture( ( CaptureBackground ) effect );

                break;
            case MacEffectHandler.Capture:
                CaptureWork = RunScreenCapture( ( CaptureScreen ) effect );

                break;
            case MacEffectHandler.Sampling:
                CaptureWork = RunScreenSample( ( SampleScreen ) effect );

                break;
            case MacEffectHandler.Recognition:
                RecognitionWork = RunTextRecognition( ( RecognizeText ) effect );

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
                TellHostNotice( $"Update checks are unavailable in {PreviewBuild.BuildName}. Obtain a new build from its source checkout." );

                break;
            case CopyDebugInfo:
                StartCopyDebugInfo( );

                break;
            case FocusOutput:
                // One selected canvas owns its toolbar. Output focus is an explicit no-op until simultaneous canvases are supported.
                break;
            default:
                throw new InvalidOperationException( "Unhandled Mac host effect." );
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
            Unavailable( request, ClipboardAccess );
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
            Unavailable( effect, SessionFileAccess );
        }
    }

    internal void Unavailable( Effect effect, MacPendingFeature feature )
    {
        var request = effect as OperationRequest;
        var controller = Controller;
        var failure = new MacFeatureUnavailable( feature, request?.Operation );
        Notice = failure.Text;
        controller.Tell( Notice );
        FeatureUnavailable?.Invoke( failure );
        if ( request is not null && ReferenceEquals( controller, Controller ) )
        {
            using var result = request.Fail( failure.Text );
            Apply( controller.Handle( new Completed( Now, request.Operation, result ) ) );
        }
    }

    private static readonly MacPendingFeature ClipboardAccess = new( "Clipboard access", "clipboard adapter" );

    private static readonly MacPendingFeature SessionFileAccess = new( "Session file access", "session storage adapter" );
}
