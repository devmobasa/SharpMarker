using SharpMarker.Domain;
using SharpMarker.Foundation;
using SharpMarker.Interaction.Capture;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Services.Capture;

namespace SharpMarker.App;

internal sealed partial class CaptureCoordinator
{
    /// <summary>How long a worker may take to prepare and deliver a PNG, PDF or SVG export, on the owner's clock.</summary>
    private static readonly TimeSpan ExportBudget = TimeSpan.FromSeconds( 30 );

    /// <summary>What an export delivers its prepared image with: the scene, the PNG capture settings and the raster plan.</summary>
    private sealed record ExportJob( Scene Scene, SharpMarker.Config.CaptureConfig Config, ExportPlan Plan, CaptureName Name );

    /// <summary>A screenshot or export of the page shown is named after it, on its board.</summary>
    internal CaptureName ShownName( ) => new( _controller.State.Scene.Name, _controller.State.Session.Document.ActiveBoard.Name, _controller.State.Scene.Name );

    private void Export( ExportCanvas request ) => StartExport( request, request.Snapshot, request.Scene, request.Annotated, preview: false,
        ( image, job, stop ) => DeliverExport( image, job, ExportSink( request ), stop ) );

    /// <summary>The clipboard, the clipboard and a file, or null for the configured default.</summary>
    private static string? ExportSink( ExportCanvas request ) =>
        !request.Clipboard ? null : request.AlsoSave ? SharpMarker.Config.TokenNames.Both : SharpMarker.Config.TokenNames.Clipboard;

    private void PrepareReview( StartReviewPreparation request ) => StartExport( request, request.Snapshot, request.Snapshot.Document.ActiveScene,
        request.Annotated, preview: true, ( image, _, _ ) => Task.FromResult<OperationCompletion<ReviewImage>>( image ) );

    private void StartExport<T>( OperationRequest<T> request, Session snapshot, SceneId sceneId, bool annotated, bool preview,
        Func<ReviewImage, ExportJob, CancellationToken, Task<OperationCompletion<T>>> finish ) where T : notnull
    {
        var operation = request.Operation;
        var scene = snapshot.Document.Scenes.Single( item => item.Id == sceneId );
        var viewport = _controller.State.Viewport;
        var output = Overlay!.CaptureGeometry;
        var others = Overlay.OtherCaptureOutputs;
        var scale = Overlay.RasterScale;
        var antialiasing = _controller.Antialiasing;
        var config = _host.Config.Capture with { Format = "png", ExitAfterCapture = false };

        // A frozen desktop, kept for the zoom or a blur, is what the screen shows, so the export uses it instead of a new capture.
        var backdrop = snapshot.Document.BackdropOf( scene );

        // Text halos read the page as the screen shows it, not a fresh capture laid under a live page.
        var colors = _controller.ExportColors.Over( backdrop );
        var freshDesktop = annotated && backdrop.IsLive && viewport is { Zoom: <= 1, Frozen: null };
        ExportPlan plan;
        try
        {
            plan = ExportRasterResolver.Resolve( output, viewport.Size, scale, others );
        }
        catch ( ArgumentException error )
        {
            _completions.Post( new ServiceCompleted( operation, request.Fail( error.Message ) ) );

            return;
        }

        if ( freshDesktop && plan.AnnotatedRefusal is { } blocked )
        {
            var reason = AnnotatedCaptureNotices.Refusal( blocked );
            var unavailable = new AnnotatedCaptureUnavailableNotice( reason );
            _completions.Post( new ServiceCompleted( operation, request.Fail( unavailable ) ) );

            return;
        }

        var owned = _persistence.RetainSnapshot( snapshot );
        var frozen = _frozenAsset;
        var pending = _persistence.PendingAssets;
        var direct = DirectCapture( );
        var job = new ExportJob( scene, config, plan, new( scene.Name, snapshot.Document.BoardOf( scene )
            .Name, scene.Name ) );

        async Task<OperationCompletion<T>> Work( CancellationToken stop )
        {
            using var budget = Deadline.Start( ExportBudget, _time, stop );
            var readAsset = SnapshotAssets.Reader( owned, frozen, pending, budget.Token );
            var prepared = await new ExportPreparationService( direct: direct )
                .PrepareAsync( scene, backdrop, viewport, plan, snapshot.Document.Assets, readAsset,
                    annotated, budget.Token, antialiasing, freshDesktop ? Acquisition( operation ) : null, colors, preview )
                .ConfigureAwait( false );

            var completion = prepared switch
            {
                ReviewImage image => FinishImage( image ),
                ExportPreparationFailure failure => Task.FromResult<OperationCompletion<T>>( new OperationFailure( failure.Notice ) ),
                null => Task.FromResult<OperationCompletion<T>>( new OperationFailure( WorkerNoticeId.PngExportFailed ) )
            };

            return await completion
                .ConfigureAwait( false );

            Task<OperationCompletion<T>> FinishImage( ReviewImage image )
            {
                budget.Token.ThrowIfCancellationRequested( );

                return finish( image, job, budget.Token );
            }
        }

        if ( freshDesktop )
        {
            BeginAcquisition( request, Work, owned );
        }
        else
        {
            _workers.Start( request, Work, owned );
        }
    }

    /// <summary>
    /// Scenes saved as a PDF on a worker, named by <c>capture.pdfFilenameTemplate</c> in the screenshot folder. The pages carry no desktop:
    /// a frozen one is the screen's, not a scene's.
    /// </summary>
    private void SavePdf( SavePdf request )
    {
        var capture = _host.Config.Capture;
        var config = capture with { Format = "pdf", FilenameTemplate = capture.PdfFilenameTemplate, ExitAfterCapture = false };
        var scale = Overlay?.RasterScale ?? 1;
        var colors = _controller.ExportColors;
        var options = _host.Config.Pdf;
        var owned = _persistence.RetainSnapshot( request.Snapshot );
        var pending = _persistence.PendingAssets;
        var frozen = _frozenAsset;
        _workers.Start( request, async stop =>
        {
            using var budget = Deadline.Start( ExportBudget, _time, stop );
            // The pages carry no desktop, but a live page's text halos read the frozen one, as on screen.
            var readAsset = SnapshotAssets.Reader( owned, frozen, pending, budget.Token );
            var prepared = PdfExportService.Prepare( request.Snapshot, request.Pages, request.Name, scale, readAsset, _time.GetLocalNow( ),
                budget.Token, colors, options, ( done, total ) => _completions.Post( new ServiceProgress( request.Operation, done, total ) ) );

            var completion = prepared switch
            {
                byte[] pdf => DeliverPdf( pdf ),
                WorkerNotice failure => Task.FromResult<OperationCompletion<OperationMessage>>( new OperationFailure( failure ) ),
                null => Task.FromResult<OperationCompletion<OperationMessage>>( new OperationFailure( WorkerNoticeId.PdfExportFailed ) )
            };

            return await completion
                .ConfigureAwait( false );

            async Task<OperationCompletion<OperationMessage>> DeliverPdf( byte[] pdf )
            {
                var result = await new CaptureDeliveryService( _logger, Clipboard )
                    .DeliverAsync( pdf, "file", config, new( request.Name, request.Board, request.Page ), budget.Token )
                    .ConfigureAwait( false );

                return result.Success
                    ? new OperationMessage( result.Feedback, _launch.ExitAfterCapture == true, result.SavedPath )
                    : new OperationFailure( result.Feedback );
            }
        }, owned );
    }

    private void SaveMarkdown( SaveBoardMarkdown request )
    {
        var capture = _host.Config.Capture;
        var options = _host.Config.Pdf;
        var scale = Overlay?.RasterScale ?? 1;
        var colors = _controller.ExportColors;
        var owned = _persistence.RetainSnapshot( request.Snapshot );
        var pending = _persistence.PendingAssets;
        var frozen = _frozenAsset;

        _workers.Start( request, stop =>
        {
            using var budget = Deadline.Start( OperationSpecs.For( OperationSlot.Export ).Deadline!.Value, _time, stop );
            var readAsset = SnapshotAssets.Reader( owned, frozen, pending, budget.Token );
            var result = new MarkdownExportService( )
                .Save( request, capture, options, scale, readAsset, _time.GetLocalNow( ), budget.Token, colors,
                    ( done, total ) => _completions.Post( new ServiceProgress( request.Operation, done, total ) ) );

            return MarkdownExportCompletion.From( result );
        }, owned );
    }

    /// <param name="sink">The clipboard, the clipboard and a file, or null for the configured default.</param>
    private async Task<OperationCompletion<OperationMessage>> DeliverExport( ReviewImage image, ExportJob job, string? sink, CancellationToken stop )
    {
        var result = await new CaptureDeliveryService( _logger, Clipboard )
            .DeliverAsync( image.Png.ToArray( ), sink ?? "default", job.Config, job.Name, stop )
            .ConfigureAwait( false );

        WorkerNotice feedback = result.Feedback;
        if ( job.Plan.Fallback is not null )
        {
            feedback = new BufferResolutionFallbackNotice( feedback );
        }

        return result.Success
            ? new OperationMessage( feedback, _launch.ExitAfterCapture == true, result.SavedPath )
            : new OperationFailure( feedback );
    }

    private void DeliverReviewCrop( DeliverReview request )
    {
        var config = _host.Config.Capture with { Format = "png", ExitAfterCapture = false };
        var name = ShownName( );
        _workers.Start( request, async stop =>
        {
            using var budget = Deadline.Start( ExportBudget, _time, stop );
            budget.Token.ThrowIfCancellationRequested( );
            var png = ExportPixels.Crop( request.Png, request.Crop );
            budget.Token.ThrowIfCancellationRequested( );
            var recents = request.ScreenshotDrawings is null ? null : context.Captures;
            var result = await new CaptureDeliveryService( _logger, Clipboard, recents: recents, time: _time )
                .DeliverAsync( png, request.Sink ?? (request.Clipboard ? "clipboard" : "file"), config, name, budget.Token,
                    drawings: request.ScreenshotDrawings == true )
                .ConfigureAwait( false );

            WorkerNotice message = result.Feedback;
            if ( request.Clipboard && result.Success )
            {
                message = new CopiedRegionNotice( request.Crop.Width, request.Crop.Height );
            }

            return result.Success ? new OperationMessage( message, _launch.ExitAfterCapture == true, result.SavedPath ) : new OperationFailure( message );
        } );
    }
}
