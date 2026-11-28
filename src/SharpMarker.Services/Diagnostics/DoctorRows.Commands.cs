using System.Collections.Immutable;
using System.Globalization;

namespace SharpMarker.Services.Diagnostics;

public static partial class DoctorRows
{
    private static ImmutableArray<DoctorRow> CommandsRows( ReceivedCommandsReport report, DoctorText text )
    {
        if ( report.State != ReceivedCommandsState.Available || report.Entries.IsEmpty )
        {
            return [new( text.Sections[DoctorSectionId.CommandsReceived], text.CommandHistoryState( report.State ), DoctorStatus.Info )];
        }

        return [.. report.Entries.Select( entry => new DoctorRow(
            entry.Time.ToUniversalTime( ).ToString( LocalNames.CommandTimeFormat, CultureInfo.InvariantCulture ), entry.Command,
            entry.Refusal is null ? DoctorStatus.Ok : DoctorStatus.Info,
            text.CommandSource( entry.Source ) + text.PartSeparator + text.CommandResult( entry.Refusal ) ) )];
    }
}

file static class LocalNames
{
    internal const string CommandTimeFormat = "HH:mm:ss 'UTC'";
}
