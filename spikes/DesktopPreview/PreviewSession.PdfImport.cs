using SharpMarker.Interaction;

namespace SharpMarker.DesktopPreview;

internal sealed partial class PreviewSession
{
    internal Func<CancellationToken, Task<string?>>? PdfFileRequested { get; set; }

    internal PreviewPdfImporter PdfImporter { get; set; } = new( );

    internal Task PdfWork { get; private set; } = Task.CompletedTask;

    private Task ImportPdfAsync( ImportPdfFile request )
    {
        var dpi = Controller.State.Config.Pdf.ImportDpi;
        var importer = PdfImporter;

        return RunOperation( request, async stop =>
        {
            var picker = PdfFileRequested;
            if ( picker is null )
            {
                return request.Fail( "The PDF chooser is unavailable." );
            }

            var progress = ReportOperationProgress( request.Operation, stop );
            var path = await picker( stop );
            stop.ThrowIfCancellationRequested( );
            if ( path is null )
            {
                return OperationCompletion<ImportedPdf>.Noted( WorkerNoticeId.ImportCanceled );
            }

            _operations.FinishAcquisition( request.Operation, stop );

            return await Task.Run<OperationCompletion>( ( ) => _imageCodec.Run( stop,
                ( ) => importer.Import( path, dpi, request.MostPages, request.MostBytes, progress, stop ) ), stop );
        } );
    }
}
