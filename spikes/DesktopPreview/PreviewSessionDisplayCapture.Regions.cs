using SharpMarker.Domain;
using SharpMarker.Interaction;

namespace SharpMarker.DesktopPreview;

internal sealed partial class PreviewSessionDisplayCapture
{
    internal bool HasDisplayRegions => HasDisplayCapture && session.DisplayRegionVisibleRequested?.Invoke( ) == true;

    /// <summary>The verified geometry of the current region freeze. The session's frozen desktop keeps it with its asset or clears it.</summary>
    internal DisplayFreeze? Freeze { get; set; }

    internal Task RunDisplayFreeze( CaptureBackground request, IPreviewDisplayCapture capture )
    {
        var controller = session.Controller;
        var viewport = controller.State.Viewport.Size;
        var target = ReadDisplayCaptureTarget( );
        if ( session.IsDisposed || !ReferenceEquals( controller, session.Controller ) )
        {
            return Task.CompletedTask;
        }

        var picker = controller.State.Surfaces.Contains( new( CaptureNames.RegionPickerSurface ) );
        var geometry = target is not null ? new DisplayRegionGeometry( target, viewport ) : null;
        if ( !picker || request.Redaction || request.KeptAsset is not null || geometry is null || !CurrentRegionGeometry( geometry ) )
        {
            return session.RunOperation( request, _ => Task.FromResult<OperationCompletion>( request.Fail( WorkerNoticeId.CaptureRegionAlignmentRequired ) ) );
        }

        return session.RunOperation( request, async stop =>
        {
            var result = await AcquireDisplayFrameAsync( capture, geometry.Target, stop );
            if ( result.Frame is not { } frame )
            {
                return request.Fail( result.Failure ?? new FixedWorkerNotice( WorkerNoticeId.ScreenshotIncomplete ) );
            }

            if ( !session.IsOperationCurrent( controller, request.Operation, stop ) || !CurrentRegionGeometry( geometry ) )
            {
                return request.Fail( WorkerNoticeId.CaptureDisplayChanged );
            }

            var asset = PreviewSession.NewFrozenAsset( );
            Freeze = new( asset, geometry );

            return OperationCompletion.Of( new FrozenCaptured( request.Scene, new( asset, true ), ReadOnlyMemory<byte>.Empty, frame.Pixels ) );
        }, suppress: true );
    }

    internal DisplayRegionGeometry? FrozenDisplayGeometry( AssetId asset ) =>
        Freeze is { } frozen && frozen.Asset == asset ? frozen.Geometry : null;

    internal bool RegionGeometryValid( DisplayRegionGeometry? geometry ) =>
        DisplayCapture is null || geometry is not null && CurrentRegionGeometry( geometry );

    internal async Task<OperationCompletion> WithRegionGeometry( OperationRequest request, DisplayRegionGeometry? geometry, CancellationToken stop,
        Func<Task<OperationCompletion>> work )
    {
        if ( !RegionGeometryValid( geometry ) )
        {
            return request.Fail( WorkerNoticeId.CaptureDisplayChanged );
        }

        var result = await work( );
        if ( !stop.IsCancellationRequested && RegionGeometryValid( geometry ) )
        {
            return result;
        }

        result.Dispose( );
        stop.ThrowIfCancellationRequested( );

        return request.Fail( WorkerNoticeId.CaptureDisplayChanged );
    }

    private bool CurrentRegionGeometry( DisplayRegionGeometry geometry )
    {
        var target = geometry.Target;
        var bounds = target.Display.Bounds;
        var scale = target.Display.LayoutScale;
        var viewport = geometry.Viewport;

        return session.Controller.State.Viewport.Size == viewport &&
               Math.Abs( viewport.Width * scale - bounds.Width ) <= 1 &&
               Math.Abs( viewport.Height * scale - bounds.Height ) <= 1 &&
               target.Matches( ReadDisplayCaptureTarget( ) ) && session.DisplayRegionAlignmentRequested?.Invoke( target ) == true;
    }

    internal sealed record DisplayRegionGeometry( PreviewDisplayCaptureTarget Target, Size2 Viewport );

    internal sealed record DisplayFreeze( AssetId Asset, DisplayRegionGeometry Geometry );
}
