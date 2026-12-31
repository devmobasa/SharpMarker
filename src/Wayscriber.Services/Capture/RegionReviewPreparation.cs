using Wayscriber.Domain;
using Wayscriber.Interaction.Canvas;
using Wayscriber.Interaction.Capture;
using Wayscriber.Interaction.Operations;
using Wayscriber.Interaction.Runtime.Core;
using Wayscriber.Rendering;

namespace Wayscriber.Services.Capture;

/// <summary>Two immutable versions of the same frozen crop; review never captures the desktop again.</summary>
public static class RegionReviewPreparation
{
    public static ReviewImage Prepare( RasterPixels desktop, Session snapshot, Viewport viewport, Rect2 region, Func<AssetId, ReadOnlyMemory<byte>?> assets,
        bool includeDrawings, CancellationToken stop, bool antialiasing = true, InkColors? colors = null, Func<AssetId, bool>? hasFrozenAsset = null )
    {
        stop.ThrowIfCancellationRequested( );
        var frozen = RequireFrozen( viewport, assets, hasFrozenAsset );
        var scene = snapshot.Document.Active;
        var (crop, sx, sy) = RegionCrop( desktop, viewport.Size, region );

        var image = PrepareCrop( desktop, crop, WorkerNoticeId.ReviewRegion );
        stop.ThrowIfCancellationRequested( );

        // Picker coordinates belong to the original desktop, even when it was selected through a zoomed viewport, on this monitor's part of
        // the canvas.
        var backdrop = snapshot.Document.BackdropOf( scene );
        var original = backdrop.IsLive ? viewport.Reset( ) with { Frozen = viewport.Frozen } : viewport;
        var bounds = SceneBounds( new Rect2( crop.Left / sx, crop.Top / sy, crop.Right / sx, crop.Bottom / sy ), backdrop, viewport );

        ReviewImage? drawings;
        WorkerNotice? failure;
        if ( CanReuseRawCrop( scene, backdrop, colors ) )
        {
            drawings = image with { Caption = WorkerNoticeId.ReviewRegionDrawings };
            failure = null;
        }
        else
        {
            (drawings, failure) = PrepareDrawings( desktop, snapshot, original, frozen.Asset, crop, assets, antialiasing, colors, stop );
        }

        stop.ThrowIfCancellationRequested( );

        return image with { Region = new( drawings, scene.Id, bounds, includeDrawings && drawings is not null ) { DrawingsFailure = failure } };
    }

    /// <summary>
    /// Crops the frozen desktop with its drawings for a direct region capture, without encoding intermediate raw or preview PNGs.
    /// </summary>
    public static (RasterPixels? Pixels, WorkerNotice? Failure) RenderDrawingsCrop( RasterPixels desktop, Session snapshot, Viewport viewport,
        Rect2 region, Func<AssetId, ReadOnlyMemory<byte>?> assets, CancellationToken stop, bool antialiasing = true, InkColors? colors = null,
        Func<AssetId, bool>? hasFrozenAsset = null )
    {
        stop.ThrowIfCancellationRequested( );
        var frozen = RequireFrozen( viewport, assets, hasFrozenAsset );
        var (crop, _, _) = RegionCrop( desktop, viewport.Size, region );
        var scene = snapshot.Document.Active;
        var backdrop = snapshot.Document.BackdropOf( scene );
        if ( CanReuseRawCrop( scene, backdrop, colors ) )
        {
            return CropDirect( desktop, crop );
        }

        var original = backdrop.IsLive ? viewport.Reset( ) with { Frozen = viewport.Frozen } : viewport;
        var (annotated, failure) = RenderAnnotated( desktop, snapshot, original, frozen.Asset, assets, antialiasing, colors, stop );
        if ( annotated is null )
        {
            return (null, failure);
        }

        return CropDirect( annotated.Value, crop );
    }

    private static FrozenBackground RequireFrozen( Viewport viewport, Func<AssetId, ReadOnlyMemory<byte>?> assets, Func<AssetId, bool>? hasFrozenAsset )
    {
        var frozenAvailable = hasFrozenAsset ?? (id => assets( id ) is { IsEmpty: false });
        if ( viewport.Frozen is not { Verified: true } frozen || !frozenAvailable( frozen.Asset ) )
        {
            throw new ArgumentException( "Region review needs the verified frozen desktop" );
        }

        return frozen;
    }

    private static (PixelCrop Crop, float ScaleX, float ScaleY) RegionCrop( RasterPixels desktop, Size2 size, Rect2 region )
    {
        var within = region.Intersect( new( 0, 0, size.Width, size.Height ) );
        if ( within is not { Width: > 0, Height: > 0 } selected || size.Width <= 0 || size.Height <= 0 )
        {
            throw new ArgumentException( "The region must lie inside the frozen desktop" );
        }

        var sx = desktop.Width / size.Width;
        var sy = desktop.Height / size.Height;
        var crop = new PixelCrop( Math.Clamp( ( int ) MathF.Floor( selected.Left * sx + .001f ), 0, desktop.Width - 1 ),
            Math.Clamp( ( int ) MathF.Floor( selected.Top * sy + .001f ), 0, desktop.Height - 1 ),
            Math.Clamp( ( int ) MathF.Ceiling( selected.Right * sx - .001f ), 1, desktop.Width ),
            Math.Clamp( ( int ) MathF.Ceiling( selected.Bottom * sy - .001f ), 1, desktop.Height ) );

        return (crop, sx, sy);
    }

    private static (RasterPixels? Pixels, WorkerNotice? Failure) CropDirect( RasterPixels source, PixelCrop crop )
    {
        if ( source.Bgra.Length != ( long ) source.Width * source.Height * CapturePixels.BytesPerPixel ||
             CapturePixels.Crop( source, crop ) is not { } cropped )
        {
            return (null, new DrawingsUnavailableNotice( new DiagnosticWorkerNotice( "The crop could not be extracted" ) ));
        }

        return (cropped, null);
    }

    private static bool CanReuseRawCrop( Scene scene, Backdrop backdrop, InkColors? colors ) =>
        backdrop.IsLive && scene.Shapes.IsEmpty && colors is null or { ApplyToCanvas: false };

    /// <summary>
    /// Where the crop stands in the scene: over its own monitor's desktop for the live desktop, and where the screen showed it on a board.
    /// </summary>
    private static Rect2 SceneBounds( Rect2 crop, Backdrop backdrop, Viewport viewport )
    {
        if ( backdrop.IsLive )
        {
            return crop.Translate( viewport.TopLeft );
        }

        return Rect2.FromPoints( viewport.ToScene( new Point2( crop.Left, crop.Top ) ), viewport.ToScene( new Point2( crop.Right, crop.Bottom ) ) );
    }

    private static (ReviewImage? Image, WorkerNotice? Failure) PrepareDrawings( RasterPixels desktop, Session snapshot, Viewport viewport,
        AssetId frozenAsset, PixelCrop crop, Func<AssetId, ReadOnlyMemory<byte>?> assets, bool antialiasing, InkColors? colors, CancellationToken stop )
    {
        var (annotated, failure) = RenderAnnotated( desktop, snapshot, viewport, frozenAsset, assets, antialiasing, colors, stop );
        if ( annotated is null )
        {
            return (null, failure);
        }

        try
        {
            var image = PrepareCrop( annotated.Value, crop, WorkerNoticeId.ReviewRegionDrawings );

            return (image, null);
        }
        catch ( Exception error ) when ( error is ArgumentException or InvalidOperationException or IOException )
        {
            return (null, new DrawingsUnavailableNotice( new DiagnosticWorkerNotice( error.Message ) ));
        }
    }

    private static (RasterPixels? Pixels, WorkerNotice? Failure) RenderAnnotated( RasterPixels desktop, Session snapshot, Viewport viewport,
        AssetId frozenAsset, Func<AssetId, ReadOnlyMemory<byte>?> assets, bool antialiasing, InkColors? colors, CancellationToken stop )
    {
        try
        {
            var scene = snapshot.Document.Active;
            var missing = ExportPreparationService.MissingImage( scene, snapshot.Document.Assets, assets );
            if ( missing is not null )
            {
                return (null, new DrawingsUnavailableNotice( missing ));
            }

            var backdrop = snapshot.Document.BackdropOf( scene );
            var annotated = DocumentRaster.RenderOverDesktop( scene, backdrop, viewport, frozenAsset, desktop, assets,
                id => snapshot.Document.Assets.GetValueOrDefault( id ), antialiasing, stop, colors );

            return (annotated, null);
        }
        catch ( Exception error ) when ( error is ArgumentException or InvalidOperationException or IOException )
        {
            return (null, new DrawingsUnavailableNotice( new DiagnosticWorkerNotice( error.Message ) ));
        }
    }

    private static ReviewImage PrepareCrop( RasterPixels source, PixelCrop crop, WorkerNotice label )
    {
        using var bitmap = ExportPixels.CropBitmap( source, crop );
        var encoded = ExportPixels.TryEncodePng( bitmap );
        if ( encoded is null )
        {
            throw new ArgumentException( "The crop could not be extracted" );
        }

        bitmap.SetImmutable( );

        return ExportPixels.Prepare( encoded, bitmap, label );
    }
}
