using System.Text;
using SharpMarker.Interaction;
using SharpMarker.Services.Capture;

namespace SharpMarker.Desktop;

internal sealed partial class SessionExports
{
    internal Func<ReplayExportService> CreateReplayExporter { get; set; } = PreviewReplayEncoder.CreateExporter;

    internal Task ReplayWork { get; private set; } = Task.CompletedTask;

    internal void ExecuteReplayEffect( SaveReplay request ) => ReplayWork = RunReplayEffect( request );

    internal Task RunReplayEffect( SaveReplay request )
    {
        _session.CheckOwner( );
        var controller = _session.Controller;

        try
        {
            var capture = controller.State.Config.Capture;
            var directory = PreviewExportService.ResolveDirectory( capture.ScreenshotDirectory, PreviewExportService.UserHome( ) );
            var configured = capture with { ScreenshotDirectory = directory };

            var colors = controller.ExportColors;
            var createExporter = CreateReplayExporter;

            return _session.RunOperation( request, async stop =>
            {
                using var retained = _session.CaptureAssets( request.Snapshot );

                var before = request.Copy ? await ReplayFingerprintAsync( stop ) : null;

                stop.ThrowIfCancellationRequested( );

                var progress = _session.ReportOperationProgress( request.Operation, stop );

                var saved = await Task.Run( ( ) =>
                {
                    var exporter = createExporter( );

                    return exporter.SaveAsync( request, configured, id => retained.Read( id, stop ), colors, progress, stop );
                }, stop );

                stop.ThrowIfCancellationRequested( );

                if ( saved.Path is not { } path )
                {
                    return request.Fail( saved.Notice );
                }

                if ( !request.Copy )
                {
                    return OperationCompletion.Of( new OperationMessage( saved.Notice, savedPath: path ) );
                }

                var copied = await CopyReplayFileAsync( path, before, stop );
                var notice = new ReplayCopiedNotice( Path.GetFileName( path ), copied );

                return OperationCompletion.Of( new OperationMessage( notice, savedPath: path ) );
            } );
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

    private async Task<string?> ReplayFingerprintAsync( CancellationToken stop )
    {
        try
        {
            return await _transport.FingerprintAsync( stop );
        }
        catch ( Exception error ) when ( error is not OutOfMemoryException and not OperationCanceledException )
        {
            return null;
        }
    }

    private async Task<ClipboardFileResult> CopyReplayFileAsync( string path, string? before, CancellationToken stop )
    {
        if ( before is null )
        {
            return ClipboardFileResult.Failed;
        }

        var bytes = Encoding.UTF8.GetBytes( new Uri( Path.GetFullPath( path ) ).AbsoluteUri );

        try
        {
            return await _transport.WriteIfUnchangedAsync( new( PreviewClipboardTypes.FileUrl, bytes ), before, stop );
        }
        catch ( Exception error ) when ( error is not OutOfMemoryException and not OperationCanceledException )
        {
            return ClipboardFileResult.Failed;
        }
    }
}
