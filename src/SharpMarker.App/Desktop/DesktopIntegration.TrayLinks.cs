using Microsoft.Extensions.Logging;
using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Services.Portals;
using SharpMarker.Services.Processes;

namespace SharpMarker.App;

internal sealed partial class DesktopIntegration
{
    /// <summary>The tray link being opened, for its report. The operation table admits one at a time.</summary>
    private LaunchTrayLink? _trayLink;

    private static bool IsTrayLink( string command ) =>
        command is TrayActionNames.OpenConfigFile or TrayActionNames.OpenLogFolder or TrayActionNames.OpenReleasePage;

    /// <summary>
    /// Opens the configuration file, the folder the log is written to, or the page of the release the update check found. The tray
    /// creates nothing: a missing file or folder is refused with the usual notice, and a page is only shown, never downloaded.
    /// </summary>
    private void OpenTrayLink( string command )
    {
        if ( command == TrayActionNames.OpenReleasePage )
        {
            if ( AvailableRelease is { } release )
            {
                RequestTrayLink( command, release.Page );
            }

            return;
        }

        var folder = command == TrayActionNames.OpenLogFolder;
        var path = folder ? Path.GetDirectoryName( _logFile )! : _configPath;
        if ( !IsPresent( path, folder ) )
        {
            ReportTrayLink( command, _host.LanguageText.Tray.Missing( path ) );

            return;
        }

        RequestTrayLink( command, path );
    }

    private static bool IsPresent( string path, bool folder ) => folder ? Directory.Exists( path ) : File.Exists( path );

    /// <summary>The controller admits the opening as an operation that holds the overlay's foreground, as Settings does.</summary>
    private void RequestTrayLink( string command, string target )
    {
        foreach ( var effect in _controller.OpenTrayLink( command, target )
                     .Effects )
        {
            _host.Effects( effect );
        }
    }

    /// <summary>
    /// The portal may show an application chooser and wait for the person, so the opening starts as Settings does: a shown overlay is
    /// unmapped first, cannot be shown again over the chooser, and returns when the opening ends.
    /// </summary>
    private void StartTrayLink( LaunchTrayLink request )
    {
        _host.Overlay?.YieldKeyboardForWindow( );
        _trayLink = request;
        var launcher = new TrayLauncher( new PortalFolderOpener( _logger, _tools.DesktopBus ), _tools.Helper );
        _host.BeginAcquisition( request, async stop =>
        {
            var failure = await OpenTrayTargetAsync( launcher, request, stop )
                .ConfigureAwait( false );

            return failure is null ? new OperationMessage( string.Empty ) : new OperationFailure( failure );
        } );
    }

    private static Task<WorkerNotice?> OpenTrayTargetAsync( TrayLauncher launcher, LaunchTrayLink request, CancellationToken stop ) => request.Link switch
    {
        TrayActionNames.OpenReleasePage => launcher.OpenPageAsync( request.Target, stop ),
        TrayActionNames.OpenLogFolder => launcher.OpenFolderAsync( request.Target, stop ),
        _ => launcher.OpenFileAsync( request.Target, stop )
    };

    /// <summary>
    /// A finished opening reports its failure in the tray's words. An opening that hiding the overlay ended never finishes here: its late
    /// result is stale and released.
    /// </summary>
    private void FinishTrayLink( TrayLinkFinished finished )
    {
        using var result = finished.Result;
        if ( _trayLink is not { } link || link.Operation != finished.Operation )
        {
            return;
        }

        _trayLink = null;
        if ( result.Failure is not { } failure )
        {
            return;
        }

        _logger.LogWarning( "The tray could not open {Link}: {Reason}", link.Link, failure.Feedback?.Diagnostic ?? failure.Text );
        ReportTrayLink( link.Link, failure.Describe( _controller.UiText ) );
    }

    /// <summary>A refusal shows on the overlay while it is shown; while hidden, a desktop notification titled with the item says it.</summary>
    private void ReportTrayLink( string command, string reason )
    {
        var text = _host.LanguageText.Tray;
        var (title, message) = command switch
        {
            TrayActionNames.OpenConfigFile => (text.TrayOpenConfigFile, text.ConfigFileNotOpened( reason )),
            TrayActionNames.OpenLogFolder => (text.TrayOpenLogFolder, text.LogFolderNotOpened( reason )),
            _ => (_controller.UiText.AppNotices.UpdateTitle, text.ReleasePageNotOpened( reason ))
        };

        if ( _host.Overlay is not { } overlay )
        {
            _ = Notifications.SendAsync( title, message );

            return;
        }

        _controller.Tell( message );
        overlay.RequestFrame( );
    }
}
