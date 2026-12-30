using SkiaSharp;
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
    private const int PngQuality = 100;

    public static ReviewImage Prepare( RasterPixels desktop, Session snapshot, Viewport viewport, Rect2 region, Func<AssetId, ReadOnlyMemory<byte>?> assets,
        bool includeDrawings, CancellationToken stop, bool antialiasing = true, InkColors? colors = null, Func<AssetId, bool>? hasFrozenAsset = null )
    {
        stop.ThrowIfCancellationRequested( );
        var frozenAvailable = hasFrozenAsset ?? (id => assets( id ) is { IsEmpty: false });
        if ( viewport.Frozen is not { Verified: true } frozen || !frozenAvailable( frozen.Asset ) )
        {
            throw new ArgumentException( "Region review needs the verified frozen desktop" );
        }

        var scene = snapshot.Document.Active;
        var size = viewport.Size;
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

            var image = PrepareCrop( annotated, crop, WorkerNoticeId.ReviewRegionDrawings );

            return (image, null);
        }
        catch ( Exception error ) when ( error is ArgumentException or InvalidOperationException or IOException )
        {
            return (null, new DrawingsUnavailableNotice( new DiagnosticWorkerNotice( error.Message ) ));
        }
    }

    private static ReviewImage PrepareCrop( RasterPixels source, PixelCrop crop, WorkerNotice label )
    {
        using var bitmap = ExportPixels.CropBitmap( source, crop );
        using var encoded = bitmap.Encode( SKEncodedImageFormat.Png, PngQuality );
        if ( encoded is null )
        {
            throw new ArgumentException( "The crop could not be extracted" );
        }

        bitmap.SetImmutable( );

        return ExportPixels.Prepare( encoded.ToArray( ), bitmap, label );
    }
}
