using SharpMarker.Config;
using SharpMarker.Interaction;
using ImageFormats = SharpMarker.Services.TokenNames;

namespace SharpMarker.DesktopPreview;

internal sealed partial class PreviewSession
{
    internal IPreviewScreenCapture? ScreenCapture { get; }

    internal Func<PreviewCaptureTarget?>? CaptureTargetRequested { get; set; }

    private PreviewSessionDisplayCapture Display { get; }

    internal bool HasDisplayCapture => Display.HasDisplayCapture;

    internal Func<PreviewDisplayCaptureTarget?>? DisplayCaptureTargetRequested { get; set; }

    internal Func<IDisposable?>? ExcludeDisplayCaptureWindowsRequested { get; set; }

    internal Func<PreviewDisplayCaptureTarget, bool>? DisplayRegionAlignmentRequested { get; set; }

    internal Func<bool>? DisplayRegionVisibleRequested { get; set; }

    internal IPreviewDisplayTextRecognizer? DisplayTextRecognizer { get; init; }

    internal string DescribeDisplayTextRecognition( ) => Display.DescribeDisplayTextRecognition( );

    internal Task CaptureWork { get; private set; } = Task.CompletedTask;

    internal bool CapturePermissionDenied { get; private set; }

    private string _captureRetryCommand = CommandNames.CaptureFullScreen;

    internal void RetryScreenCapture( )
    {
        CheckOwner( );
        CapturePermissionWork = RetryScreenCaptureAsync( );
    }

    private async Task RetryScreenCaptureAsync( )
    {
        CheckOwner( );
        if ( _disposed )
        {
            return;
        }

        var command = _captureRetryCommand;
        var controller = Controller;
        var epoch = _capturePermissionEpoch;
        if ( RequiresCaptureAuthorization( command ) && ScreenCapture is not null )
        {
            var granted = await ResolveCaptureAccessAsync( );
            if ( !CanResolveCaptureAccess( controller, epoch ) )
            {
                return;
            }

            if ( !granted )
            {
                CapturePermissionDenied = true;
                TellHostNotice( new PreviewCaptureNotice( PreviewCaptureFailure.PermissionDenied ).Format( controller.UiText ) );

                return;
            }
        }

        if ( IsRetryingPickerSample( command ) )
        {
            Apply( Controller.BeginEyedropper( ) );

            return;
        }

        Execute( command );
    }

    internal async Task OpenCaptureSettingsAsync( )
    {
        CheckOwner( );
        var controller = Controller;
        try
        {
            await Links.OpenAsync( PreviewCaptureAccess.SettingsTarget( ScreenCapture ), PreviewOpenKind.ScreenCaptureSettings );
        }
        catch ( Exception error ) when ( error is not OutOfMemoryException )
        {
            if ( !_disposed && ReferenceEquals( controller, Controller ) )
            {
                var permission = new PreviewCaptureNotice( PreviewCaptureFailure.PermissionDenied ).Format( controller.UiText );
                TellHostNotice( permission + " Open these settings manually: " + error.Message );
            }
        }
    }

    private Task RunScreenCapture( CaptureScreen request )
    {
        CheckOwner( );
        if ( request is { Region: { } region, Frozen: { } frozen } )
        {
            return CaptureFrozenRegionAsync( request, region, frozen );
        }

        if ( Display.DisplayCapture is { } displayCapture )
        {
            return Display.RunDisplayCapture( request, displayCapture );
        }

        var controller = Controller;
        var config = controller.State.Config.Capture;
        var capture = ScreenCapture;
        var target = ReadCaptureTarget( );
        if ( _disposed || !ReferenceEquals( controller, Controller ) )
        {
            return Task.CompletedTask;
        }

        _captureRetryCommand = PreviewCaptureRetry.Command( request );

        var snapshot = controller.State.Session;
        var name = PreviewExportService.Name( snapshot, snapshot.Document.ActiveScene );
        var viewport = Controller.State.Viewport;
        var antialiasing = Controller.Antialiasing;
        var colors = Controller.ExportColors;
        var job = new PreviewCaptureJob( snapshot, viewport, config, name, antialiasing, colors );
        var assets = CaptureDesktopAssets( snapshot );

        return RunRetainedCapture( request, assets, async stop =>
        {
            OperationCompletion<OperationMessage> result;
            if ( request.Area == CaptureNames.RegionArea )
            {
                result = request.Fail( WorkerNoticeId.RegionUsesOverlayPicker );
            }
            else if ( config.Format is not (ImageFormats.Png or ImageFormats.Jpg or ImageFormats.Jpeg) )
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

            if ( IsOperationCurrent( controller, request.Operation, stop ) )
            {
                CapturePermissionDenied = result.Failure?.Feedback is PreviewCaptureNotice { Reason: PreviewCaptureFailure.PermissionDenied };
                TellHostNotice( CaptureDescription( result, controller.UiText ) );
            }

            return result;
        }, authorize: CanAuthorizeScreenshot( request, capture, target, config.Format ) );
    }

    private static bool CanAuthorizeScreenshot( CaptureScreen request, IPreviewScreenCapture? capture, PreviewCaptureTarget? target, string format ) =>
        request.Area != CaptureNames.RegionArea && capture is not null && target is not null &&
        format is ImageFormats.Png or ImageFormats.Jpg or ImageFormats.Jpeg;

    private PreviewCaptureTarget? ReadCaptureTarget( )
    {
        try
        {
            return CaptureTargetRequested?.Invoke( );
        }
        catch ( Exception error ) when ( error is not OutOfMemoryException )
        {
            Console.Error.WriteLine( $"The capture display could not be read: {error.Message}" );

            return null;
        }
    }

    internal static string CaptureDescription( OperationCompletion<OperationMessage> result, UiText text )
    {
        return result.TryGetValue( out var message ) ? message.Describe( text ) : result.Describe( text );
    }

    private void RememberCaptureIntent( string command )
    {
        if ( IsRegionCommand( command ) || command is CommandNames.CopyAnnotatedScreenPng or
             CommandNames.SaveAnnotatedScreenPng or CommandNames.ReviewAnnotatedScreenPng )
        {
            _captureRetryCommand = command;
        }
    }

    private static bool RequiresCaptureAuthorization( string command ) => IsRegionCommand( command ) ||
        command is CommandNames.ToggleFreeze or CommandNames.ZoomIn or CommandNames.PickScreenColor;

    private bool IsRetryingPickerSample( string command ) => command == CommandNames.PickScreenColor &&
        Controller.State.Surfaces.Contains( new( global::SharpMarker.Interaction.Names.TokenNames.Picker ) );

    internal static bool IsRegionCommand( string command ) => command is CommandNames.CaptureClipboardRegion or CommandNames.CaptureFileRegion or
        CommandNames.CaptureClipboardSelection or CommandNames.CaptureFileSelection or CommandNames.CaptureSelection or
        CommandNames.CaptureRegionInteractive or CommandNames.CaptureRegionObject or CommandNames.CopyTextFromScreen;

    private bool IsPickingCaptureRegion( ) => IsRegionCommand( _captureRetryCommand ) &&
        Controller.State.Surfaces.Items.Any( surface => surface.Id.Value == CaptureNames.RegionPickerSurface );

    // Text is the only region picker that requests an unverified freeze, including routed shortcuts and toolbar commands.
    private bool IsPickingTextRegion( CaptureBackground request ) => request is { RequireVerified: false, Redaction: false } &&
        Controller.State.Surfaces.Contains( new( CaptureNames.RegionPickerSurface ) );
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
