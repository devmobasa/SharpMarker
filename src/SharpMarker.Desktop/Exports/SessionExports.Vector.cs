using SharpMarker.Interaction;

namespace SharpMarker.Desktop;

internal sealed record PreviewVectorDestination( string Title, string Extension, string SuggestedName );

internal sealed partial class SessionExports
{
    internal Func<PreviewVectorDestination, CancellationToken, Task<string?>>? VectorFileRequested { get; set; }

    internal Task VectorWork { get; private set; } = Task.CompletedTask;

    internal void ExecuteVectorEffect( OperationRequest request ) => VectorWork = RunVectorEffect( request );

    internal Task RunVectorEffect( OperationRequest request )
    {
        _session.CheckOwner( );

        var controller = _session.Controller;
        try
        {
            var (_, scale) = ExportGeometryRequested?.Invoke( ) ?? (controller.State.Viewport, _session.Scale);
            if ( !ReferenceEquals( controller, _session.Controller ) )
            {
                return Task.CompletedTask;
            }

            var job = new PreviewVectorExport( request, scale, controller.ExportColors, controller.State.Config.Pdf, _time.GetUtcNow( ),
                _session.Links.Failures );
            var destination = job.Destination( controller.State.Config.Capture, controller.UiText.HostFiles );

            return _session.RunOperation( request, stop => ChooseVectorExportAsync( request, job, destination, stop ), suppress: true );
        }
        catch ( Exception error ) when ( error is not OutOfMemoryException )
        {
            if ( ReferenceEquals( controller, _session.Controller ) )
            {
                using var failure = request.Fail( error.Message );
                _session.Handle( new Completed( _session.Now, request.Operation, failure ) );
            }

            return Task.CompletedTask;
        }
    }

    private async Task<OperationCompletion> ChooseVectorExportAsync( OperationRequest request, PreviewVectorExport job,
        PreviewVectorDestination destination, CancellationToken stop )
    {
        using var assets = _session.CaptureAssets( job.Snapshot );

        var picker = VectorFileRequested;
        if ( picker is null )
        {
            return request.Fail( "The export save dialog is unavailable." );
        }

        var progress = _session.ReportOperationProgress( request.Operation, stop );
        var chosen = PreviewChosenFile.Of( await picker( destination, stop ) );
        stop.ThrowIfCancellationRequested( );
        if ( chosen is null )
        {
            return OperationCompletion<OperationMessage>.Noted( WorkerNoticeId.OperationCanceled );
        }

        return await Task.Run( ( ) => job.Save( chosen, id => assets.Read( id, stop ), stop, progress ), stop );
    }
}
