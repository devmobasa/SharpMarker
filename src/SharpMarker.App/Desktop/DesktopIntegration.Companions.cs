using Microsoft.Extensions.Logging;
using SharpMarker.Config;
using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Services.Images;

namespace SharpMarker.App;

internal sealed partial class DesktopIntegration
{
    /// <summary>A bundled companion's command line, with the interface language the overlay uses now; null when the companion is missing.</summary>
    internal HelperCommand? CompanionCommand( IReadOnlyList<string> arguments ) =>
        CompanionBundle.Command( _companionDirectory, [.. arguments, UiLanguageNames.Argument, _controller.UiText.Language] );

    private void OpenCaptureDirectory( OpenCaptureDirectory request )
    {
        _host.Overlay?.YieldKeyboardForWindow( );
        _workers.Start( request, async stop =>
        {
            var failure = await new CaptureFolderLauncher( _logger, _tools.Helper ).OpenAsync( request.Directory, stop )
                .ConfigureAwait( false );

            return failure is null ? new OperationMessage( WorkerNoticeId.CaptureFolderOpened ) : new OperationFailure( failure );
        } );
    }

    private void OpenConfigurator( LaunchConfigurator request )
    {
        var command = CompanionCommand( ConfiguratorLaunchArguments.For( _configPath, request.Section, request.Search, request.Field ) );
        if ( command is null )
        {
            _completions.Post( new ServiceCompleted( request.Operation, request.Fail( WorkerNoticeId.SettingsCompanionMissing ) ) );

            return;
        }

        _host.BeginAcquisition( request, async stop =>
        {
            var result = await _runConfigurator( command, stop )
                .ConfigureAwait( false );

            if ( result.Failure is { } failure )
            {
                _logger.LogWarning( "Settings companion failed: {Failure}", failure.Diagnostic );

                return new OperationFailure( failure );
            }

            var desktop = await ActiveApplication.ReadTourDesktopAsync( _paths, _tools.DetectShortcutSetup, stop )
                .ConfigureAwait( false );

            stop.ThrowIfCancellationRequested( );
            _completions.Post( desktop );

            return new OperationMessage( WorkerNoticeId.SettingsClosed );
        } );
    }

    internal void ConfigureTourDesktop( bool backgroundInstalled, bool desktopEntryInstalled, string? toggleKey )
    {
        var installed = (backgroundInstalled ? 1 : 0) + (desktopEntryInstalled ? 1 : 0);
        _controller.ConfigureTourDesktop( ( ) => Shortcuts?.ToggleState.TriggerDescription ?? toggleKey, installed );
    }

    /// <summary>
    /// About's arguments: this build, and the newer release the last feed answer found, which About offers as the tray does, as Wayscriber's
    /// About shows "Update available". The page has passed the feed's link checks.
    /// </summary>
    internal string[] AboutArguments( )
    {
        if ( AvailableRelease is not { } release )
        {
            return AppBuild.AboutArguments;
        }

        return [.. AppBuild.AboutArguments, AboutUpdateNames.Argument, release.Version, release.Page];
    }

    /// <summary>
    /// Opens About for this running overlay's build through the same interactive helper lifecycle as Settings: the overlay is
    /// unmapped while the window is open, hide or stop closes it through the owner pipe, and its completion remaps. Text the
    /// window still owned on the clipboard is republished before the overlay returns.
    /// </summary>
    private void OpenAbout( LaunchAbout request )
    {
        var command = CompanionCommand( AboutArguments( ) );
        if ( command is null )
        {
            _completions.Post( new ServiceCompleted( request.Operation, request.Fail( WorkerNoticeId.AboutCompanionMissing ) ) );

            return;
        }

        var clipboard = _host.Clipboard;
        _host.BeginAcquisition( request, async stop =>
        {
            var result = await new ConfiguratorRunner( CompanionWording.About )
                .RunAsync( command, stop )
                .ConfigureAwait( false );

            var kept = result.Failure is null
                ? await AboutClipboard
                    .KeepAsync( clipboard, result.ClipboardText, stop )
                    .ConfigureAwait( false )
                : null;

            var failure = result.Failure ?? kept;

            return failure is { } error ? new OperationFailure( error ) : new OperationMessage( WorkerNoticeId.AboutClosed );
        } );
    }
}
