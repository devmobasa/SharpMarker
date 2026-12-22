using SharpMarker.Domain;
using SharpMarker.Services.Capture;

namespace SharpMarker.DesktopPreview;

internal sealed partial class PreviewExportService
{
    internal OperationCompletion<OperationMessage> SaveProblemReport( RasterPixels pixels, PreviewCaptureJob job, PreviewCaptureAssets assets,
        CancellationToken stop )
    {
        var text = job.Text;
        var report = job.Report;
        if ( text is null || report is null )
        {
            throw new ArgumentException( "The report needs the chosen interface language." );
        }

        if ( reportProfile is null )
        {
            return new OperationFailure( text.ProblemReportSaveFailed );
        }

        try
        {
            var writer = new CaptureBundleWriter( DateTimeOffset.UtcNow );
            var bundle = writer.Save( reportProfile, text.ProblemReportTitle, pixels, job.Snapshot, job.Viewport, null,
                id => assets.Read( id, stop ), text, stop, job.Antialiasing, job.Colors, diagnostics: report, directoryResolved: true );

            RecentCaptures?.Record( new( DateTimeOffset.UtcNow, bundle.Image, bundle.MarkCount != 0, Bundle: bundle ) );

            return new OperationMessage( text.ProblemReportSaved( bundle.Bundle ), false, bundle.Image );
        }
        catch ( Exception error ) when ( error is IOException or UnauthorizedAccessException or ArgumentException )
        {
            _failures.Report( PreviewFailureNames.ProblemReport, error );

            return new OperationFailure( text.ProblemReportSaveFailed );
        }
    }
}
