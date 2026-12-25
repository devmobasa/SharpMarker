using SharpMarker.Config;
using SharpMarker.Interaction;

namespace SharpMarker.Desktop;

internal sealed partial class SessionCapture
{
    internal Func<Task> CaptureActivationRequested { get; set; } = ( ) => Task.CompletedTask;

    internal Task CapturePermissionWork { get; private set; } = Task.CompletedTask;

    internal bool IsCaptureAccessMissing => ScreenCapture is { } capture ? !capture.HasAccess : CapturePermissionDenied;

    internal PreviewCaptureSettings CaptureSettings { get; } = new( );

    private bool _captureSettingsOpened;

    private long _capturePermissionEpoch;

    internal void AdvancePermissionEpoch( ) => _capturePermissionEpoch++;

    private async Task<bool> ResolveCaptureAccessAsync( Func<bool>? request = null, CancellationToken stop = default )
    {
        _session.CheckOwner( );
        stop.ThrowIfCancellationRequested( );
        var controller = _session.Controller;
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
                _session.CheckOwner( );
                stop.ThrowIfCancellationRequested( );
                if ( !CanResolveCaptureAccess( controller, epoch ) )
                {
                    return false;
                }

                _session.TellHostNotice( MacCapturePermissionText.For( controller.UiText.Language ).Purpose );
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
            _session.Links.Failures.Report( PreviewFailureNames.CapturePermission, error );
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
        !_session.IsDisposed && epoch == _capturePermissionEpoch && ReferenceEquals( controller, _session.Controller );

    internal Task RunAuthorizedCapture( OperationRequest request, Func<CancellationToken, Task<OperationCompletion>> worker,
        bool suppress = false, Func<bool>? authorize = null )
    {
        return _session.RunOperation( request, worker, suppress, async stop =>
        {
            var granted = await ResolveCaptureAccessAsync( authorize, stop );
            stop.ThrowIfCancellationRequested( );
            if ( granted )
            {
                return null;
            }

            CapturePermissionDenied = true;
            var notice = new PreviewCaptureNotice( PreviewCaptureFailure.PermissionDenied );
            _session.TellHostNotice( notice.Format( _session.Controller.UiText ) );

            return request.Fail( notice );
        } );
    }
}
