using System.Globalization;
using SharpMarker.Config;
using SharpMarker.Services.Diagnostics;

namespace SharpMarker.Configurator;

/// <summary>Settings › Diagnostics: its actions and states, and the report's own words in the selected language.</summary>
public sealed partial class DiagnosticsText
{
    /// <summary>The report's sections, labels and values as the page shows them. Copy debug info always copies English.</summary>
    public required DoctorText Report { get; init; }

    public required CliPathText CliPath { get; init; }

    public required SectionText SummarySearch { get; init; }

    public required SectionText CommandsSearch { get; init; }

    public required SectionText PerformanceSearch { get; init; }

    public required string Clear { get; init; }

    public required string OpenKeybindings { get; init; }

    public required string SetUp { get; init; }

    public required string Loading { get; init; }

    public required string Refresh { get; init; }

    public required string CopyDebugInfo { get; init; }

    public required string CopyDebugInfoHelp { get; init; }

    public required string WindowsPreviewHelp { get; init; }

    public required string WindowsPreviewUnavailableFormat { get; init; }

    public string WindowsPreviewUnavailable => string.Format( CultureInfo.InvariantCulture, WindowsPreviewUnavailableFormat, BuildInfo.ProductName );

    public required string OpenWindowsLogFolder { get; init; }

    public required string WindowsLogFolderUnavailableFormat { get; init; }

    public string WindowsLogFolderUnavailable => string.Format( CultureInfo.InvariantCulture, WindowsLogFolderUnavailableFormat, BuildInfo.ProductName );

    public required string WindowsLogWriterUnavailable { get; init; }

    public required string WindowsLogRotationBlocked { get; init; }

    public required string WindowsLoggingHelpFormat { get; init; }

    public string WindowsLoggingHelp => string.Format( CultureInfo.InvariantCulture, WindowsLoggingHelpFormat, BuildInfo.ProductName );

    /// <summary>Says that the overlay executable beside Settings gave no report, and where to get one.</summary>
    public required string Unavailable { get; init; }

    public required string ClearFailed { get; init; }

    public required string PerformanceFailed { get; init; }

    public required string CopyValueFormat { get; init; }

    public required string LoadFailedFormat { get; init; }

    public string CopyValue( string label ) => string.Format( CultureInfo.InvariantCulture, CopyValueFormat, label );

    public string LoadFailed( string detail ) => string.Format( CultureInfo.InvariantCulture, LoadFailedFormat, detail );
}
