using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction;
using SharpMarker.Services.Capture;
using ExportTokens = SharpMarker.Services.TokenNames;

namespace SharpMarker.DesktopPreview;

/// <summary>Immutable rendering inputs captured on the owner; all native export resources belong to its worker.</summary>
internal sealed class PreviewVectorExport( OperationRequest request, float scale, InkColors colors, PdfConfig options, DateTimeOffset now,
    PreviewFailures failures )
{
    internal Session Snapshot { get; } = request is SavePdf pdf ? pdf.Snapshot : (( SaveSvg ) request).Snapshot;

    internal PreviewVectorDestination Destination( CaptureConfig capture, HostFilesText text )
    {
        if ( request is SavePdf pdf )
        {
            var name = CaptureFilename.Format( capture.PdfFilenameTemplate, new( pdf.Name, pdf.Board, pdf.Page ), now );

            return new( text.ExportPdf, ExportTokens.Pdf, name + "." + ExportTokens.Pdf );
        }

        var svg = ( SaveSvg ) request;
        var page = Snapshot.Document.Active.Name;
        var suggested = CaptureFilename.Format( capture.PdfFilenameTemplate, new( svg.Name, svg.Board, page ), now );
        var title = svg.NumberFiles ? text.ExportBoardSvg : text.ExportSvg;

        return new( title, ExportTokens.Svg, suggested + "." + ExportTokens.Svg );
    }

    /// <summary>
    /// Renders the export and saves it to the file the dialog returned. A free name that another file took meanwhile fails with
    /// <see cref="PreviewNameTakenException.Notice"/>, and that file stays.
    /// </summary>
    internal OperationCompletion Save( PreviewChosenFile chosen, Func<AssetId, ReadOnlyMemory<byte>?> assets, CancellationToken stop,
        Action<int, int> progress )
    {
        if ( request is SavePdf pdf )
        {
            var prepared = PdfExportService.Prepare( Snapshot, pdf.Pages, pdf.Name, scale, assets, now, stop, colors, options, progress );
            return prepared switch
            {
                byte[] bytes => SavePdf( pdf, chosen, bytes, stop ),
                WorkerNotice failure => request.Fail( failure ),
                null => request.Fail( WorkerNoticeId.PdfExportFailed )
            };
        }

        return SaveSvg( ( SaveSvg ) request, chosen, assets, stop, progress );
    }

    private OperationCompletion SavePdf( SavePdf pdf, PreviewChosenFile chosen, byte[] bytes, CancellationToken stop )
    {
        try
        {
            var saved = new PreviewVectorFiles( ).Save( chosen, [bytes], false, stop );

            return OperationCompletion.Of( SavedFile( saved[0] ) );
        }
        catch ( PreviewNameTakenException taken )
        {
            return NameTaken( pdf, taken );
        }
    }

    private OperationCompletion SaveSvg( SaveSvg svg, PreviewChosenFile chosen, Func<AssetId, ReadOnlyMemory<byte>?> assets, CancellationToken stop,
        Action<int, int> progress )
    {
        var rendered = SvgExportService.Prepare( Snapshot, svg.Pages, scale, assets, stop, colors, progress );
        return rendered switch
        {
            IReadOnlyList<SvgFile> files => SaveSvgFiles( svg, chosen, files, stop ),
            WorkerNotice failure => request.Fail( failure ),
            null => request.Fail( WorkerNoticeId.SvgExportFailed )
        };
    }

    /// <summary>
    /// Saves the rendered pages. A numbered export that stops part way fails with a notice that names the pages it saved, which stay, and why
    /// it stopped; the failure also goes to the diagnostic log.
    /// </summary>
    private OperationCompletion SaveSvgFiles( SaveSvg svg, PreviewChosenFile chosen, IReadOnlyList<SvgFile> files, CancellationToken stop )
    {
        IReadOnlyList<string> paths;
        try
        {
            paths = new PreviewVectorFiles( ).Save( chosen, SvgPayloads( files ), svg.NumberFiles, stop );
        }
        catch ( PreviewNameTakenException taken )
        {
            return NameTaken( svg, taken );
        }
        catch ( PreviewPagesKeptException kept )
        {
            failures.Report( PreviewFailureNames.ExportPagesKept, kept );
            WorkerNotice reason = kept.InnerException is OperationCanceledException
                ? WorkerNoticeId.OperationCanceled
                : new DiagnosticWorkerNotice( kept.InnerException!.Message );

            return svg.Fail( new SvgPagesKeptNotice( kept.Pages, reason ) );
        }

        if ( paths.Count > 1 )
        {
            return OperationCompletion.Of( new OperationMessage( new SvgFilesSavedNotice( paths.Count ), savedPath: paths[^1] ) );
        }

        return OperationCompletion.Of( SavedFile( paths[0] ) );
    }

    /// <summary>The export's failure when another file took its free name; the failure also goes to the diagnostic log.</summary>
    private OperationCompletion NameTaken( OperationRequest<OperationMessage> export, PreviewNameTakenException taken )
    {
        failures.Report( PreviewFailureNames.ExportNameTaken, taken );

        return export.Fail( PreviewNameTakenException.Notice );
    }

    private static OperationMessage SavedFile( string path ) => new( new CaptureSavedNotice( Path.GetFileName( path ) ), savedPath: path );

    private static byte[][] SvgPayloads( IReadOnlyList<SvgFile> files ) => files
        .Select( file => file.Svg )
        .ToArray( );
}
