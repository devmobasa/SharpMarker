using SharpMarker.Interaction.Operations;
using SharpMarker.Services.Capture;

namespace SharpMarker.App;

internal static class CaptureCompletion
{
    internal static OperationCompletion<OperationMessage> Screenshot( CaptureDeliveryResult result, bool annotated, bool allowPortalFallback )
    {
        if ( annotated && allowPortalFallback && IsDirectFailure( result ) )
        {
            return new OperationFailure( new CaptureNeedsDirectNotice( result.Feedback ) );
        }

        return From( result, result.Exit );
    }

    private static bool IsDirectFailure( CaptureDeliveryResult result ) =>
        result is
        {
            Success: false, SavedPath: null, Feedback: CaptureBackendsFailedNotice or FixedWorkerNotice
            {
                Kind: WorkerNoticeId.DirectCaptureUnavailable or WorkerNoticeId.NativeCaptureDisabled or WorkerNoticeId.NativeCaptureUnavailable or
                WorkerNoticeId.NativeCaptureTimeout or WorkerNoticeId.NativeCaptureNoOutput or WorkerNoticeId.ScreenCaptureInexact or
                WorkerNoticeId.ActiveWindowNotLocated
            }
        };

    internal static OperationCompletion<OperationMessage> From( CaptureDeliveryResult result, bool exit, WorkerNotice? message = null )
    {
        var feedback = message ?? result.Feedback;
        if ( !result.Success )
        {
            return new OperationFailure( feedback ) { SavedPath = result.SavedPath };
        }

        return new OperationMessage( feedback, exit, result.SavedPath );
    }
}
