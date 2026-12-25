using SharpMarker.Domain;
using SharpMarker.Hosting;
using SharpMarker.Interaction;
using SharpMarker.Services.Images;

namespace SharpMarker.Desktop;

internal sealed class SessionImports
{
    private readonly PreviewSession _session;

    private readonly ImageDecodeSlot _imageCodec;

    internal SessionImports( PreviewSession session, ImageDecodeSlot codec, PreviewPdfImporter pdf )
    {
        ArgumentNullException.ThrowIfNull( session );
        ArgumentNullException.ThrowIfNull( codec );
        ArgumentNullException.ThrowIfNull( pdf );

        _session = session;
        _imageCodec = codec;
        PdfImporter = pdf;
    }

    internal Func<LoadImage, Func<CancellationToken, OperationCompletion>>? ReloadImageRequested { get; set; }

    internal Func<CancellationToken, Task<string?>>? ImageFileRequested { get; set; }

    internal Task ImageWork { get; private set; } = Task.CompletedTask;

    internal Func<CancellationToken, Task<string?>>? PdfFileRequested { get; set; }

    internal PreviewPdfImporter PdfImporter { get; set; }

    internal Task PdfWork { get; private set; } = Task.CompletedTask;

    internal void SetImageWork( Task work ) => ImageWork = work;

    internal void ReloadImage( LoadImage reload )
    {
        var worker = ReloadImageRequested?.Invoke( reload );
        ImageWork = _session.RunOperation( reload, stop => Task.Run<OperationCompletion>(
            ( ) => _imageCodec.Run( stop, ( ) => worker?.Invoke( stop ) ?? reload.Fail( WorkerNoticeId.OriginalImageMissing ) ), stop ) );
    }

    internal void ChooseImage( OperationRequest request ) => ImageWork = ChooseImageAsync( request );

    internal void ImportPdf( ImportPdfFile request ) => PdfWork = ImportPdfAsync( request );

    internal static OperationCompletion<ImportedImage> ImportedResult( ImageAdmission image, string name )
    {
        if ( image is { Asset: { } asset, Png: { } bytes } )
        {
            return new ImportedImage( asset, bytes, name );
        }

        return new OperationFailure( image.Failure ?? new FixedWorkerNotice( WorkerNoticeId.ImportFailed ) );
    }

    internal static OperationCompletion<ShapeClipboardResult> ObjectImageResult( SceneId scene, ImageAdmission image, Viewport viewport,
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

    private Task ChooseImageAsync( OperationRequest request )
    {
        var viewport = _session.Controller.State.Viewport;
        var scale = _session.Scale;
        var style = _session.Snapshot.Tools.StyleFor( Tool.Image );

        return _session.RunOperation( request, async stop =>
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

    private Task ImportPdfAsync( ImportPdfFile request )
    {
        var dpi = _session.Controller.State.Config.Pdf.ImportDpi;
        var importer = PdfImporter;

        return _session.RunOperation( request, async stop =>
        {
            var picker = PdfFileRequested;
            if ( picker is null )
            {
                return request.Fail( "The PDF chooser is unavailable." );
            }

            var progress = _session.ReportOperationProgress( request.Operation, stop );
            var path = await picker( stop );
            stop.ThrowIfCancellationRequested( );
            if ( path is null )
            {
                return OperationCompletion<ImportedPdf>.Noted( WorkerNoticeId.ImportCanceled );
            }

            _session.FinishAcquisition( request.Operation, stop );

            return await Task.Run<OperationCompletion>( ( ) => _imageCodec.Run( stop,
                ( ) => importer.Import( path, dpi, request.MostPages, request.MostBytes, progress, stop ) ), stop );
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
