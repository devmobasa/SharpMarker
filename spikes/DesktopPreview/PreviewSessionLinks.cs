using SharpMarker.Config;
using SharpMarker.Config.Storage;
using SharpMarker.Interaction;
using SharpMarker.Services.Capture;

namespace SharpMarker.DesktopPreview;

/// <summary>
/// Opens a session's links, folders and settings pages through its launcher, and stops that work when the session ends. It also keeps
/// the log folder that the session's engine offers as a link.
/// </summary>
internal sealed class PreviewSessionLinks( PreviewSession session, IPreviewLauncher launcher, string? logFolder ) : IDisposable
{
    private readonly CancellationTokenSource _linkLifetime = new( );

    internal string? LogFolder => logFolder;

    /// <summary>Cancelled when the session is disposed.</summary>
    internal CancellationToken Lifetime => _linkLifetime.Token;

    internal Task RunLaunchEffect( OperationRequest request )
    {
        session.CheckOwner( );

        return session.RunOperation( request, async stop =>
        {
            var (target, kind) = await Task
                .Run( ( ) => ResolveLaunch( request, stop ), stop )
                .ConfigureAwait( false );
            using var directory = OperatingSystem.IsWindows( ) && request is LaunchTrayLink { Link: CommandNames.OpenLogFolder }
                ? NativeFiles.OpenDirectory( target )
                : null;
            await launcher
                .OpenAsync( target, kind, stop )
                .ConfigureAwait( false );

            return OperationCompletion.Of( new OperationMessage( string.Empty ) );
        } );
    }

    private static (string Target, PreviewOpenKind Kind) ResolveLaunch( OperationRequest request, CancellationToken stop )
    {
        stop.ThrowIfCancellationRequested( );
        if ( request is OpenCaptureDirectory folder )
        {
            var directory = PreviewExportService.ResolveDirectory( folder.Directory, PreviewExportService.UserHome( ) );
            var full = OperatingSystem.IsWindows( ) ? Directory.CreateDirectory( directory ).FullName : CaptureFileSaver.PrepareDirectory( directory );

            return (full, PreviewOpenKind.Folder);
        }

        var link = ( LaunchTrayLink ) request;
        switch ( link.Link )
        {
            case LinkNames.ReleaseLink:
                return (link.Target, PreviewOpenKind.Page);
            case CommandNames.OpenLogFolder:
                return (link.Target, PreviewOpenKind.Folder);
            case LinkNames.ConfigFileLink:
                return (link.Target, PreviewOpenKind.File);
            default:
                throw new ArgumentException( "Unknown tray link." );
        }
    }

    internal Task OpenAsync( string target, PreviewOpenKind kind ) => launcher.OpenAsync( target, kind, _linkLifetime.Token );

    internal async Task OpenSavedFolderAsync( string file )
    {
        // The session's end cancels and then disposes the lifetime, so a folder that its shutdown effects ask for opens nothing.
        if ( _linkLifetime.IsCancellationRequested )
        {
            return;
        }

        var controller = session.Controller;
        var stop = _linkLifetime.Token;
        try
        {
            await Task.Run( ( ) => launcher.OpenAsync( file, PreviewOpenKind.RevealFile, stop ), stop );
        }
        catch ( Exception error ) when ( error is not OutOfMemoryException )
        {
            if ( session.CanRestoreOperations && ReferenceEquals( controller, session.Controller ) )
            {
                session.Controller.Tell( error.Message );
                session.NotifyOperationChanged( );
            }
        }
    }

    public void Dispose( )
    {
        _linkLifetime.Cancel( );
        _linkLifetime.Dispose( );
    }

    private static class LinkNames
    {
        internal const string ReleaseLink = "open_release_page";

        internal const string ConfigFileLink = "open_config_file";
    }
}
