using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using SharpMarker.Services.Processes;

namespace SharpMarker.Services.Portals;

public enum FolderRevealOutcome
{
    Opened, FolderMissing, Failed
}

/// <summary>
/// Shows the folder that holds a file in the desktop's file manager, as the capture folder and the tray open folders: the OpenURI portal
/// first, then the desktop helper, whose start alone is bounded, so a file manager that does not fork is left open, never killed. Nothing is
/// created; a folder that does not exist is reported instead.
/// </summary>
public sealed class FolderReveal
{
    private readonly Func<string, CancellationToken, Task<PortalFolderResult>> _portal;

    private readonly DesktopHelper _helper;

    private readonly TimeSpan? _startup;

    /// <param name="helper">This process's desktop helper, <see cref="DesktopHelper.ForThisProcess"/>.</param>
    public FolderReveal( DesktopHelper helper, ILogger? logger = null ) : this(
        new PortalFolderOpener( logger ?? NullLogger.Instance ).OpenDirectoryAsync, helper )
    {
    }

    /// <summary>Stand-ins for the portal and the helper, and a shorter start for the helper, so tests never reach the desktop.</summary>
    internal FolderReveal( Func<string, CancellationToken, Task<PortalFolderResult>> portal, DesktopHelper helper, TimeSpan? startup = null )
    {
        _portal = portal;
        _helper = helper;
        _startup = startup;
    }

    public async Task<FolderRevealOutcome> RevealAsync( string file, CancellationToken stop )
    {
        try
        {
            var folder = Path.GetDirectoryName( Path.GetFullPath( file ) )!;
            if ( !Directory.Exists( folder ) )
            {
                return FolderRevealOutcome.FolderMissing;
            }

            var result = await _portal( folder, stop )
                .ConfigureAwait( false );

            if ( !result.Unavailable )
            {
                return result.Failure is null ? FolderRevealOutcome.Opened : FolderRevealOutcome.Failed;
            }

            stop.ThrowIfCancellationRequested( );
            var failure = await _helper
                .OpenAsync( new Uri( folder ).AbsoluteUri, stop, _startup )
                .ConfigureAwait( false );

            return failure is null ? FolderRevealOutcome.Opened : FolderRevealOutcome.Failed;
        }
        catch ( Exception error ) when ( error is IOException or UnauthorizedAccessException or ArgumentException or OperationCanceledException )
        {
            return FolderRevealOutcome.Failed;
        }
    }
}
