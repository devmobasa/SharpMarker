using System.Globalization;
using SharpMarker.Services.Diagnostics;

namespace SharpMarker.Configurator;

/// <summary>Control names on the Diagnostics page: its actions, its status line, and each row's value and copy button.</summary>
internal static class DiagnosticsNames
{
    internal const string Summary = "diagnostics_summary";

    internal const string ClearCommands = "diagnostics_clear_commands";

    internal const string CommandsKey = "commandsReceived";

    internal const string PerformanceKey = "performance";

    internal const string PerformanceGraph = "diagnostics_performance_graph";

    internal const string SummaryKey = "summary";

    internal const string Status = "diagnostics_status";

    internal const string CopyDebugInfo = "diagnostics_copy_all";

    internal const string Refresh = "diagnostics_refresh";

    internal const string Sections = "diagnostics_sections";

    private const string Value = "diagnostics_value_";

    private const string Copy = "diagnostics_copy_";

    private const string Separator = "_";

    /// <summary>The value of a section's row, by its position in the section.</summary>
    internal static string RowValue( DoctorSectionId section, int row ) => Value + Row( section, row );

    internal static string RowCopy( DoctorSectionId section, int row ) => Copy + Row( section, row );

    internal static string RowTarget( DoctorSectionId section, int row ) => LocalNames.Target + Row( section, row );

    internal static string IssueLink( DoctorSectionId section, int row ) => LocalNames.Issue + Row( section, row );

    internal static string RowFix( DoctorSectionId section, int row ) => LocalNames.Fix + Row( section, row );

    private static string Row( DoctorSectionId section, int row ) => section + Separator + row.ToString( CultureInfo.InvariantCulture );
}

file static class LocalNames
{
    internal const string Target = "diagnostics_target_";

    internal const string Issue = "diagnostics_issue_";

    internal const string Fix = "diagnostics_fix_";
}
