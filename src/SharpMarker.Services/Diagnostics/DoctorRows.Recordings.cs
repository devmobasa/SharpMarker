using System.Globalization;

namespace SharpMarker.Services.Diagnostics;

public static partial class DoctorRows
{
    private const double BytesPerMegabyte = 1000000;

    private static IEnumerable<DoctorRow> RecordingRows( DoctorReport report, DoctorText text )
    {
        foreach ( var take in report.UnfinishedRecordings )
        {
            var started = take.Started is { } start ? GeneratedTime( start ) : text.Unknown;
            var minutes = Math.Ceiling( take.Duration.TotalMinutes );
            var facts = string.Format( CultureInfo.CurrentCulture, text.RecordingFacts, started, minutes, take.Bytes / BytesPerMegabyte );

            yield return new( text.UnfinishedRecording, take.Folder, DoctorStatus.Warning, facts );
        }
    }
}
