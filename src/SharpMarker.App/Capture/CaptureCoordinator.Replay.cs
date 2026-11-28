using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Services.Capture;
using SharpMarker.Services.Clipboard;
using SharpMarker.Services.Processes;

namespace SharpMarker.App;

internal sealed partial class CaptureCoordinator
{
    /// <summary>
    /// The page's replay saved as a video on a worker; it keeps running while the overlay is used or hidden, and Activity can cancel it. A copy also
    /// puts the file on the clipboard, unless something else is copied while it is made.
    /// </summary>
    private void SaveReplay( SaveReplay request )
    {
        var capture = _host.Config.Capture;
        var colors = _controller.ExportColors;
        var owned = _persistence.RetainSnapshot( request.Snapshot );
        var pending = _persistence.PendingAssets;
        var frozen = _frozenAsset;
        _workers.Start( request, async stop =>
        {
            var files = new SavedFileClipboard( Clipboard );
            var before = request.Copy ? await files.BeforeAsync( stop ).ConfigureAwait( false ) : null;
            var readAsset = SnapshotAssets.Reader( owned, frozen, pending, stop );
            void Report( int done, int total ) => _completions.Post( new ServiceProgress( request.Operation, done, total ) );

            var saved = await new ReplayExportService( new ProcessRunner( ) )
                .SaveAsync( request, capture, readAsset, colors, Report, stop )
                .ConfigureAwait( false );

            if ( saved.Path is not { } path )
            {
                return new OperationFailure( saved.Notice );
            }

            var exit = _launch.ExitAfterCapture == true;
            if ( !request.Copy )
            {
                return new OperationMessage( saved.Notice, exit, path );
            }

            var copied = await files
                .CopyAsync( path, before, stop )
                .ConfigureAwait( false );

            return new OperationMessage( new ReplayCopiedNotice( Path.GetFileName( path ), copied ), exit, path );
        }, owned );
    }
}
