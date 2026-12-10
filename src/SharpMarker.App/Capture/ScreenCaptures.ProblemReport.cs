using Microsoft.Extensions.Logging;
using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Services.Capture;

namespace SharpMarker.App;

internal sealed partial class ScreenCaptures
{
    private static readonly TimeSpan ProblemCaptureBudget = TimeSpan.FromSeconds( 2 );

    private void ReportProblem( CaptureScreen request )
    {
        var direct = coordinator.DirectCapture( );
        var snapshot = context.Controller.State.Session;
        var view = context.Controller.State.Viewport;
        var antialiasing = context.Controller.Antialiasing;
        var colors = context.Controller.ExportColors;
        var words = context.Controller.UiText.Capture;
        var capturedAt = context.Time.GetUtcNow( );

        var diagnostics = prepareProblemReport?.Invoke( );
        var retained = persistence.RetainSnapshot( snapshot );
        var pending = persistence.PendingAssets;
        var frozen = coordinator.FrozenAsset;
        coordinator.BeginAcquisition( request, async stop =>
        {
            var read = await direct
                .CaptureAsync( ProblemCaptureBudget, stop )
                .ConfigureAwait( false );
            if ( read is not { Verified: true, Pixels: { } desktop } )
            {
                return request.Fail( read.Failure ?? new FixedWorkerNotice( WorkerNoticeId.DirectCaptureUnavailable ) );
            }

            await coordinator.Acquisition( request.Operation )
                .PixelsAcquired( stop )
                .ConfigureAwait( false );

            try
            {
                var missing = words.ProblemReportDiagnosticMissing;
                var details = diagnostics is null ? new CaptureReportDetails( missing, missing ) : await diagnostics( stop ).ConfigureAwait( false );
                var assets = SnapshotAssets.Reader( retained, frozen, pending, stop );
                var bundle = new CaptureBundleWriter( capturedAt ).Save( context.Paths.StateDirectory, words.ProblemReportTitle, desktop, snapshot, view, null,
                    assets, words, stop, antialiasing, colors, diagnostics: details, directoryResolved: true );

                context.Captures.Record( new( capturedAt, bundle.Image, bundle.MarkCount != 0, Bundle: bundle ) );

                return new OperationMessage( words.ProblemReportSaved( bundle.Bundle ), false, bundle.Image );
            }
            catch ( Exception error ) when ( error is IOException or UnauthorizedAccessException or ArgumentException )
            {
                context.Logger.LogWarning( error, "Could not write a problem report bundle." );

                return request.Fail( words.ProblemReportSaveFailed );
            }
        }, retained );
    }
}
