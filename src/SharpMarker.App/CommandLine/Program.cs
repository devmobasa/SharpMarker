using SharpMarker.Config;
using SharpMarker.Services;
using SharpMarker.Services.Integration;
using SharpMarker.Services.Processes;
using SharpMarker.Services.Shortcuts;
using ServicesTokens = global::SharpMarker.Services;

namespace SharpMarker.App;

internal static class Program
{
    private const string Usage = """
                                 Wayscriber - Wayland annotation overlay

                                 Usage:
                                   wayscriber --active [--mode BOARD] [--session PATH] [--config PATH] [--log-file PATH] [--verbose]
                                   wayscriber --daemon [--active] [--mode BOARD] [--session PATH] [--config PATH] [--log-file PATH] [--verbose]
                                   wayscriber --toggle [--frozen] | --daemon-toggle | --passthrough | --stop | --signal
                                   wayscriber --draw-on | --draw-off | --draw-toggle | --draw-stroke
                                   wayscriber --daemon-action NAME | --list-commands | --list-languages
                                   wayscriber --print-binds hyprland-lua|hyprland-conf [--portal|--cli]
                                   wayscriber --print-config [--config PATH]
                                   wayscriber --about
                                   wayscriber --check-update
                                   wayscriber --doctor [--json]
                                   wayscriber --session-info [--session PATH] [--config PATH]
                                   wayscriber --clear-session | --clear-tool-state [--session PATH] [--config PATH]
                                   wayscriber --rename-session NAME --session PATH
                                   wayscriber --freeze [--session PATH] [--config PATH]

                                 Options:
                                   -a, --active          Show the overlay now; a running daemon in this profile shows it instead
                                   -d, --daemon          Stay in the background; --toggle or the activation signal shows and hides the overlay
                                   -m, --mode BOARD      Board for this launch, by id: overlay, whiteboard, blackboard or a board template's; transparent, white and black also work
                                       --session PATH    Session file
                                       --session-file PATH  Named session; enables restore and saving for this launch
                                       --session-info    Print saved session status, boards, pages, shapes and history; no overlay
                                       --clear-session   Move saved session data to a recoverable copy; refuses a running profile
                                       --clear-tool-state  Reset saved tool defaults; keep boards and history; refuses a running profile
                                       --rename-session NAME  Change a recent session's display name; requires --session
                                       --resume-session  With --active/--daemon: enable restore and saving for this run
                                       --no-resume-session  With --active/--daemon: disable restore and saving for this run
                                       --exit-after-capture  With --active/--daemon: close overlay after successful screenshot/PNG/PDF delivery
                                       --no-exit-after-capture  With --active/--daemon: keep overlay open, including clipboard screenshots
                                   -c, --config PATH     Configuration file
                                       --log-file PATH   Also write the log to this file
                                   -v, --verbose         Debug logging
                                       --toggle          Show or hide the running daemon's overlay
                                       --daemon-toggle   Wayscriber's name for --toggle
                                       --frozen          With --toggle: show it frozen, its first frame the desktop as it was
                                       --freeze          Start an active overlay frozen
                                       --freeze-on-show  With --daemon: start each activation frozen
                                       --no-tray         With --daemon: disable the system tray icon for this run
                                       --passthrough     Turn passthrough on or off: input reaches the desktop, the drawings stay
                                       --draw-on         Draw while passing through until --draw-off (a held key's press); best effort, see README
                                       --draw-off        End --draw-on (the held key's release)
                                       --draw-toggle     Sticky drawing on or off while passing through
                                       --draw-stroke     Draw one stroke or shape while passing through, then pass input through again
                                       --daemon-action NAME  Run a bindable command in the daemon, showing its overlay if hidden
                                       --list-commands   Print accepted command names and labels without a daemon
                                       --list-languages  Print the interface language codes and their names, one per line
                                       --print-binds SYNTAX  Print passthrough bindings for hyprland-lua or hyprland-conf; --cli for the command-line forms
                                       --light-toggle, --light-draw-on, --light-draw-off, --light-draw-toggle  Wayscriber's names for the same requests
                                       --stop            Save and stop the running daemon
                                       --signal          Send the running daemon its activation-signal toggle
                                       --print-config    Print the effective configuration as JSON and exit
                                       --install-service Install, enable and start the systemd user service
                                       --no-enable       With --install-service: write the unit without enabling or starting
                                       --remove-service  Stop, disable and undo service setup, restoring the previous file and state
                                       --install-desktop-entry  Install wayscriber.desktop for app id wayscriber
                                       --remove-desktop-entry   Undo desktop entry setup, restoring the previous file
                                       --service-status  Print service and desktop entry setup state; no overlay
                                       --about           Show the About window with this executable's version and source commit
                                       --check-update    Ask the release feed, or the source checkout if it fails, for a newer version; never downloads
                                       --doctor          Print what Wayscriber can use here: build, Wayland protocols, portals, tools, files; exits 0
                                       --json            With --doctor: print the report as JSON
                                   -V, --version         Show the version
                                   -h, --help            Show this help

                                 Value options also accept --option=VALUE. A PATH may start with ~/. -- ends the options.
                                 The daemon's activation signal (daemon.activationSignal, SIGUSR1 by default) toggles; SIGINT/SIGTERM save and stop.
                                 """;

    /// <summary>This process's monotonic start time, which a held-drawing request carries to the daemon.</summary>
    internal static long Started { get; private set; }

    public static int Main( string[] args )
    {
        // A held-drawing request is ordered by when its process started, so the time is read before anything else.
        Started = System.Diagnostics.Stopwatch.GetTimestamp( );
        try
        {
            if ( args.Length == 0 )
            {
                Console.WriteLine( Usage );
                Console.WriteLine( WayscriberText.For( null ).Caption( WayscriberCaption.Help ) );

                return 0;
            }

            var options = LaunchOptions.Parse( args );
            if ( options.Version )
            {
                Console.WriteLine( $"Wayscriber {AppBuild.InformationalVersion ?? "unknown"}" );

                return 0;
            }

            if ( options.Help )
            {
                Console.WriteLine( Usage );
                Console.WriteLine( WayscriberText.For( options.Language ).Caption( WayscriberCaption.Help ) );

                return 0;
            }

            if ( options.ListCommands )
            {
                return CommandListing.Print( Console.Out );
            }

            if ( options.ListLanguages )
            {
                return LanguageListing.Print( Console.Out );
            }

            if ( options.About )
            {
                var configured = new ConfigurationStore( new AppPaths( ) ).Load( ).Config.Ui.Language;
                var environment = UiLanguageEnvironment.Read( Environment.GetEnvironmentVariable );
                var language = UiLanguages.Resolve( configured, environment with { Override = options.Language ?? environment.Override } );
                if ( language.Diagnostic is { } diagnostic )
                {
                    Console.Error.WriteLine( diagnostic );
                }

                return AboutLauncher
                    .RunAsync( CompanionBundle.Directory, Console.Error, TimeProvider.System, CancellationToken.None, language: language.Language )
                    .GetAwaiter( )
                    .GetResult( );
            }

            if ( options.PrintBinds is { } syntax )
            {
                var commit = Environment.GetEnvironmentVariable( LocalNames.HYPRLANDINSTANCESIGNATURE ) is { Length: > 0 }
                    ? HyprlandEvents
                        .CompositorCommitAsync( )
                        .GetAwaiter( )
                        .GetResult( )
                    : null;

                return BindPrinter.Print( syntax, options.CliBinds, BindPrinter.Launcher( ), commit, Console.Out );
            }

            if ( options.ImportWayscriber )
            {
                return WayscriberImportCommand.Run( options, new AppPaths( ), Environment.GetFolderPath( Environment.SpecialFolder.UserProfile ),
                    Environment.GetEnvironmentVariable( "XDG_CONFIG_HOME" ), Environment.GetEnvironmentVariable( "XDG_DATA_HOME" ), Console.Out );
            }

            if ( options.Doctor )
            {
                return DoctorCommand.Run( options, Console.Out, TimeProvider.System );
            }

            if ( options.CheckUpdate )
            {
                return UpdateCheckCommand.Run( options, TimeProvider.System );
            }

            if ( options.PrintConfig )
            {
                return ConfigurationPrinter
                    .PrintAsync( new AppPaths( ), options.Config, Console.Out, Console.Error )
                    .GetAwaiter( )
                    .GetResult( );
            }

            if ( options.SessionAction is not null )
            {
                return SessionCli.Run( options, new AppPaths( ), Console.Out );
            }

            if ( options.Setup is { } action )
            {
                var setup = new IntegrationSetup( new AppPaths( ), AppContext.BaseDirectory );
                var result = setup
                    .RunAsync( action, !options.NoEnable )
                    .GetAwaiter( )
                    .GetResult( );

                Console.WriteLine( SetupDiagnostics.FormatInvariant( result ) );

                return 0;
            }

            return ActiveApplication.Run( options );
        }
        catch ( Exception error ) when ( error is ArgumentException or IOException or UnauthorizedAccessException or InvalidOperationException )
        {
            Console.Error.WriteLine( error.Message );
            if ( error is SessionRestoreException restore )
            {
                StartupFailureNotification
                    .ShowAsync( restore.NotificationTitle, error.Message, CancellationToken.None )
                    .GetAwaiter( )
                    .GetResult( );
            }

            return error is DaemonAlreadyRunningException ? 75 : 1;
        }
    }
}

file static class LocalNames
{
    internal const string HYPRLANDINSTANCESIGNATURE = "HYPRLAND_INSTANCE_SIGNATURE";
}
