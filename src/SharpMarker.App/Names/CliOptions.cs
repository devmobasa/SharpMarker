namespace SharpMarker.App;

internal static partial class CliOptions
{
    internal const string A = "-a";

    internal const string About = "--about";

    internal const string Active = "--active";

    internal const string C = "-c";

    internal const string CheckUpdate = "--check-update";

    internal const string ClearSession = "--clear-session";

    internal const string ClearToolState = "--clear-tool-state";

    internal const string Cli = "--cli";

    internal const string Config = "--config";

    internal const string D = "-d";

    internal const string Daemon = "--daemon";

    /// <summary>Wayscriber's name for <see cref="Toggle"/>.</summary>
    internal const string DaemonToggle = global::SharpMarker.Config.CommandLineNames.DaemonToggle;

    internal const string DrawOff = "--draw-off";

    internal const string DrawOn = "--draw-on";

    internal const string DrawStroke = "--draw-stroke";

    internal const string DrawToggle = "--draw-toggle";

    internal const string ExitAfterCapture = "--exit-after-capture";

    internal const string Freeze = "--freeze";

    internal const string FreezeOnShow = "--freeze-on-show";

    internal const string Frozen = "--frozen";

    internal const string H = "-h";

    internal const string Help = "--help";

    internal const string InstallDesktopEntry = "--install-desktop-entry";

    internal const string InstallService = "--install-service";

    internal const string LightDrawOff = "--light-draw-off";

    internal const string LightDrawOn = "--light-draw-on";

    internal const string LightDrawToggle = "--light-draw-toggle";

    internal const string LightToggle = "--light-toggle";

    internal const string LogFile = "--log-file";

    internal const string M = "-m";

    internal const string Mode = "--mode";

    internal const string NoEnable = "--no-enable";

    internal const string NoExitAfterCapture = "--no-exit-after-capture";

    internal const string NoResumeSession = "--no-resume-session";

    internal const string NoTray = "--no-tray";

    internal const string Passthrough = "--passthrough";

    internal const string Portal = "--portal";

    internal const string PrintBinds = "--print-binds";

    internal const string PrintConfig = "--print-config";

    internal const string RemoveDesktopEntry = "--remove-desktop-entry";

    internal const string RemoveService = "--remove-service";

    internal const string RenameSession = "--rename-session";

    internal const string ResumeSession = "--resume-session";

    internal const string Search = SharpMarker.Config.ConfiguratorProfileNames.SearchArgument;

    internal const string ServiceStatus = "--service-status";

    internal const string Session = "--session";

    internal const string SessionFile = "--session-file";

    internal const string SessionInfo = "--session-info";

    internal const string Signal = "--signal";

    internal const string Stop = "--stop";

    internal const string Toggle = "--toggle";

    internal const string V = "-v";

    internal const string Verbose = "--verbose";

    internal const string DaemonAction = global::SharpMarker.Config.CommandLineNames.DaemonAction;

    internal const string ListCommands = "--list-commands";

    internal const string ListLanguages = "--list-languages";

    internal const string Version = global::SharpMarker.Config.CommandLineNames.Version;

    /// <summary>Wayscriber's short form of <see cref="Version"/>; lowercase <c>-v</c> stays verbose.</summary>
    internal const string VersionShort = global::SharpMarker.Config.CommandLineNames.VersionShort;
}
