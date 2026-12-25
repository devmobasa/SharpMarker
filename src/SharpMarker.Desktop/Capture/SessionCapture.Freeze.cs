using System.Security.Cryptography;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction;

namespace SharpMarker.Desktop;

internal sealed partial class SessionCapture
{
    internal void ExecuteFreezeEffect( CaptureBackground request ) => CaptureWork = RunBackgroundCapture( request );

    internal Task RunBackgroundCapture( CaptureBackground request )
    {
        _session.CheckOwner( );

        if ( Display.DisplayCapture is { } displayCapture )
        {
            return Display.RunDisplayFreeze( request, displayCapture );
        }

        var controller = _session.Controller;
        var capture = ScreenCapture;
        var kept = request.KeptAsset is { } asset && _frozen.CurrentAsset == asset ? _frozen.ReadPixels( asset ) : null;
        var target = ReadCaptureTarget( );
        if ( _session.IsDisposed || !ReferenceEquals( controller, _session.Controller ) )
        {
            return Task.CompletedTask;
        }

        if ( IsPickingTextRegion( request ) )
        {
            _captureRetryCommand = CommandNames.CopyTextFromScreen;
        }
        else if ( !IsPickingCaptureRegion( ) )
        {
            _captureRetryCommand = request.RequireVerified || request.Redaction ? CommandNames.ToggleFreeze : CommandNames.ZoomIn;
        }

        return _session.RunOperation( request, async stop =>
        {
            OperationCompletion<FrozenCaptured> result;
            if ( capture is null )
            {
                result = request.Fail( PreviewCaptureNotice.Unavailable );
            }
            else if ( target is null )
            {
                result = request.Fail( new PreviewCaptureNotice( PreviewCaptureFailure.DisplayChanged ) );
            }
            else if ( request.KeptAsset is not null && kept is null )
            {
                result = request.Fail( WorkerNoticeId.DesktopCaptureFailed );
            }
            else
            {
                var captured = await capture.CaptureBackgroundAsync( target, stop );
                result = BackgroundResult( request, captured, kept );
            }

            if ( _session.IsOperationCurrent( controller, request.Operation, stop ) )
            {
                if ( result.Failure is not null )
                {
                    CapturePermissionDenied = result.Failure.Feedback is PreviewCaptureNotice { Reason: PreviewCaptureFailure.PermissionDenied };
                    _session.TellHostNotice( result.Describe( controller.UiText ) );
                }
            }

            return result;
        }, suppress: true );
    }

    private static OperationCompletion<FrozenCaptured> BackgroundResult( CaptureBackground request, PreviewCaptureResult result, RasterPixels? kept )
    {
        if ( result.Pixels is not { } captured )
        {
            return request.Fail( new PreviewCaptureNotice( result.Failure ) );
        }

        // One canvas participates on Mac. EveryMonitor therefore has no other participating output to capture.
        var asset = request.KeptAsset ?? NewFrozenAsset( );
        var pixels = kept ?? captured;

        return new FrozenCaptured( request.Scene, new( asset, true ), ReadOnlyMemory<byte>.Empty, pixels );
    }

    internal static AssetId NewFrozenAsset( ) => new( Convert.ToHexStringLower( RandomNumberGenerator.GetBytes( FreezeNames.AssetIdBytes ) ) );

    private static class FreezeNames
    {
        internal const int AssetIdBytes = 32;
    }
}
