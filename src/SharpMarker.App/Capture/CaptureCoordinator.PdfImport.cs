using System.Collections.Immutable;
using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Services.Images;
using SharpMarker.Services.Processes;

namespace SharpMarker.App;

internal sealed partial class CaptureCoordinator
{
    /// <summary>Opens a chosen PDF as a new board. Poppler renders it on a worker once the overlay is back, with progress and Escape to cancel.</summary>
    private void ImportPdf( ImportPdfFile request )
    {
        var text = _host.LanguageText.Services.FileChoosers;
        var dpi = _host.Config.Pdf.ImportDpi;
        BeginAcquisition( request, stop => ChoosePdf( request, text, dpi, stop ) );
    }

    private async Task<OperationCompletion<ImportedPdf>> ChoosePdf( ImportPdfFile request, FileChooserText text, int dpi, CancellationToken stop )
    {
        var selected = await new PortalFileChooser( _logger, text )
            .OpenPdfAsync( text.ChoosePdf, stop )
            .ConfigureAwait( false );

        if ( selected is not FileChooserOutcome.Selected file )
        {
            if ( selected.Failure is { } error )
            {
                return new OperationFailure( new ImportImageFailedNotice( error ) );
            }

            return OperationCompletion<ImportedPdf>.Noted( WorkerNoticeId.ImportCanceled );
        }

        await Acquisition( request.Operation )
            .PixelsAcquired( stop )
            .ConfigureAwait( false );

        void Report( int done, int total ) => _completions.Post( new ServiceProgress( request.Operation, done, total ) );

        var result = await new PdfImportService( new ProcessRunner( ) )
            .ImportAsync( file.Path, dpi, request.MostPages, request.MostBytes, Report, stop )
            .ConfigureAwait( false );

        if ( result.Failure is { } failure )
        {
            return new OperationFailure( failure );
        }

        var name = Path.GetFileNameWithoutExtension( file.Path );

        return new ImportedPdf( name, [.. result.Pages.Select( page => ImportedPage( page, name ) )], result.LeftOut );
    }

    private static ImportedImage ImportedPage( ImageAdmission page, string name ) => new( page.Asset!, page.Png!, name );
}
