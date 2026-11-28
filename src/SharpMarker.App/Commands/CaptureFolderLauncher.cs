using Microsoft.Extensions.Logging;
using SharpMarker.Interaction.Operations;
using SharpMarker.Services.Capture;
using SharpMarker.Services.Portals;
using SharpMarker.Services.Processes;

namespace SharpMarker.App;

/// <summary>Creates the same directory as a capture, asks the portal first, then uses the bounded desktop helper.</summary>
internal sealed class CaptureFolderLauncher( ILogger logger, DesktopHelper helper, Func<string, CancellationToken, Task<PortalFolderResult>>? portal = null )
{
    internal async Task<WorkerNotice?> OpenAsync( string directory, CancellationToken stop )
    {
        try
        {
            stop.ThrowIfCancellationRequested( );
            var full = CaptureFileSaver.PrepareDirectory( directory );
            var open = portal ?? new PortalFolderOpener( logger ).OpenDirectoryAsync;
            var result = await open( full, stop )
                .ConfigureAwait( false );

            if ( !result.Unavailable )
            {
                return result.Failure;
            }

            stop.ThrowIfCancellationRequested( );
            var reason = await helper
                .OpenAsync( new Uri( full ).AbsoluteUri, stop )
                .ConfigureAwait( false );

            return reason is null ? null : new FolderOpenFailedNotice( reason );
        }
        catch ( Exception error ) when ( error is IOException or UnauthorizedAccessException or ArgumentException or OperationCanceledException )
        {
            return new FolderOpenFailedNotice( new DiagnosticWorkerNotice( error.Message ) );
        }
    }
}
