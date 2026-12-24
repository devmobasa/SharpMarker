using SharpMarker.Services.Diagnostics;

namespace SharpMarker.Configurator;

public sealed partial class DiagnosticsText
{
    public static DiagnosticsText English { get; } = new( )
    {
        Report = new EnglishDoctorText( ),
        CliPath = new EnglishCliPathText( ),
        SummarySearch = new( "Diagnostics summary", "Check what Wayscriber needs and open each diagnostic row that needs attention." ),
        CommandsSearch = new( "Commands received",
            "The last commands received by the daemon: activation socket, tray, portal shortcuts, times and results." ),
        PerformanceSearch = new( "Performance", "Frame times, refresh-rate budget and the last two minutes of drawing." ),
        Clear = "Clear",
        OpenKeybindings = "Open in Keybindings",
        SetUp = "Set up",
        Loading = "Collecting diagnostics…",
        Refresh = "Refresh",
        CopyDebugInfo = "Copy debug info",
        CopyDebugInfoHelp = "Copy the whole report as text, ready to paste into a bug report",
        WindowsPreviewHelp = "See the rendering backend, display refresh rate, and timing of the most recent composed frame.",
        WindowsPreviewUnavailableFormat = "Open Settings from {0} to see its diagnostics.",
        OpenWindowsLogFolder = "Open log folder",
        WindowsLogFolderUnavailableFormat = "The log folder is unavailable. Check that file logging is enabled and restart {0}.",
        WindowsLogWriterUnavailable = "Settings could not write its diagnostic log. Check the Logging settings and profile permissions.",
        WindowsLogRotationBlocked = "Log rotation is blocked. Close log viewers and check profile permissions. Some entries may be dropped.",
        WindowsLoggingHelpFormat = "Write {0} and Settings diagnostics to the Windows profile. Changes apply the next time each app starts.",
        Unavailable = "Settings could not get a report from the wayscriber executable beside it. Run wayscriber --doctor in a terminal.",
        ClearFailed = "Could not clear the received commands.",
        PerformanceFailed = "Could not read the frame times.",
        CopyValueFormat = "Copy {0}",
        LoadFailedFormat = "Diagnostics could not be collected: {0}"
    };
}
