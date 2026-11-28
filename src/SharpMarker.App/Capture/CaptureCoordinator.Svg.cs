using SharpMarker.Foundation;
using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Services.Capture;

namespace SharpMarker.App;

internal sealed partial class CaptureCoordinator
{
    /// <summary>
    /// Pages saved as SVG files on a worker, named by <c>capture.pdfFilenameTemplate</c> in the screenshot folder. All of them are made before the
    /// first is saved; a failure or a cancellation keeps those already saved and names them.
    /// </summary>
    private void SaveSvg( SaveSvg request )
    {
        var capture = _host.Config.Capture;
        var config = capture with { Format = "svg", FilenameTemplate = capture.PdfFilenameTemplate, ExitAfterCapture = false };
        var scale = Overlay?.RasterScale ?? 1;
        var colors = _controller.ExportColors;
        var owned = _persistence.RetainSnapshot( request.Snapshot );
        var pending = _persistence.PendingAssets;
        var frozen = _frozenAsset;
        _workers.Start( request, async stop =>
        {
            using var budget = Deadline.Start( ExportBudget, _time, stop );
            var readAsset = SnapshotAssets.Reader( owned, frozen, pending, budget.Token );
            var prepared = SvgExportService.Prepare( request.Snapshot, request.Pages, scale, readAsset, budget.Token, colors,
                ( done, total ) => _completions.Post( new ServiceProgress( request.Operation, done, total ) ) );

            var completion = prepared switch
            {
                IReadOnlyList<SvgFile> files => SvgBatchDelivery.DeliverAsync( new( _logger, Clipboard ), _launch.ExitAfterCapture == true,
                    request, files, config, budget.Token ),
                WorkerNotice failure => Task.FromResult<OperationCompletion<OperationMessage>>( new OperationFailure( failure ) ),
                null => Task.FromResult<OperationCompletion<OperationMessage>>( new OperationFailure( WorkerNoticeId.SvgExportFailed ) )
            };

            return await completion
                .ConfigureAwait( false );
        }, owned );
    }
}
