using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.Interaction;
using SharpMarker.Rendering;
using SharpMarker.Services.Images;
using SharpMarker.Services.Persistence;

namespace SharpMarker.DesktopPreview;

internal sealed partial class PreviewSession
{
    private FrameComposer CreateComposer( InteractionController controller ) => FrameComposer.ForController( controller, ReadFrozenPng,
        decodedAssets: ReadRenderPixels, backgroundPending: IsRenderBackgroundPending, pixelsConsumed: _decodes.Consumed );

    private bool IsRenderBackgroundPending( AssetId asset ) => !HasFrozenAsset( asset ) && _decodes.IsPending( asset );

    private RasterPixels? ReadRenderPixels( AssetId asset ) => ReadFrozenPixels( asset ) ?? _decodes.Read( asset );

    internal bool HoldsImage( AssetId asset ) => _presentation.HoldsImage( asset );

    internal void InvalidateImage( AssetId asset )
    {
        _presentation.InvalidateImages( asset );
        NotifyOperationChanged( );
    }

    internal void PauseImageDecodes( ) => _decodes.Active = false;

    internal ImmutableDictionary<AssetId, byte[]> ImageAssets { get; private set; } = ImmutableDictionary<AssetId, byte[]>.Empty;

    internal Func<Session, StoredSession>? RetainAssetsRequested { get; set; }

    internal Func<LoadImage, Func<CancellationToken, OperationCompletion>>? ReloadImageRequested { get; set; }

    internal Func<CancellationToken, Task<string?>>? ImageFileRequested { get; set; }

    internal PreviewAssetSnapshot CaptureAssets( Session snapshot ) => new( RetainAssetsRequested?.Invoke( snapshot ), ImageAssets );

    internal void ImagesPersisted( StoredSession stored ) => ImageAssets = ImageAssets.RemoveRange( stored.RetainedAssets.Keys );

    internal Task ImageWork { get; private set; } = Task.CompletedTask;

    private void ExecuteImageEffect( Effect effect )
    {
        switch ( effect )
        {
            case InstallImageAsset installed:
                ImageAssets = ImageAssets.SetItem( installed.Asset, installed.Png.ToArray( ) );
                Controller.ImageRestored( installed.Asset );
                _decodes.Invalidate( installed.Asset );
                if ( ReferenceEquals( Snapshot, _lastSnapshot ) )
                {
                    DrawingChanged?.Invoke( );
                }

                break;
            case InstallObjectPixels pixels:
                _decodes.Install( pixels.Asset, pixels.Pixels, pixels.Deferred );

                break;
            case InstallBackgroundPixels pixels:
                _decodes.Install( pixels.Asset, pixels.Pixels, false );

                break;
            case DecodeObjectImage decode:
                _decodes.Start( decode, decode.Asset, decode.Snapshot );

                break;
            case DecodeBackgroundImage decode:
                _decodes.Start( decode, decode.Asset, decode.Snapshot );

                break;
            case LoadImage reload:
                var worker = ReloadImageRequested?.Invoke( reload );
                ImageWork = RunOperation( reload, stop => Task.Run<OperationCompletion>(
                    ( ) => _imageCodec.Run( stop, ( ) => worker?.Invoke( stop ) ?? reload.Fail( WorkerNoticeId.OriginalImageMissing ) ), stop ) );

                break;
            default:
                ImageWork = ChooseImageAsync( ( OperationRequest ) effect );

                break;
        }
    }

    private Task ChooseImageAsync( OperationRequest request )
    {
        var viewport = Controller.State.Viewport;
        var scale = Scale;
        var style = Snapshot.Tools.StyleFor( Tool.Image );

        return RunOperation( request, async stop =>
        {
            var picker = ImageFileRequested;
            if ( picker is null )
            {
                return request.Fail( "The image chooser is unavailable." );
            }

            var path = await picker( stop );
            stop.ThrowIfCancellationRequested( );
            if ( path is null )
            {
                return ImageCanceled( request );
            }

            return await Task.Run<OperationCompletion>( ( ) =>
            {
                var image = _imageCodec.Run( stop, ( ) => ImageFileImportService.Read( path, stop ) );
                if ( request is InsertImageFile insert )
                {
                    return ObjectImageResult( insert.Scene, image, viewport, scale, style, PasteOrigin.ImageFile, ObjectPlacement.Contained );
                }

                return ImportedResult( image, Path.GetFileNameWithoutExtension( path ) );
            }, stop );
        } );
    }

    private static OperationCompletion ImageCanceled( OperationRequest request )
    {
        if ( request is InsertImageFile )
        {
            return OperationCompletion<ShapeClipboardResult>.Noted( WorkerNoticeId.ImportCanceled );
        }

        return OperationCompletion<ImportedImage>.Noted( WorkerNoticeId.ImportCanceled );
    }

    private static OperationCompletion<ImportedImage> ImportedResult( ImageAdmission image, string name )
    {
        if ( image is { Asset: { } asset, Png: { } bytes } )
        {
            return new ImportedImage( asset, bytes, name );
        }

        return new OperationFailure( image.Failure ?? new FixedWorkerNotice( WorkerNoticeId.ImportFailed ) );
    }

    private static OperationCompletion<ShapeClipboardResult> ObjectImageResult( SceneId scene, ImageAdmission image, Viewport viewport,
        float scale, Style style, PasteOrigin origin = PasteOrigin.Clipboard, ObjectPlacement placement = ObjectPlacement.Pointer )
    {
        if ( image.Asset is not { } asset || image.Png is not { } bytes )
        {
            return new OperationFailure( image.Failure ?? new FixedWorkerNotice( WorkerNoticeId.ImageInsertFailed ) );
        }

        var width = asset.Width / scale;
        var height = asset.Height / scale;
        var fit = ObjectScale( viewport, width, height );

        var shape = new ImageShape
        {
            Id = ShapeId.New( ),
            Asset = asset.Id,
            Size = new( width * fit, height * fit ),
            Placement = default,
            Style = style
        };

        var label = origin == PasteOrigin.ImageFile ? "Insert image" : "Paste";

        return new PastedShapes( scene, [shape], [new( asset, bytes )], asset.Id.Sha256Hex, label, placement, origin );
    }

    private static float ObjectScale( Viewport viewport, float width, float height )
    {
        var horizontal = viewport.Size.Width * ImageNames.ViewFraction / width;
        var vertical = viewport.Size.Height * ImageNames.ViewFraction / height;

        return Math.Min( 1, Math.Min( horizontal, vertical ) / viewport.Zoom );
    }

    private static class ImageNames
    {
        internal const float ViewFraction = 0.9f;
    }
}
