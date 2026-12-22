using Microsoft.Extensions.Logging;
using SharpMarker.Config;
using SharpMarker.Foundation;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Runtime.Host;
using SharpMarker.Platform.Wayland;
using SharpMarker.Services;
using SharpMarker.Services.Capture;
using SharpMarker.Services.Diagnostics;
using SharpMarker.Services.Images;
using SharpMarker.Services.Updates;

namespace SharpMarker.App;

/// <summary>
/// What the desktop integration is given beside the owner context: the programs it reaches outside the application, the bundled companion
/// folder and the Settings runner, the debug report builder, the frame performance the command history reports, the configuration file
/// and log the tray opens, and the received-command log it shares with the showing lifecycle.
/// </summary>
internal sealed record DesktopSetup(
    DesktopTools Tools,
    string CompanionDirectory,
    Func<HelperCommand, CancellationToken, Task<CompanionResult>> RunConfigurator,
    Func<CancellationToken, Task<DoctorReport>> DebugInfo,
    FramePerformanceRing Performance,
    string ConfigPath,
    string LogFile,
    CommandReceipts Receipts );

/// <summary>
/// The application's place on the desktop: the tray and its links, the global shortcuts and the session lock watch, the update check, the
/// background setup, the Settings and About companions, Copy debug info, notifications for work that finishes while the overlay is hidden,
/// and the log of received commands. What the tray, the shortcuts and the activation socket deliver becomes a request to the showing
/// lifecycle.
/// </summary>
internal sealed partial class DesktopIntegration( OwnerContext context, IShowingRequests showing, DesktopSetup setup ) : IOwnerParticipant, IDisposable
{
    private DesktopNotifications Notifications { get; } = new( context, setup.Tools );

    internal Task NotifyAsync( string title, string message ) => Notifications.SendAsync( title, message );

    private readonly InteractionController _controller = context.Controller;

    private readonly OwnerCompletionQueue<OwnerResult> _completions = context.Completions;

    private readonly OperationWorkers _workers = context.Workers;

    private readonly ILogger _logger = context.Logger;

    private readonly TimeProvider _time = context.Time;

    private readonly AppPaths _paths = context.Paths;

    private CaptureRecents RecentCaptures => context.Captures;

    private readonly LaunchOptions _launch = context.Launch;

    private readonly bool _daemonMode = context.Launch.Daemon;

    private readonly IOwnerHost _host = context.Host;

    private readonly IShowingRequests _showing = showing;

    private readonly DesktopTools _tools = setup.Tools;

    /// <summary>The bundled companion folder. Tests point it at a stand-in; production never changes it.</summary>
    private readonly string _companionDirectory = setup.CompanionDirectory;

    private readonly Func<HelperCommand, CancellationToken, Task<CompanionResult>> _runConfigurator = setup.RunConfigurator;

    /// <summary>Builds the report Copy debug info copies. Tests point it at a stand-in; production never changes it.</summary>
    private readonly Func<CancellationToken, Task<DoctorReport>> _debugInfo = setup.DebugInfo;

    private readonly FramePerformanceRing _performance = setup.Performance;

    private readonly CommandReceipts _receipts = setup.Receipts;

    private readonly string _configPath = setup.ConfigPath;

    /// <summary>Where the log is written, or would be once file logging is on.</summary>
    private readonly string _logFile = setup.LogFile;

    /// <summary>The tray, the global shortcuts and the first automatic update check start with the owner loop.</summary>
    internal void Start( )
    {
        StartTray( );
        StartShortcuts( );
        CheckUpdates( manual: false );
    }

    public bool TryHandle( Effect effect )
    {
        switch ( effect )
        {
            case OpenCaptureDirectory request:
                OpenCaptureDirectory( request );

                return true;
            case LaunchConfigurator request:
                OpenConfigurator( request );

                return true;
            case LaunchAbout request:
                OpenAbout( request );

                return true;
            case LaunchTrayLink request:
                StartTrayLink( request );

                return true;
            case TrayLinkFinished finished:
                FinishTrayLink( finished );

                return true;
            case CheckForUpdates:
                CheckUpdates( manual: true );

                return true;
            case CopyDebugInfo:
                StartCopyDebugInfo( );

                return true;
            case SetupBackgroundMode:
                SetupBackground( );

                return true;
            default:
                return false;
        }
    }

    public bool TryAnswer( OwnerResult result )
    {
        switch ( result )
        {
            case DesktopNotificationFinished notification:
                Notifications.Completed( notification );

                return true;
            case UpdateChecked update:
                ShowUpdateResult( update );

                return true;
            case DebugInfoCopied copied:
                ShowDebugInfoResult( copied );

                return true;
            case BackgroundSetupFinished background:
                CompleteBackgroundSetup( background );

                return true;
            default:
                return false;
        }
    }

    public bool TryHandle( OwnerResult result )
    {
        switch ( result )
        {
            case ActivationRequested activation:
                HandleActivation( activation );

                return true;
            case CommandHistoryAsked history:
                AnswerCommandHistory( history.Request );

                return true;
            case RecentScreenshotsChanged recent:
                _trayMenu.ReplaceRecentScreenshots( recent.Captures );

                return true;
            case RecentScreenshotChecked screenshot:
                CompleteRecentScreenshotCheck( screenshot );

                return true;
            case TrayRequested tray:
                HandleTray( tray.Action );

                return true;
            case ShortcutReceived or ShortcutsLost or SessionLocked:
                Shortcut( result );

                return true;
            case TourDesktopFound desktop:
                ConfigureTourDesktop( desktop.BackgroundInstalled, desktop.DesktopEntryInstalled, desktop.ToggleKey );

                return true;
            default:
                return false;
        }
    }

    /// <summary>When the tray's menu shows a value that changes with time and must be published again.</summary>
    public TimeSpan? NextDelay( )
    {
        if ( _tray is null || _trayMenu.LiveRefreshAt is not { } due )
        {
            return null;
        }

        var clock = _controller.State.Clock;

        return due <= clock.Timestamp ? TimeSpan.Zero : clock.Elapsed( clock.Timestamp, due );
    }

    public void AfterStep( )
    {
        PublishTray( );
        Notifications.AfterStep( );
    }

    /// <summary>A hidden overlay is when an automatic update check may run.</summary>
    internal void Hidden( ) => CheckUpdates( manual: false );

    /// <summary>
    /// A configuration the watcher read, applied or not: invalid update settings in it stop update checks until a readable one arrives.
    /// </summary>
    internal void ConfigurationRead( ConfigLoadResult loaded ) => _updateConfigInvalid = ReleaseUpdateCheck.HasInvalidConfiguration( loaded );

    /// <summary>The configured toggle shortcut changed: the portal binds the new trigger, or the shortcuts start if they had not.</summary>
    internal void RebindToggleShortcut( )
    {
        if ( Shortcuts is { } shortcuts )
        {
            shortcuts.Rebind( _host.Config.Daemon.ToggleShortcut );
        }
        else
        {
            StartShortcuts( );
        }
    }

    /// <summary>Shutdown's first step after the overlay is gone: the tray and the global shortcuts end.</summary>
    internal void EndForShutdown( )
    {
        RecentCaptures.Recorded -= CaptureRecorded;
        _tray?.Dispose( );
        StopShortcuts( );
    }

    /// <summary>Disposal: the background setup is stopped, then the tray and the shortcuts end, and the tray is given 3 s to finish.</summary>
    internal void Stop( )
    {
        StopBackgroundSetup( );
        _tray?.Dispose( );
        StopShortcuts( );
        if ( _tray is { } tray )
        {
            ShutdownWait.For( tray.Completion, TimeSpan.FromSeconds( 3 ) );
        }
    }

    public void Dispose( ) => _updateHttp.Dispose( );
}
