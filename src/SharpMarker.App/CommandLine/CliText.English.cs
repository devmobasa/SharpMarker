namespace SharpMarker.App;

internal sealed class EnglishCliText( ) : CliText( new Dictionary<CliCaption, string>
{
    [CliCaption.Help] = HelpText,
    [CliCaption.CaptureOptions] = "Run --captures [show latest] on its own. You can add --language and --json.",
    [CliCaption.NoCaptures] = "No saved screenshots.",
    [CliCaption.CaptureRow] = "{0}\t{1}\t{2}\t{3}",
    [CliCaption.CaptureDrawings] = "With drawings",
    [CliCaption.CaptureClean] = "Without drawings",
    [CliCaption.CaptureSourceUnknown] = "Source unknown",
    [CliCaption.StatusOptions] = "Run --status on its own. You can add --language and --json.",
    [CliCaption.StatusShown] = "shown",
    [CliCaption.StatusHidden] = "hidden",
    [CliCaption.StatusOverview] = "Wayscriber is running ({0}, {1}). Mode: {2}. Recording: {3}.",
    [CliCaption.StatusTool] = "Tool: {0}. Colour: {1}. Size: {2}.",
    [CliCaption.StatusCanvas] = "Board: {0}. Page: {1}.",
    [CliCaption.StatusSession] = "Session file: {0}",
    [CliCaption.StatusProcess] = "PID: {0}. Memory: {1} bytes. Version: {2}.",
    [CliCaption.StatusCapabilities] = "Freeze: {0}. Screencopy: {1}. Portal: {2}. Window picking: {3}.",
    [CliCaption.StatusYes] = "yes",
    [CliCaption.StatusNo] = "no",
    [CliCaption.RemoteOptions] = "Run --do or --daemon-action on its own. You can add --origin, --wait, --language and --json.",
    [CliCaption.RemoteValue] = "Pass a single value=… argument after the command name.",
    [CliCaption.RemoteOrigin] = "Choose key, palette, cli or agent for --origin.",
    [CliCaption.RemoteDone] = "Done.",
    [CliCaption.RemoteInvalid] = "Wayscriber could not read the request. Run wayscriber --help for the available options.",
    [CliCaption.QuestionOptions] = "Use --ask with a question, then choose its capture and output options.",
    [CliCaption.QuestionCrop] = "Choose either --region or --window.",
    [CliCaption.QuestionTimeout] = "Set --timeout to a whole number from {0} to {1} seconds.",
    [CliCaption.QuestionWaiting] = "Waiting for you to answer in Wayscriber…",
    [CliCaption.QuestionSaved] = "Saved a capture bundle. Mark count is {0}.",
    [CliCaption.QuestionCancelled] = "The user canceled the question.",
    [CliCaption.QuestionTimedOut] = "The question timed out.",
    [CliCaption.QuestionControlDisabled] = "Remote control is off. Enable Allow scripts and agents to control Wayscriber in Settings.",
    [CliCaption.QuestionBusy] = "Another screen question is open.",
    [CliCaption.QuestionSaveFailed] = "Wayscriber could not save or read the capture bundle.",
    [CliCaption.QuestionUnavailable] = "Wayscriber could not open the question or capture the screen.",
    [CliCaption.RemoteUnavailable] = "Wayscriber did not answer. Check the current state before retrying.",
    [CliCaption.HelpNext] = "Run wayscriber --list-commands for every command. Run wayscriber --doctor if something does not work.",
    [CliCaption.UsageNext] = "Run wayscriber --help for the available options.",
    [CliCaption.UnknownOption] = "Unknown argument '{0}'.",
    [CliCaption.UnknownCommand] = "Unknown command '{0}'. Run wayscriber --list-commands to see the names.",
    [CliCaption.Suggestion] = "Did you mean {0}?",
    [CliCaption.NoDaemon] = "Wayscriber is not running. Run wayscriber --daemon, or set up the service with wayscriber --install-service.",
    [CliCaption.StopUnconfirmed] = "Run wayscriber --doctor to check if the instance is still running.",
    [CliCaption.StopBeforeRetry] = "Run wayscriber --stop before trying again.",
    [CliCaption.ActiveOnlyControl] =
        "A Wayscriber active instance is already running in this state profile.\nClose the active overlay to release this profile.",
    [CliCaption.StoppingControl] = "The running Wayscriber instance is closing.\nWait for it to exit before trying again.",
    [CliCaption.ProfileInUse] = "A Wayscriber instance is already running in this state profile.",
    [CliCaption.ReleaseProfileBeforeRetry] = "Close the active overlay, or run wayscriber --stop if a daemon holds the profile. Then retry.",
    [CliCaption.LaunchOverridesRunning] = "Launch overrides cannot change a running instance.",
    [CliCaption.SeeDoctor] = "Run wayscriber --doctor for details.",
    [CliCaption.CheckConfiguration] = "Run wayscriber --check-config to find the configuration problem.",
    [CliCaption.SetupNext] = "Run wayscriber --doctor or open Settings › System › Background to inspect setup.",
    [CliCaption.SettingsBackground] = "Daemon mode is disabled. Enable it in Settings › System › Background.",
    [CliCaption.SessionNotFound] = "Session label was not renamed. The file is missing from the recent-session catalogue. " +
                                   "Find its path in Settings › System › Session.",
    [CliCaption.SessionNext] = "Run wayscriber --session-info to inspect the saved session.",
    [CliCaption.UpdateFailed] = "Update check skipped: configuration could not be read.",
    [CliCaption.JsonRequiresCommand] = "Use --json with --doctor, a listing, or a daemon control request.",
    [CliCaption.SessionInfoFailed] = "Could not read the saved session ({0}). Open Settings › System › Session to inspect it.",
    [CliCaption.ConfigPath] = "Configuration file: {0}",
    [CliCaption.StatePath] = "State folder: {0}",
    [CliCaption.LogPath] = "Log file: {0}",
    [CliCaption.SocketPath] = "Activation socket: {0}",
    [CliCaption.DaemonPid] = "Daemon PID: {0}",
    [CliCaption.PidUnavailable] = "unavailable",
    [CliCaption.PidStopped] = "not running",
    [CliCaption.NoLog] = "No log file at {0}. To write a log, run wayscriber --active --log-file PATH.",
    [CliCaption.InvalidLogLines] = "--lines takes a whole number of zero or more.",
    [CliCaption.LogOptions] = "Use --logs with --lines, --follow, --log-file or --language. Run other actions separately.",
    [CliCaption.ConfigCheckOptions] = "Use --check-config with --config or --language. Run other actions separately.",
    [CliCaption.CompletionOptions] = "Run --completions separately from other actions.",
    [CliCaption.InvalidShell] = "Choose bash, zsh or fish for --completions.",
    [CliCaption.ConfigExists] = "File exists: yes",
    [CliCaption.ConfigMissing] = "File exists: no",
    [CliCaption.ConfigSource] = "Configuration used: {0}",
    [CliCaption.ConfigDefaults] = "built-in defaults",
    [CliCaption.ConfigIssue] = "{0} [{1}]: {2}. Effective value: {3}",
    [CliCaption.ConfigSourceAbove] = "see configuration source above",
    [CliCaption.ConfigNoValue] = "ignored",
    [CliCaption.ConfigNext] = "Open Settings to correct the values or edit the configuration file and run wayscriber --check-config again.",
    [CliCaption.ConfigBinding] = "keybindings.{0}: {1}. Effective binding: {2}",
    [CliCaption.ConfigUnknownCommand] = "unknown command",
    [CliCaption.ConfigCollision] = "{0} keeps {1}",
    [CliCaption.ConfigInvalidBinding] = "invalid binding '{0}'",
    [CliCaption.ConfigNoBinding] = "none",
    [CliCaption.ConfigFontKept] = "configured font kept. Install the font or choose another one in Settings.",
    [CliCaption.KeymapOptions] = "Use --print-keymap with --config, --json or --language. Run other actions separately.",
    [CliCaption.KeymapReadFailed] = "Could not read configuration at {0} ({1}).",
    [CliCaption.KeymapRow] = "  {0}  {1} ({2})",
    [CliCaption.KeymapDefault] = "built-in default",
    [CliCaption.KeymapConfigured] = "from configuration",
    [CliCaption.KeymapConflicts] = "    Conflicts with {0}",
    [CliCaption.KeymapProblems] = "Shortcut problems",
    [CliCaption.KeymapTextEditing] = "{0} [while editing canvas text]",
    [CliCaption.KeymapShapeDrag] = "{0} [while dragging a shape]",
    [CliCaption.KeymapOutsideShapeDrag] = "{0} [outside shape drags]",
    [CliCaption.KeymapSelectTool] = "{0} [with the Select tool]",
    [CliCaption.KeymapSelection] = "{0} [requires selected objects]",
    [CliCaption.KeymapCanvas] = "{0} [handled by the canvas]",
    [CliCaption.KeymapCanvasConflict] = "{0} cannot use {1} because the canvas handles it.",
    [CliCaption.KeymapCheckSelectedConfiguration] = "Run wayscriber --check-config with the same --config argument."
} )
{
    private const string HelpText = """
        Wayscriber - Wayland annotation overlay

        Exit codes
          0  Done or nothing to change
          1  Refused or failed
          2  Usage error
          3  Wayscriber is not running or the target was not found
          75 An instance is already running

        Run
          -a, --active          Open the overlay now
          -d, --daemon          Run in the background
          -m, --mode BOARD      Pick a board by id (overlay, whiteboard, blackboard, or a template)
          -c, --config PATH     Read a specific configuration file
              --log-file PATH   Write the log to this file
          -v, --verbose         Write debug messages
              --toggle          Show or hide the daemon's overlay
              --daemon-toggle   Wayscriber's name for --toggle
              --frozen          Use with --toggle to show a frozen desktop
              --freeze          Start an active overlay frozen
              --freeze-on-show  With --daemon, start each activation frozen
              --no-tray         With --daemon, hide the tray icon
              --stop            Save and stop the daemon
              --signal          Send the daemon its activation-signal toggle
              --language auto|en|zh-CN  Choose the interface language for this run
              --list-languages  Print the interface language codes and their names, one per line

        Draw
              --passthrough     Toggle whether input reaches the desktop
              --draw-on         Draw during passthrough until --draw-off
              --draw-off        End --draw-on
              --draw-toggle     Toggle drawing during passthrough
              --draw-stroke     Draw once, then pass input through again
              --do ID [value=…] Run a command and report the result
              --ask QUESTION [--now] [--region|--window] [--json] [--timeout SECONDS]
                              Ask the user to mark the screen and wait for a capture bundle
                              JSON lists numbered marks, notes, and any unnumbered marks
              --now             With --ask, capture immediately
              --daemon-action NAME  Alias for --do
              --origin key|palette|cli|agent  Identify who called --do
              --wait            Wait for an operation started by --do to finish
              --list-commands   List accepted command names
              --light-toggle, --light-draw-on, --light-draw-off, --light-draw-toggle  Legacy spellings

        Sessions
              --session PATH    Choose a session file
              --session-file PATH  Choose a named session and enable saving and restore
              --session-info    Inspect the saved session
              --clear-session   Keep a recovery copy and clear the saved session
              --clear-tool-state  Reset saved tool defaults
              --rename-session NAME  Rename a recent session selected with --session
              --resume-session, --no-resume-session  Override saving and restore for this launch
              --exit-after-capture, --no-exit-after-capture  Decide whether the overlay closes after a capture

        Setup
              --install-service Install, enable and start the systemd user service
              --no-enable       With --install-service, write the unit without enabling or starting it
              --remove-service  Stop the service and restore the prior setup
              --install-desktop-entry, --remove-desktop-entry  Set up or restore the desktop entry
              --service-status  Inspect the service and desktop entry
              --print-binds hyprland-lua|hyprland-conf  Print Hyprland bindings
              --portal, --cli   Choose the form of the bindings printed by --print-binds
              --import-wayscriber [--dry-run]  Import Wayscriber 0.9 settings and sessions
              --check-update    Look for a newer version without downloading it

        Diagnostics
              --captures [show latest] [--json]  Read recent saved screenshots without starting Wayscriber
              --status [--json]  Read the running instance and its capabilities
              --about           Print profile paths and open the About window
              --print-config    Print the effective configuration as JSON
              --check-config    Find configuration and shortcut problems
              --print-keymap [--json]  List effective overlay shortcuts and conflicts without starting Wayscriber
              --logs [-n N] [--follow]  Print the newest log lines (default: 50)
              --completions bash|zsh|fish  Print a shell completion script
              --doctor          Report desktop, capture and setup capabilities. Always exits 0.
              --json            Print diagnostics, listings or daemon control replies as JSON
          -V, --version         Print the version
          -h, --help            Print this help

        Options that take a value also accept --option=VALUE. Paths can start with ~/. Use -- to end the options.

        Examples
          wayscriber --active --mode whiteboard
          wayscriber --do palette.palette-colour value=#ff0000
          wayscriber --session-info --session ~/talk.wayscriber
          wayscriber --print-keymap --config ~/custom.json --json
          wayscriber --doctor --json
        """;
}
