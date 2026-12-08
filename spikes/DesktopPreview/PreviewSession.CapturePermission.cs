using SharpMarker.Config;
using SharpMarker.Interaction;

namespace SharpMarker.DesktopPreview;

internal sealed partial class PreviewSession
{
    internal Func<Task> CaptureActivationRequested { get; set; } = ( ) => Task.CompletedTask;

    internal Task CapturePermissionWork { get; private set; } = Task.CompletedTask;

    internal bool IsCaptureAccessMissing => ScreenCapture is { } capture ? !capture.HasAccess : CapturePermissionDenied;

    internal Func<MacCapturePermissionText, IDisposable?>? CaptureSettingsHelper { get; set; }

    private bool _captureSettingsOpened;

    private long _capturePermissionEpoch;

    private async Task<bool> ResolveCaptureAccessAsync( Func<bool>? request = null, CancellationToken stop = default )
    {
        CheckOwner( );
        stop.ThrowIfCancellationRequested( );
        var controller = Controller;
        var epoch = _capturePermissionEpoch;
        var capture = ScreenCapture;
        if ( capture is null && request is null )
        {
            return true;
        }

        var granted = false;
        try
        {
            granted = capture?.HasAccess == true;
            if ( !granted )
            {
                await CaptureActivationRequested( );
                CheckOwner( );
                stop.ThrowIfCancellationRequested( );
                if ( !CanResolveCaptureAccess( controller, epoch ) )
                {
                    return false;
                }

                TellHostNotice( MacCapturePermissionText.For( controller.UiText.Language ).Purpose );
            }

            if ( request is not null )
            {
                granted = request( );
            }
            else if ( !granted )
            {
                granted = capture!.AuthorizeBackgroundCapture( );
            }
        }
        catch ( Exception error ) when ( error is not (OutOfMemoryException or OperationCanceledException) )
        {
            granted = false;
            Console.Error.WriteLine( "Screen Recording authorization failed: " + error.Message );
        }

        stop.ThrowIfCancellationRequested( );
        if ( !CanResolveCaptureAccess( controller, epoch ) )
        {
            return false;
        }

        if ( granted )
        {
            controller.ConfigureTourPermission( null );
            _captureSettingsOpened = false;
        }
        else if ( !_captureSettingsOpened )
        {
            _ = OpenCaptureSettingsAsync( );
        }

        return granted;
    }

    private bool CanResolveCaptureAccess( InteractionController controller, long epoch ) =>
        !_disposed && epoch == _capturePermissionEpoch && ReferenceEquals( controller, Controller );

    private Task RunAuthorizedCapture( OperationRequest request, Func<CancellationToken, Task<OperationCompletion>> worker,
        bool suppress = false, Func<bool>? authorize = null )
    {
        return RunOperation( request, worker, suppress, async stop =>
        {
            var granted = await ResolveCaptureAccessAsync( authorize, stop );
            stop.ThrowIfCancellationRequested( );
            if ( granted )
            {
                return null;
            }

            CapturePermissionDenied = true;
            var notice = new PreviewCaptureNotice( PreviewCaptureFailure.PermissionDenied );
            TellHostNotice( notice.Format( Controller.UiText ) );

            return request.Fail( notice );
        } );
    }
}
