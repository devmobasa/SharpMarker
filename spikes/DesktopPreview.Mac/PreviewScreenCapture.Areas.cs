using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction;
using SharpMarker.Services.Capture;

namespace SharpMarker.DesktopPreview;

internal sealed partial class PreviewScreenCapture
{
    private PreviewCaptureWindow? _activeWindow;

    private int? _activeProcessId;

    /// <summary>Remember the external target before Draw activates the overlay. No permission prompt or pixel acquisition.</summary>
    public void RememberActiveWindow( )
    {
        if ( catalog is { } source )
        {
            var desktop = source.Read( );
            UpdateActiveWindow( desktop.ToPreview( ), beforeActivation: true );
        }
    }

    private void UpdateActiveWindow( PreviewDesktopSnapshot desktop, bool beforeActivation = false )
    {
        if ( desktop.FrontmostProcessId != Environment.ProcessId )
        {
            _activeProcessId = desktop.FrontmostProcessId;
            _activeWindow = desktop.Windows.FirstOrDefault( window =>
                window.ProcessId == desktop.FrontmostProcessId && PreviewCaptureLayout.IsSelectableWindow( window ) );
        }
        else if ( beforeActivation )
        {
            // The controls may already be active. CG's front-to-back ordering among external windows survives their activation.
            var window = desktop.Windows.FirstOrDefault( PreviewCaptureLayout.IsSelectableWindow );
            if ( window is not null )
            {
                _activeWindow = window;
                _activeProcessId = window.ProcessId;
            }
        }
    }

    internal PreviewDesktopCapture? CreateDesktop( PreviewCaptureTarget target, Size2 viewport, PreviewDesktopSnapshot? desktop )
    {
        var display = PreviewCaptureLayout.Selected( desktop?.Displays, target, viewport );

        return display is null ? null : new( capture, catalog, target, display, desktop );
    }

    IPreviewDesktopCapture? IPreviewScreenCapture.CreateDesktop( PreviewCaptureTarget target, Size2 viewport, PreviewDesktopSnapshot? desktop ) =>
        CreateDesktop( target, viewport, desktop );

    public async Task<OperationCompletion<OperationMessage>> RunAreaAsync( PreviewCaptureTarget target, CaptureScreen request, PreviewCaptureJob job,
        PreviewCaptureAssets assets, CancellationToken stop )
    {
        stop.ThrowIfCancellationRequested( );
        if ( !request.ProblemReport && catalog is null && request.Area == CaptureNames.FullArea && !job.Config.IncludeDrawings )
        {
            return await RunAsync( target, request.Sink, job.Config, job.Name, stop )
                .ConfigureAwait( false );
        }

        if ( !capture.HasAccess( ) )
        {
            return request.Fail( new PreviewCaptureNotice( PreviewCaptureFailure.PermissionDenied ) );
        }

        stop.ThrowIfCancellationRequested( );
        if ( catalog is null && request.Area is CaptureNames.MonitorsArea or CaptureNames.WindowArea )
        {
            return request.Fail( new PreviewCaptureNotice( PreviewCaptureFailure.DisplayChanged ) );
        }

        var desktop = ReadDesktop( );
        stop.ThrowIfCancellationRequested( );
        UpdateWindowForCapture( request.Area, desktop );
        var window = FindActiveWindow( request.Area, desktop );
        if ( request.Area == CaptureNames.WindowArea && window is null )
        {
            return request.Fail( WorkerNoticeId.ActiveWindowNotLocated );
        }

        var direct = CreateDesktop( target, job.Viewport.Size, desktop );
        if ( direct is null )
        {
            return request.Fail( new PreviewCaptureNotice( PreviewCaptureFailure.DisplayChanged ) );
        }

        return await Task
            .Run( ( ) => CaptureAreaImageAsync( direct, request, job, assets, window, stop ), stop )
            .ConfigureAwait( false );
    }

    private async Task<OperationCompletion<OperationMessage>> CaptureAreaImageAsync( PreviewDesktopCapture direct, CaptureScreen request,
        PreviewCaptureJob job, PreviewCaptureAssets assets, PreviewCaptureWindow? window, CancellationToken stop )
    {
        AnnotatedDesktopCapture? drawings = null;
        if ( !request.ProblemReport && job.Config.IncludeDrawings && AnnotatedDesktopCapture.HasContent( job.Snapshot ) )
        {
            drawings = new( job.Snapshot, job.Viewport, direct.Geometry, id => assets.Read( id, stop ), job.Antialiasing, job.Colors );
        }

        var result = await ReadAreaAsync( direct, drawings, request.Area, window, stop )
            .ConfigureAwait( false );
        if ( result.Pixels is not { } pixels )
        {
            return request.Fail( result.Failure ?? new FixedWorkerNotice( WorkerNoticeId.ScreenshotIncomplete ) );
        }

        if ( !direct.ReadAndValidateLayout( ) || !ReadAndValidateWindow( window ) )
        {
            return request.Fail( new PreviewCaptureNotice( PreviewCaptureFailure.DisplayChanged ) );
        }

        stop.ThrowIfCancellationRequested( );
        if ( request.ProblemReport )
        {
            return _delivery.SaveProblemReport( pixels, job, assets, stop );
        }

        var bytes = CapturePixels.Encode( pixels, job.Config.Format );
        if ( bytes is null )
        {
            return request.Fail( WorkerNoticeId.ScreenshotIncomplete );
        }

        return await DeliverAsync( bytes, request.Sink, job.Config, job.Name, stop, drawings is not null )
            .ConfigureAwait( false );
    }

    private void UpdateWindowForCapture( string area, PreviewDesktopSnapshot? desktop )
    {
        if ( area == CaptureNames.WindowArea && desktop is not null )
        {
            UpdateActiveWindow( desktop );
        }
    }

    private PreviewCaptureWindow? FindActiveWindow( string area, PreviewDesktopSnapshot? desktop )
    {
        if ( area != CaptureNames.WindowArea || desktop is null )
        {
            return null;
        }

        if ( _activeWindow is { } active )
        {
            return desktop.Windows.FirstOrDefault( window => window.Id == active.Id && window.ProcessId == active.ProcessId &&
                PreviewCaptureLayout.IsSelectableWindow( window ) );
        }

        return desktop.Windows.FirstOrDefault( window => window.ProcessId == _activeProcessId && PreviewCaptureLayout.IsSelectableWindow( window ) );
    }

    private bool ReadAndValidateWindow( PreviewCaptureWindow? window )
    {
        if ( window is null )
        {
            return true;
        }

        var desktop = ReadDesktop( );

        return desktop?.Windows.Contains( window ) == true;
    }

    private static async Task<AreaPixels> ReadAreaAsync( PreviewDesktopCapture desktop, AnnotatedDesktopCapture? drawings, string area,
        PreviewCaptureWindow? window, CancellationToken stop )
    {
        var geometry = desktop.Geometry;
        var region = CaptureArea( desktop, area, window );
        var read = await desktop
            .CaptureAsync( AreaNames.ReadBudget, stop )
            .ConfigureAwait( false );

        read = drawings?.Draw( read, geometry, stop ) ?? read;
        if ( !read.Verified || read.Pixels is not { } own )
        {
            return new( null, read.Failure );
        }

        if ( area == CaptureNames.FullArea )
        {
            return new( own, null );
        }

        if ( CapturePixels.Crop( own, geometry, region ) is { } cropped )
        {
            return new( cropped, null );
        }

        var crossing = CrossingDisplays( desktop, region );
        if ( WorkingBytes( own, region, geometry, crossing ) > AreaNames.MaximumWorkingBytes )
        {
            return new( null, new FixedWorkerNotice( WorkerNoticeId.ScreenshotIncomplete ) );
        }

        var sources = new List<(CaptureGeometry, RasterPixels)>( );
        foreach ( var other in crossing )
        {
            var part = await desktop
                .CaptureAsync( AreaNames.ReadBudget, stop, other.Name )
                .ConfigureAwait( false );

            part = drawings?.Draw( part, other, stop ) ?? part;
            if ( !part.Verified || part.Pixels is not { } pixels )
            {
                return new( null, part.Failure );
            }

            sources.Add( (other, pixels) );
        }

        sources.Add( (geometry, own) );
        var scale = ( double ) own.Width / geometry.LogicalWidth;

        return new( CapturePixels.Stitch( region, scale, sources ), null );
    }

    private static Rect2 CaptureArea( PreviewDesktopCapture desktop, string area, PreviewCaptureWindow? window )
    {
        if ( window is not null )
        {
            return PreviewCaptureLayout.Bounds( window.Bounds );
        }

        var selected = desktop.Geometry;
        var bounds = new Rect2( selected.X, selected.Y, selected.X + selected.LogicalWidth, selected.Y + selected.LogicalHeight );
        if ( area != CaptureNames.MonitorsArea )
        {
            return bounds;
        }

        return desktop.Displays.Aggregate( bounds, ( region, display ) => region.Union( PreviewCaptureLayout.Bounds( display.Bounds ) ) );
    }

    private static CaptureGeometry[] CrossingDisplays( PreviewDesktopCapture desktop, Rect2 region ) => desktop.Displays
        .Where( display => PreviewCaptureLayout.Geometry( display ).Name != desktop.Geometry.Name )
        .Reverse( )
        .Where( display => region.Intersect( PreviewCaptureLayout.Bounds( display.Bounds ) ) is { Width: > 0, Height: > 0 } )
        .Select( PreviewCaptureLayout.Geometry )
        .ToArray( );

    private static double WorkingBytes( RasterPixels own, Rect2 region, CaptureGeometry geometry, CaptureGeometry[] others )
    {
        var scale = ( double ) own.Width / geometry.LogicalWidth;
        var result = Math.Ceiling( region.Width * scale ) * Math.Ceiling( region.Height * scale ) * PreviewSizes.BytesPerPixel;
        var sources = own.Bgra.Length + others.Sum( display => ( double ) display.NativePixels * PreviewSizes.BytesPerPixel );
        var largestOther = others
            .Select( display => ( double ) display.NativePixels * PreviewSizes.BytesPerPixel )
            .DefaultIfEmpty( )
            .Max( );
        var largest = Math.Max( own.Bgra.Length, largestOther );

        return sources + result + Math.Max( result, largest ) + largest;
    }

    private sealed record AreaPixels( RasterPixels? Pixels, WorkerNotice? Failure );

    private static class AreaNames
    {
        internal static readonly TimeSpan ReadBudget = TimeSpan.FromSeconds( 1.5 );

        internal const long MaximumWorkingBytes = 1L << 30;
    }
}
