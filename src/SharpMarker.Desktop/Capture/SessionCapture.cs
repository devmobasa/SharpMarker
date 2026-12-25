using SharpMarker.Config;
using SharpMarker.Interaction;
using ImageFormats = SharpMarker.Services.TokenNames;

namespace SharpMarker.Desktop;

internal sealed partial class SessionCapture
{
    private readonly PreviewSession _session;

    private readonly SessionFrozenDesktop _frozen;

    private readonly PreviewExportService _exports;

    private readonly TimeProvider _time;

    private string _captureRetryCommand = CommandNames.CaptureFullScreen;

    internal SessionCapture( PreviewSession session, IPreviewScreenCapture? screen, IPreviewDisplayCapture? display,
        IPreviewDisplayTextRecognizer? displayText, SessionFrozenDesktop frozen, PreviewExportService exports, TimeProvider time )
    {
        ArgumentNullException.ThrowIfNull( session );
        ArgumentNullException.ThrowIfNull( frozen );
        ArgumentNullException.ThrowIfNull( exports );
        ArgumentNullException.ThrowIfNull( time );

        _session = session;
        _frozen = frozen;
        _exports = exports;
        _time = time;
        ScreenCapture = screen;
        DisplayTextRecognizer = displayText;
        Display = new( session, display, exports, time );
    }

    internal IPreviewScreenCapture? ScreenCapture { get; }

    internal IPreviewDisplayTextRecognizer? DisplayTextRecognizer { get; }

    internal PreviewSessionDisplayCapture Display { get; }

    internal bool HasDisplayCapture => Display.HasDisplayCapture;

    internal string DescribeDisplayTextRecognition( ) => Display.DescribeDisplayTextRecognition( );

    internal Func<PreviewCaptureTarget?>? CaptureTargetRequested { get; set; }

    internal Func<PreviewDisplayCaptureTarget?>? DisplayCaptureTargetRequested { get; set; }

    internal Func<IDisposable?>? ExcludeDisplayCaptureWindowsRequested { get; set; }

    internal Func<PreviewDisplayCaptureTarget, bool>? DisplayRegionAlignmentRequested { get; set; }

    internal Func<bool>? DisplayRegionVisibleRequested { get; set; }

    internal Task CaptureWork { get; private set; } = Task.CompletedTask;

    internal bool CapturePermissionDenied { get; private set; }

    internal void SetCaptureWork( Task work ) => CaptureWork = work;

    internal void SetCaptureRetryCommand( string command ) => _captureRetryCommand = command;

    internal void SetCapturePermissionDenied( bool denied ) => CapturePermissionDenied = denied;

    internal void ExecuteCaptureEffect( CaptureScreen request ) => CaptureWork = RunScreenCapture( request );

    internal void RetryScreenCapture( )
    {
        _session.CheckOwner( );
        CapturePermissionWork = RetryScreenCaptureAsync( );
    }

    private async Task RetryScreenCaptureAsync( )
    {
        _session.CheckOwner( );
        if ( _session.IsDisposed )
        {
            return;
        }

        var command = _captureRetryCommand;
        var controller = _session.Controller;
        var epoch = _capturePermissionEpoch;
        if ( PreviewCaptureRetry.RequiresAuthorization( command ) && ScreenCapture is not null )
        {
            var granted = await ResolveCaptureAccessAsync( );
            if ( !CanResolveCaptureAccess( controller, epoch ) )
            {
                return;
            }

            if ( !granted )
            {
                CapturePermissionDenied = true;
                _session.TellHostNotice( new PreviewCaptureNotice( PreviewCaptureFailure.PermissionDenied ).Format( controller.UiText ) );

                return;
            }
        }

        if ( IsRetryingPickerSample( command ) )
        {
            _session.Apply( _session.Controller.BeginEyedropper( ) );

            return;
        }

        _session.Execute( command );
    }

    internal Task OpenCaptureSettingsAsync( )
    {
        _session.CheckOwner( );
        var controller = _session.Controller;
        var epoch = _capturePermissionEpoch;
        _captureSettingsOpened = true;

        return CaptureSettings.OpenAsync( _session, ( ) => CanResolveCaptureAccess( controller, epoch ), CaptureGrantSeen );
    }

    private bool CaptureGrantSeen( )
    {
        var opened = _captureSettingsOpened;
        _captureSettingsOpened = false;
        CapturePermissionDenied = false;

        return opened;
    }

    internal Task RunScreenCapture( CaptureScreen request )
    {
        _session.CheckOwner( );
        if ( request is { Region: { } region, Frozen: { } frozen } )
        {
            return CaptureFrozenRegionAsync( request, region, frozen );
        }

        if ( Display.DisplayCapture is { } displayCapture )
        {
            return Display.RunDisplayCapture( request, displayCapture );
        }

        var controller = _session.Controller;
        var config = controller.State.Config.Capture;
        var capture = ScreenCapture;
        var target = ReadCaptureTarget( );
        if ( _session.IsDisposed || !ReferenceEquals( controller, _session.Controller ) )
        {
            return Task.CompletedTask;
        }

        _captureRetryCommand = PreviewCaptureRetry.Command( request );

        var job = PreviewCaptureJob.For( _session, request );
        var assets = CaptureDesktopAssets( job.Snapshot );

        return RunRetainedCapture( request, assets, async stop =>
        {
            OperationCompletion<OperationMessage> result;
            if ( request.Area == CaptureNames.RegionArea )
            {
                result = request.Fail( WorkerNoticeId.RegionUsesOverlayPicker );
            }
            else if ( !request.ProblemReport && config.Format is not (ImageFormats.Png or ImageFormats.Jpg or ImageFormats.Jpeg) )
            {
                result = request.Fail( WorkerNoticeId.ScreenshotFormatUnsupported );
            }
            else if ( capture is null )
            {
                result = request.Fail( PreviewCaptureNotice.Unavailable );
            }
            else if ( target is null )
            {
                result = request.Fail( new PreviewCaptureNotice( PreviewCaptureFailure.DisplayChanged ) );
            }
            else
            {
                // Resume on the owner; the service and native callbacks return only immutable values.
                result = await capture.RunAreaAsync( target, request, job, assets, stop );
            }

            if ( _session.IsOperationCurrent( controller, request.Operation, stop ) )
            {
                CapturePermissionDenied = result.Failure?.Feedback is PreviewCaptureNotice { Reason: PreviewCaptureFailure.PermissionDenied };
                _session.TellHostNotice( CaptureDescription( result, controller.UiText ) );
            }

            return result;
        }, authorize: PreviewCaptureRetry.CanAuthorizeScreenshot( request, capture, target, config.Format ) );
    }

    internal PreviewCaptureTarget? ReadCaptureTarget( )
    {
        try
        {
            return CaptureTargetRequested?.Invoke( );
        }
        catch ( Exception error ) when ( error is not OutOfMemoryException )
        {
            _session.Links.Failures.Report( PreviewFailureNames.CaptureTarget, error );

            return null;
        }
    }

    internal static string CaptureDescription( OperationCompletion<OperationMessage> result, UiText text )
    {
        return result.TryGetValue( out var message ) ? message.Describe( text ) : result.Describe( text );
    }

    internal void RememberCaptureIntent( string command )
    {
        if ( PreviewCaptureRetry.IsRegionCommand( command ) || command is CommandNames.CopyAnnotatedScreenPng or
             CommandNames.SaveAnnotatedScreenPng or CommandNames.ReviewAnnotatedScreenPng )
        {
            _captureRetryCommand = command;
        }
    }

    private bool IsRetryingPickerSample( string command ) => command == CommandNames.PickScreenColor &&
        _session.Controller.State.Surfaces.Contains( new( global::SharpMarker.Interaction.Names.TokenNames.Picker ) );

    private bool IsPickingCaptureRegion( ) => PreviewCaptureRetry.IsRegionCommand( _captureRetryCommand ) &&
        _session.Controller.State.Surfaces.Items.Any( surface => surface.Id.Value == CaptureNames.RegionPickerSurface );

    // Text is the only region picker that requests an unverified freeze, including routed shortcuts and toolbar commands.
    private bool IsPickingTextRegion( CaptureBackground request ) => request is { RequireVerified: false, Redaction: false } &&
        _session.Controller.State.Surfaces.Contains( new( CaptureNames.RegionPickerSurface ) );
}

internal static class CaptureNames
{
    internal const string FullArea = "full";

    internal const string WindowArea = "window";

    internal const string RegionArea = "region";

    internal const string MonitorsArea = "monitors";

    internal const string RegionPickerSurface = "region-picker";

    /// <summary>macOS's Screen Recording privacy settings: the one settings page the launcher opens, and the one the Mac capture names.</summary>
    internal const string MacScreenRecordingSettings = "x-apple.systempreferences:com.apple.preference.security?Privacy_ScreenCapture";
}
