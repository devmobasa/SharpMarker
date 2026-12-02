using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction;
using SharpMarker.Platform.Mac;
using SkiaSharp;

namespace SharpMarker.DesktopPreview;

internal sealed partial class PreviewSession
{
    internal Func<CancellationToken, Task>? SampleFrameRequested { get; set; }

    internal Func<Point2, PreviewCaptureTarget, PreviewSampleLocation?>? SampleLocationRequested { get; set; }

    private Task RunScreenSample( SampleScreen request )
    {
        CheckOwner( );
        var controller = Controller;
        _captureRetryCommand = CommandNames.PickScreenColor;

        return RunOperation( request, async stop =>
        {
            if ( SampleFrameRequested is { } present )
            {
                await present( stop )
                    .WaitAsync( stop );
            }

            stop.ThrowIfCancellationRequested( );
            if ( !IsOperationCurrent( controller, request.Operation, stop ) )
            {
                return request.Fail( WorkerNoticeId.OperationCanceled );
            }

            var target = ReadCaptureTarget( );
            var location = LocateSample( request.Point, target );
            if ( !IsOperationCurrent( controller, request.Operation, stop ) )
            {
                return request.Fail( WorkerNoticeId.OperationCanceled );
            }

            var renderedTarget = Target;
            var owned = OwnedSample( request.Point );
            var requestAccess = owned is not { A: byte.MaxValue };
            var result = await ReadScreenSampleAsync( request, target, location, requestAccess, stop );
            stop.ThrowIfCancellationRequested( );
            if ( !IsSampleCurrent( controller, request.Operation, renderedTarget, stop ) )
            {
                result.Dispose( );

                return request.Fail( WorkerNoticeId.OperationCanceled );
            }

            // Like Linux, direct capture wins. Only an opaque composed pixel can answer when desktop capture fails.
            if ( result.Failure is not null && owned is { A: byte.MaxValue } opaque )
            {
                result.Dispose( );
                result = OperationCompletion.Of( opaque );
            }

            CapturePermissionDenied = result.Failure?.Feedback is PreviewCaptureNotice { Reason: PreviewCaptureFailure.PermissionDenied };
            if ( result.Failure is not null )
            {
                TellHostNotice( result.Describe( controller.UiText ) );
            }

            return result;
        } );
    }

    private bool IsSampleCurrent( InteractionController controller, OperationId operation, SKBitmap? renderedTarget, CancellationToken stop ) =>
        ReferenceEquals( renderedTarget, Target ) && IsOperationCurrent( controller, operation, stop );

    private PreviewSampleLocation? LocateSample( Point2 point, PreviewCaptureTarget? target )
    {
        if ( target is not null && SampleLocationRequested is { } locate )
        {
            return locate( point, target );
        }

        return new( point, Controller.State.Viewport.Size );
    }

    private async Task<OperationCompletion<Rgba>> ReadScreenSampleAsync( SampleScreen request, PreviewCaptureTarget? target,
        PreviewSampleLocation? location, bool requestAccess, CancellationToken stop )
    {
        if ( ScreenCapture is not { } capture )
        {
            return request.Fail( PreviewCaptureNotice.Unavailable );
        }

        if ( target is null || location is null )
        {
            return request.Fail( new PreviewCaptureNotice( PreviewCaptureFailure.DisplayChanged ) );
        }

        if ( requestAccess && !await ResolveCaptureAccessAsync( stop: stop ) )
        {
            return request.Fail( new PreviewCaptureNotice( PreviewCaptureFailure.PermissionDenied ) );
        }

        stop.ThrowIfCancellationRequested( );
        if ( !CanRestoreOperations )
        {
            return request.Fail( WorkerNoticeId.OperationCanceled );
        }

        return await capture.SampleAsync( target, location, _time, stop );
    }

    private Rgba? OwnedSample( Point2 point )
    {
        if ( Target is not { } target || !float.IsFinite( point.X ) || !float.IsFinite( point.Y ) )
        {
            return null;
        }

        var size = Controller.State.Viewport.Size;
        var x = ( int ) MathF.Floor( point.X * target.Width / size.Width );
        var y = ( int ) MathF.Floor( point.Y * target.Height / size.Height );
        if ( x < 0 || y < 0 || x >= target.Width || y >= target.Height )
        {
            return null;
        }

        var color = target.GetPixel( x, y );

        return new( color.Red, color.Green, color.Blue, color.Alpha );
    }
}

internal sealed record PreviewSampleLocation( Point2 Point, Size2 Size );
