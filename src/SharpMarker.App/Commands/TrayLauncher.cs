using SharpMarker.Interaction.Operations;
using SharpMarker.Services.Portals;
using SharpMarker.Services.Processes;

namespace SharpMarker.App;

/// <summary>
/// Opens what the tray points at: the configuration file, the log folder or a release page. As for the capture folder, the OpenURI
/// portal is asked first and the bounded desktop helper only when no portal answers. Nothing is created and nothing is downloaded.
/// </summary>
internal sealed class TrayLauncher( PortalFolderOpener portal, DesktopHelper helper )
{
    internal Task<WorkerNotice?> OpenFileAsync( string file, CancellationToken stop ) => OpenAsync( portal.OpenFileAsync, file, FileUri, stop );

    internal Task<WorkerNotice?> OpenFolderAsync( string directory, CancellationToken stop ) =>
        OpenAsync( portal.OpenDirectoryAsync, directory, FileUri, stop );

    internal Task<WorkerNotice?> OpenPageAsync( string page, CancellationToken stop ) => OpenAsync( portal.OpenPageAsync, page, static page => page, stop );

    /// <summary>Returns null once the target is open. A portal's own refusal is final; only a missing portal lets the helper try.</summary>
    private async Task<WorkerNotice?> OpenAsync( Func<string, CancellationToken, Task<PortalFolderResult>> ask, string target, Func<string, string> uri,
        CancellationToken stop )
    {
        try
        {
            stop.ThrowIfCancellationRequested( );
            var result = await ask( target, stop )
                .ConfigureAwait( false );

            if ( !result.Unavailable )
            {
                return result.Failure;
            }

            stop.ThrowIfCancellationRequested( );

            return await helper
                .OpenAsync( uri( target ), stop )
                .ConfigureAwait( false );
        }
        catch ( Exception error ) when ( error is IOException or UnauthorizedAccessException or UriFormatException or OperationCanceledException )
        {
            return new DiagnosticWorkerNotice( error.Message );
        }
    }

    private static string FileUri( string path ) => new Uri( path ).AbsoluteUri;
}
