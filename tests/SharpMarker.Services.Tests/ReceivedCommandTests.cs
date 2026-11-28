using System.Text.Json;
using SharpMarker.Services.Diagnostics;

namespace SharpMarker.Services.Tests;

public sealed class ReceivedCommandTests
{
    [Fact]
    public void RingWrapsInReceiptOrderClearsAndAddsWithoutAllocating( )
    {
        var ring = new ReceivedCommandRing( );
        var time = DateTimeOffset.UnixEpoch;
        ring.Add( time, ReceivedCommandSource.ActivationSocket, "toggle", null );
        var before = GC.GetAllocatedBytesForCurrentThread( );
        for ( var index = 0; index < 24; index++ )
        {
            ring.Add( time.AddSeconds( index ), ReceivedCommandSource.Tray, "show_activity", "Busy" );
        }

        Assert.Equal( 0, GC.GetAllocatedBytesForCurrentThread( ) - before );
        var snapshot = ring.Snapshot( );
        Assert.Equal( 20, snapshot.Length );
        Assert.Equal( time.AddSeconds( 23 ), snapshot[0].Time );
        Assert.Equal( time.AddSeconds( 4 ), snapshot[^1].Time );
        Assert.All( snapshot, entry => Assert.Equal( "Busy", entry.Refusal ) );
        ring.Clear( );
        Assert.Empty( ring.Snapshot( ) );
    }

    [Fact]
    public void TheAdditiveReportFieldUsesStableLiteralWireKeysAndValues( )
    {
        var report = DoctorSamples.Report( ) with
        {
            CommandsReceived = new( ReceivedCommandsState.Available,
                [new( DateTimeOffset.UnixEpoch, ReceivedCommandSource.PortalShortcut, "draw-toggle", "Busy" )] )
        };

        var json = JsonSerializer.Serialize( report, DoctorJson.Default.DoctorReport );
        using var document = JsonDocument.Parse( json );
        var commands = document.RootElement.GetProperty( "commandsReceived" );
        Assert.Equal( "available", commands.GetProperty( "state" ).GetString( ) );
        var entry = commands.GetProperty( "entries" )[0];
        Assert.Equal( "portal-shortcut", entry.GetProperty( "source" ).GetString( ) );
        Assert.Equal( "draw-toggle", entry.GetProperty( "command" ).GetString( ) );
        Assert.Equal( "Busy", entry.GetProperty( "refusal" ).GetString( ) );
        Assert.Equal( "refused", entry.GetProperty( "result" ).GetString( ) );
        var parsed = JsonSerializer.Deserialize( json, DoctorJson.Default.DoctorReport );
        Assert.NotNull( parsed );
        Assert.Equal( "draw-toggle", Assert.Single( parsed.CommandsReceived.Entries ).Command );
    }

    [Fact]
    public void SummaryAndTextReportStartWithTheSameCountOfRowsNeedingAttention( )
    {
        var report = DoctorSamples.Report( );
        var text = new EnglishDoctorText( );
        var summary = DoctorSummary.Build( report, text );
        Assert.NotEmpty( summary.Issues );
        Assert.Equal( summary.Issues.Length + " need a look", summary.Line );
        Assert.StartsWith( summary.Line + "\n", DoctorTextReport.Format( report, text ), StringComparison.Ordinal );
        Assert.Contains( summary.Issues, issue => issue.Section == DoctorSectionId.HyprlandKeys && issue.Fix == DoctorFix.Keybindings );
    }

    [Fact]
    public void AHealthyReportHasNoLinksAndAMissingUserServiceOffersSetup( )
    {
        var sample = DoctorSamples.Report( );
        var healthy = sample with
        {
            Wayland = sample.Wayland with { Protocols = [.. sample.Wayland.Protocols.Select( protocol => protocol with { Version = 1 } )] },
            Tools = [.. sample.Tools.Select( tool => tool with { State = DoctorToolState.Found, Version = "1", MissingLanguages = [], Detail = null } )],
            HyprlandKeys = new( DoctorHyprlandState.Read, null, [] ),
            Language = sample.Language with { ChineseFont = "Covered font" }
        };

        var text = new EnglishDoctorText( );
        var summary = DoctorSummary.Build( healthy, text );
        Assert.Equal( "✓ Everything Wayscriber needs is here", summary.Line );
        Assert.Empty( summary.Issues );
        var missing = healthy with
        {
            Background = healthy.Background with
            {
                Service = healthy.Background.Service with { UnitFile = SharpMarker.Services.Integration.SetupFileState.NotInstalled }
            }
        };

        Assert.Equal( DoctorFix.Background, Assert.Single( DoctorSummary.Build( missing, text ).Issues ).Fix );
    }

    [Fact]
    public void AReportFromBeforeTheAdditiveFieldStillReadsWithAnUnsupportedSection( )
    {
        var json = JsonSerializer.Serialize( DoctorSamples.Report( ), DoctorJson.Default.DoctorReport );
        var node = System.Text.Json.Nodes.JsonNode.Parse( json );
        Assert.NotNull( node );
        Assert.True( node.AsObject( ).Remove( "commandsReceived" ) );
        var report = DoctorReportReader.Parse( node.ToJsonString( ) );
        Assert.NotNull( report );
        Assert.Equal( ReceivedCommandsState.Unsupported, report.CommandsReceived.State );
    }
}
