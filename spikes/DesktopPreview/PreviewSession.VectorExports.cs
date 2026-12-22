using SharpMarker.Interaction;

namespace SharpMarker.DesktopPreview;

internal sealed record PreviewVectorDestination( string Title, string Extension, string SuggestedName );

internal sealed partial class PreviewSession
{
    internal Func<PreviewVectorDestination, CancellationToken, Task<string?>>? VectorFileRequested { get; set; }

    internal Task VectorWork { get; private set; } = Task.CompletedTask;

    private Task RunVectorEffect( OperationRequest request )
    {
        CheckOwner( );

        var controller = Controller;
        try
        {
            var (_, scale) = ExportGeometryRequested?.Invoke( ) ?? (controller.State.Viewport, Scale);
            if ( !ReferenceEquals( controller, Controller ) )
            {
                return Task.CompletedTask;
            }

            var job = new PreviewVectorExport( request, scale, controller.ExportColors, controller.State.Config.Pdf, _time.GetUtcNow( ), Links.Failures );
            var destination = job.Destination( controller.State.Config.Capture, controller.UiText.HostFiles );

            return RunOperation( request, stop => ChooseVectorExportAsync( request, job, destination, stop ), suppress: true );
        }
        catch ( Exception error ) when ( error is not OutOfMemoryException )
        {
            if ( ReferenceEquals( controller, Controller ) )
            {
                using var failure = request.Fail( error.Message );
                Handle( new Completed( Now, request.Operation, failure ) );
            }

            return Task.CompletedTask;
        }
    }

    private async Task<OperationCompletion> ChooseVectorExportAsync( OperationRequest request, PreviewVectorExport job,
        PreviewVectorDestination destination, CancellationToken stop )
    {
        using var assets = CaptureAssets( job.Snapshot );

        var picker = VectorFileRequested;
        if ( picker is null )
        {
            return request.Fail( "The export save dialog is unavailable." );
        }

        var progress = ReportOperationProgress( request.Operation, stop );
        var chosen = PreviewChosenFile.Of( await picker( destination, stop ) );
        stop.ThrowIfCancellationRequested( );
        if ( chosen is null )
        {
            return OperationCompletion<OperationMessage>.Noted( WorkerNoticeId.OperationCanceled );
        }

        return await Task.Run( ( ) => job.Save( chosen, id => assets.Read( id, stop ), stop, progress ), stop );
    }
}
