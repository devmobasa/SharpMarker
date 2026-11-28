using SharpMarker.Services.Diagnostics;

namespace SharpMarker.Services.Tests;

public sealed class DoctorRecordingTests
{
    [Fact]
    public void TheDoctorReportsTheRecordingFactsAndPrivateFolder( )
    {
        var started = new DateTimeOffset( 2026, 11, 1, 10, 7, 0, TimeSpan.Zero );
        var report = DoctorSamples.Report( ) with
        {
            UnfinishedRecordings = [new( "/private/takes/one", started, TimeSpan.FromMinutes( 8 ), 124000000, started.AddMinutes( 8 ) )]
        };
        var text = DoctorSamples.Text( report );

        Assert.Contains( "/private/takes/one", text, StringComparison.Ordinal );
        Assert.Contains( "2026-11-01 10:07:00 UTC", text, StringComparison.Ordinal );
        Assert.Contains( "8 min", text, StringComparison.Ordinal );
        Assert.Contains( "124 MB", text, StringComparison.Ordinal );
    }
}
