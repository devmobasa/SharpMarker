using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.Foundation;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Rendering;

namespace SharpMarker.Services.Capture;

public enum ExportRefusal
{
    MissingImage
}

public sealed record ExportPreparationFailure( WorkerNotice Notice, ExportRefusal? Refusal = null );

public union ExportPrepared( ReviewImage, ExportPreparationFailure );

/// <summary>Bounded export preparation from immutable values; no overlay or owner-thread state enters the worker.</summary>
public sealed class ExportPreparationService( IDesktopCapture? direct = null )
{
    /// <summary>How long the direct read of the desktop may take.</summary>
    private static readonly TimeSpan DirectBudget = TimeSpan.FromSeconds( 1.5 );

    /// <summary>Uses the owner's immutable raster plan, resolved before desktop acquisition.</summary>
    /// <param name="preview">
    /// True for the review card, whose preview is drawn from the rendered pixels without decoding the PNG: every delivery from the card
    /// decodes the PNG before it reaches a sink. False for a direct export, which nobody reviews: its PNG is decoded in full here, so a
    /// damaged one never reaches a sink, and its image carries no preview.
    /// </param>
    public async Task<ExportPrepared> PrepareAsync( Scene scene, Backdrop backdrop, Viewport viewport, ExportPlan plan,
        IReadOnlyDictionary<AssetId, AssetInfo> metadata, Func<AssetId, ReadOnlyMemory<byte>?> assets, bool annotated, CancellationToken stop,
        bool antialiasing = true, AcquisitionLifecycle? lifecycle = null, InkColors? colors = null, bool preview = false )
    {
        stop.ThrowIfCancellationRequested( );
        if ( MissingImage( scene, metadata, assets ) is { } missing )
        {
            return new ExportPreparationFailure( missing, ExportRefusal.MissingImage );
        }

        Func<AssetId, RasterPixels?>? desktop = null;
        if ( annotated && backdrop.IsLive )
        {
            // The desktop frozen for the zoom or a blur is what the screen shows; only a live desktop is captured afresh.
            if ( viewport is { Zoom: > 1 } or { Frozen: not null } )
            {
                if ( viewport.Frozen is not { Verified: true } frozen || assets( frozen.Asset ) is null )
                {
                    return new ExportPreparationFailure( WorkerNoticeId.FrozenExportUnreliable );
                }
            }
            else
            {
                if ( plan.AnnotatedRefusal is not null || direct is null )
                {
                    WorkerNotice reason = WorkerNoticeId.NoDirectCaptureReason;
                    if ( plan.AnnotatedRefusal is { } refusal )
                    {
                        reason = AnnotatedCaptureNotices.Refusal( refusal );
                    }

                    return new ExportPreparationFailure( new AnnotatedCaptureUnavailableNotice( reason ) );
                }

                var read = await DesktopAsync( direct, plan, lifecycle, stop )
                    .ConfigureAwait( false );

                if ( !read.TryGetOk( out var pixels, out var error ) )
                {
                    return new ExportPreparationFailure( error );
                }

                desktop = id => id == CapturePixels.Desktop ? pixels : null;
                // The desktop stands on its own monitor's part of the canvas.
                backdrop = new( null, new ImageBackground( CapturePixels.Desktop, ImageFit.Stretch ) { Frame = viewport.DesktopArea } );
            }
        }
        else if ( backdrop.IsLive )
        {
            viewport = viewport with { Frozen = null };
        }

        var caption = ReviewCaption( annotated, plan.Fallback is not null );
        if ( !preview )
        {
            var png = DocumentRaster.Render( scene, backdrop, viewport, plan.Width, plan.Height, assets, id => metadata.GetValueOrDefault( id ),
                antialiasing: antialiasing, stop: stop, colors: colors, lent: desktop );

            stop.ThrowIfCancellationRequested( );

            return ExportPixels.Delivery( png, caption );
        }

        // The preview is drawn from the pixels the PNG is encoded from, so the PNG is not decoded again.
        return DocumentRaster.Render( scene, backdrop, viewport, plan.Width, plan.Height, assets, id => metadata.GetValueOrDefault( id ),
            ( png, pixels ) => ExportPixels.Prepare( png, pixels, caption ), antialiasing: antialiasing, stop: stop, colors: colors, lent: desktop );
    }

    private static WorkerNotice ReviewCaption( bool annotated, bool fallback )
    {
        if ( annotated )
        {
            return new FixedWorkerNotice( fallback ? WorkerNoticeId.ReviewAnnotatedBuffer : WorkerNoticeId.ReviewAnnotatedNative );
        }

        return new FixedWorkerNotice( fallback ? WorkerNoticeId.ReviewCanvasBuffer : WorkerNoticeId.ReviewCanvasNative );
    }

    /// <summary>Why a scene cannot be exported for want of an image it shows, or null when every image is there.</summary>
    public static WorkerNotice? MissingImage( Scene scene, IReadOnlyDictionary<AssetId, AssetInfo> metadata, Func<AssetId, ReadOnlyMemory<byte>?> assets )
    {
        if ( scene.Background is ImageBackground image && assets( image.Asset ) is null )
        {
            return new MissingImageNotice( scene.Id, image.Asset );
        }

        var kinds = KindCatalog.Create( );

        foreach ( var shape in scene.Shapes )
        {
            foreach ( var asset in kinds.For( shape ).Inspect( shape, metadata ).Assets )
            {
                if ( assets( asset ) is null )
                {
                    return new MissingImageNotice( scene.Id, asset, shape.Id );
                }
            }
        }

        return null;
    }

    /// <summary>
    /// The live desktop's pixels at the plan's native size, once the overlay is back. Only verified pixels of exactly the planned size are
    /// used.
    /// </summary>
    private static async Task<Result<RasterPixels, WorkerNotice>> DesktopAsync( IDesktopCapture capture, ExportPlan plan, AcquisitionLifecycle? lifecycle,
        CancellationToken stop )
    {
        var read = await capture
            .CaptureAsync( DirectBudget, stop )
            .ConfigureAwait( false );

        if ( read.Pixels is not { } pixels || !read.Verified || pixels.Width != plan.Width || pixels.Height != plan.Height )
        {
            return Result.Err<WorkerNotice>( read.Failure ?? new FixedWorkerNotice( WorkerNoticeId.ExportDesktopMismatch ) );
        }

        if ( lifecycle is not null )
        {
            await lifecycle
                .PixelsAcquired( stop )
                .ConfigureAwait( false );
        }

        if ( pixels.Bgra.Length != ( long ) pixels.Width * pixels.Height * CapturePixels.BytesPerPixel )
        {
            return Result.Err<WorkerNotice>( WorkerNoticeId.DesktopEncodeFailed );
        }

        return Result.Ok( pixels );
    }
}
