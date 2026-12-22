using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction;
using SharpMarker.Services.Capture;
using ImageFormats = SharpMarker.Services.TokenNames;

namespace SharpMarker.DesktopPreview;

/// <summary>
/// A session's capture through a platform display adapter: the selected display as PNG, verified region freezes and the text read from
/// them. The session keeps the host hooks, the operations and the frozen desktop, and this class reads them through it.
/// </summary>
internal sealed partial class PreviewSessionDisplayCapture( PreviewSession session, IPreviewDisplayCapture? displayCapture,
    PreviewExportService exports, TimeProvider time )
{
    internal IPreviewDisplayCapture? DisplayCapture => displayCapture;

    internal bool HasDisplayCapture => DisplayCapture?.IsAvailable == true;

    /// <summary>Why this host cannot run the command, for the menus and the command panel; null when it can.</summary>
    internal WorkerNoticeId? CommandRefusal( string command )
    {
        if ( PreviewEffectExecutor.IsPendingCommand( command ) )
        {
            return WorkerNoticeId.FeatureUnavailable;
        }

        return DisplayCapture is null ? null : DisplayCaptureRefusal( command );
    }

    private WorkerNoticeId? DisplayCaptureRefusal( string command )
    {
        if ( command is CommandNames.CaptureFullScreen or CommandNames.CaptureClipboardFull or CommandNames.CaptureFileFull or CommandNames.ReportProblem )
        {
            return HasDisplayCapture ? null : WorkerNoticeId.DirectCaptureUnavailable;
        }

        if ( command == CommandNames.CopyTextFromScreen )
        {
            return DisplayTextRefusal( );
        }

        if ( PreviewCaptureRetry.IsRegionCommand( command ) )
        {
            return HasDisplayRegions ? null : WorkerNoticeId.CaptureRegionAlignmentRequired;
        }

        return command is CommandNames.CaptureActiveWindow or CommandNames.CaptureAllMonitors or
            CommandNames.CopyAnnotatedScreenPng or CommandNames.SaveAnnotatedScreenPng or CommandNames.ReviewAnnotatedScreenPng or
            CommandNames.ToggleFreeze or CommandNames.ToggleFreezeMonitor or CommandNames.PickScreenColor or CommandNames.RecordScreen
            ? WorkerNoticeId.DirectCaptureUnavailable
            : null;
    }

    internal Task RunDisplayCapture( CaptureScreen request, IPreviewDisplayCapture capture )
    {
        var controller = session.Controller;
        var target = ReadDisplayCaptureTarget( );
        if ( session.IsDisposed || !ReferenceEquals( controller, session.Controller ) )
        {
            return Task.CompletedTask;
        }

        if ( !capture.IsAvailable || request.Area != CaptureNames.FullArea )
        {
            return session.RunOperation( request, _ => Task.FromResult<OperationCompletion>( request.Fail( WorkerNoticeId.DirectCaptureUnavailable ) ) );
        }

        var job = PreviewCaptureJob.For( session, request );
        var assets = session.CaptureDesktopAssets( job.Snapshot );

        return session.RunRetainedCapture( request, assets, async stop =>
        {
            var result = await CaptureDisplayPng( request, capture, target, job, assets, stop );
            if ( session.IsOperationCurrent( controller, request.Operation, stop ) )
            {
                session.TellHostNotice( PreviewSession.CaptureDescription( result, controller.UiText ) );
            }

            return result;
        }, suppress: target is not null );
    }

    private PreviewDisplayCaptureTarget? ReadDisplayCaptureTarget( )
    {
        try
        {
            return session.DisplayCaptureTargetRequested?.Invoke( );
        }
        catch ( Exception error ) when ( error is not OutOfMemoryException )
        {
            session.Links.Failures.Report( PreviewFailureNames.CaptureTarget, error );

            return null;
        }
    }

    /// <summary>Keeps the preview's windows out of the capture until disposed; null when the host refuses or fails to.</summary>
    private IDisposable? ExcludeDisplayCaptureWindows( )
    {
        try
        {
            return session.ExcludeDisplayCaptureWindowsRequested?.Invoke( );
        }
        catch ( Exception error ) when ( error is not OutOfMemoryException )
        {
            session.Links.Failures.Report( PreviewFailureNames.CaptureExclusion, error );

            return null;
        }
    }

    private async Task<OperationCompletion<OperationMessage>> CaptureDisplayPng( CaptureScreen request, IPreviewDisplayCapture capture,
        PreviewDisplayCaptureTarget? target, PreviewCaptureJob job, PreviewCaptureAssets assets, CancellationToken stop )
    {
        if ( target is null )
        {
            return request.Fail( WorkerNoticeId.CaptureDisplayChanged );
        }

        var captured = await AcquireDisplayFrameAsync( capture, target, stop );
        if ( captured.Frame is not { } frame )
        {
            return request.Fail( captured.Failure ?? new FixedWorkerNotice( WorkerNoticeId.ScreenshotIncomplete ) );
        }

        if ( request.ProblemReport )
        {
            return await Task.Run( ( ) => exports.SaveProblemReport( frame.Pixels, job, assets, stop ), stop );
        }

        var pixels = await Task.Run( ( ) => ComposeCapture( frame.Pixels, job, assets, stop ), stop );
        if ( pixels.Pixels is not { } composed )
        {
            return request.Fail( pixels.Failure ?? new FixedWorkerNotice( WorkerNoticeId.ScreenshotIncomplete ) );
        }

        var png = await Task.Run( ( ) => CapturePixels.Png( composed ), stop );
        if ( png is null )
        {
            return request.Fail( WorkerNoticeId.ScreenshotIncomplete );
        }

        stop.ThrowIfCancellationRequested( );
        if ( !target.Matches( ReadDisplayCaptureTarget( ) ) )
        {
            return request.Fail( WorkerNoticeId.CaptureDisplayChanged );
        }

        var drawings = job.Config.IncludeDrawings && AnnotatedDesktopCapture.HasContent( job.Snapshot );

        return await exports.DeliverCaptureAsync( png, png, request.Sink, job.Config with { Format = ImageFormats.Png }, job.Name, stop, drawings );
    }

    private static DirectCaptureResult ComposeCapture( RasterPixels pixels, PreviewCaptureJob job, PreviewCaptureAssets assets, CancellationToken stop )
    {
        var read = new DirectCaptureResult( pixels, true, null );
        if ( !job.Config.IncludeDrawings || !AnnotatedDesktopCapture.HasContent( job.Snapshot ) )
        {
            return read;
        }

        return AnnotatedDesktopCapture.Compose( read, pixels, job.Snapshot, job.Snapshot.Document.Active, job.Viewport,
            id => assets.Read( id, stop ), job.Antialiasing, job.Colors, stop );
    }

    private async Task<PreviewDisplayCaptureResult> AcquireDisplayFrameAsync( IPreviewDisplayCapture capture, PreviewDisplayCaptureTarget target,
        CancellationToken stop )
    {
        using var exclusion = ExcludeDisplayCaptureWindows( );
        if ( exclusion is null )
        {
            return new( null, WorkerNoticeId.CaptureWindowsNotExcluded );
        }

        var captured = await capture.CaptureAsync( target, stop );
        stop.ThrowIfCancellationRequested( );
        if ( captured.Frame is not { } frame )
        {
            return captured;
        }

        if ( !target.Matches( frame.Target ) || !target.Matches( ReadDisplayCaptureTarget( ) ) )
        {
            return new( null, WorkerNoticeId.CaptureDisplayChanged );
        }

        var pixels = frame.Pixels;
        var bounds = target.Display.Bounds;

        return pixels.Width == bounds.Width && pixels.Height == bounds.Height &&
               pixels.Width > 0 && pixels.Height > 0 && pixels.Bgra.Length == ( long ) pixels.Width * pixels.Height * 4
            ? captured
            : new( null, WorkerNoticeId.ScreenshotIncomplete );
    }
}
