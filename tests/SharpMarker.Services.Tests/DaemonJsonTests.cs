using System.Text.Json;
using SharpMarker.Services.Diagnostics;

namespace SharpMarker.Services.Tests;

/// <summary>The daemon's diagnostics socket writes its reply with its own context, which must write the bytes the doctor's context writes.</summary>
public sealed class DaemonJsonTests
{
    [Fact]
    public void TheSocketReplyHasTheDoctorReportsBytes( )
    {
        var time = new DateTimeOffset( 2026, 11, 5, 9, 30, 0, TimeSpan.Zero );
        var report = new ReceivedCommandsReport( ReceivedCommandsState.Available,
        [
            new( time, ReceivedCommandSource.ActivationSocket, "toggle", null ),
            new( time, ReceivedCommandSource.Tray, "settings", "busy" ),
            new( time, ReceivedCommandSource.PortalShortcut, "toggle", null )
        ] )
        {
            Performance = new( [new( 17, 9, 2.5, 3.75 )], 10, 12, null ),
            ToggleShortcut = new( true, "CTRL+ALT+D", null ) { Registered = true, TriggerDescription = "Ctrl+Alt+D" }
        };

        var written = JsonSerializer.Serialize( report, DaemonJson.Default.ReceivedCommandsReport );

        Assert.Equal( JsonSerializer.Serialize( report, DoctorJson.Default.ReceivedCommandsReport ), written );
        Assert.Contains( "\"source\": \"portal-shortcut\"", written, StringComparison.Ordinal );
        Assert.Contains( "\"state\": \"available\"", written, StringComparison.Ordinal );
        Assert.Equal( report.Entries, JsonSerializer.Deserialize( written, DaemonJson.Default.ReceivedCommandsReport )!.Entries );
    }
}
