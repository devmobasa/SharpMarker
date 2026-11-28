using System.Text;
using SharpMarker.Config;

namespace SharpMarker.Config.Tests;

public sealed class MonitorDiscoveryProtocolTests
{
    [Fact]
    public async Task StartupAndRefreshAreSeparateVersionedLinesAndOwnerEofEndsTheReader( )
    {
        var output = new ConnectedOutput( 42, "DP-1", "Desk\nmonitor", "Dell", "U2720Q", new( -1920, 0, 1920, 1080 ), 1.5, "left", false );
        var startup = new MonitorDiscovery( MonitorDiscoveryProtocol.Version, true, [output] );
        var refreshed = new MonitorDiscovery( MonitorDiscoveryProtocol.Version, true, [] );
        var first = MonitorDiscoveryProtocol.Write( startup );
        Assert.DoesNotContain( '\n', first );
        Assert.Contains( "\"version\":1", first );
        Assert.Contains( "\"role\":\"left\"", first );

        var received = new List<MonitorDiscovery>( );
        using var input = new MemoryStream( Encoding.UTF8.GetBytes( first + "\n{\"version\":99}\n" + MonitorDiscoveryProtocol.Write( refreshed ) + "\n" ) );
        await MonitorDiscoveryProtocol.FollowAsync( input, received.Add, TestContext.Current.CancellationToken );

        Assert.Equal( 2, received.Count );
        Assert.Equal( output, Assert.Single( received[0].Outputs ) );
        Assert.Empty( received[1].Outputs );
    }

    /// <summary>
    /// Every snapshot from the Windows preview names the session file whose live lease it holds, and one without a file withdraws it, as each
    /// snapshot replaces the last.
    /// </summary>
    [Fact]
    public async Task EachSnapshotNamesTheSessionFileThePreviewHoldsAndOneWithoutWithdrawsIt( )
    {
        const string Held = @"C:\Users\someone\AppData\Local\SharpMarker\default.wayscriber";
        var held = new MonitorDiscovery( MonitorDiscoveryProtocol.Version, true, [] ) { WindowsHeldSession = Held };
        var withdrawn = held with { WindowsHeldSession = null };
        var first = MonitorDiscoveryProtocol.Write( held );
        Assert.Contains( "\"windowsHeldSession\":", first );
        Assert.DoesNotContain( "windowsHeldSession", MonitorDiscoveryProtocol.Write( withdrawn ) );

        var received = new List<MonitorDiscovery>( );
        using var input = new MemoryStream( Encoding.UTF8.GetBytes( first + "\n" + MonitorDiscoveryProtocol.Write( withdrawn ) + "\n" ) );
        await MonitorDiscoveryProtocol.FollowAsync( input, received.Add, TestContext.Current.CancellationToken );

        Assert.Equal( new[] { Held, null }, received.Select( snapshot => snapshot.WindowsHeldSession ) );
    }

    [Fact]
    public void WindowsIdentityRoundTripsAlongsideTheCurrentAliasAndPhysicalBounds( )
    {
        var target = new string( 'A', 64 );
        var output = new ConnectedOutput( 4, @"\\.\DISPLAY4", "Studio display", null, null, null, 1.5, null, false )
        {
            WindowsIdentity = new( WindowsDisplayIdentityStatus.Identified, target, new( -2240, 100, 2240, 1260 ), false )
        };
        var payload = MonitorDiscoveryProtocol.Write( new MonitorDiscovery( MonitorDiscoveryProtocol.Version, true, [output] ) );

        Assert.Equal( output, Assert.Single( MonitorDiscoveryProtocol.Read( payload )!.Outputs ) );
        Assert.False( WindowsDisplayPreference.TryParse( output.Name, out _ ) );
        var preference = new WindowsDisplayPreference( target, "Studio display | left" );
        Assert.True( WindowsDisplayPreference.TryParse( preference.Encode( ), out var parsed ) );
        Assert.Equal( preference, parsed );
    }

    [Fact]
    public void DraftRequestsRoundTripWithoutApplyingOrSavingAnythingAndUnknownMessagesAreRefused( )
    {
        var request = new MonitorDiscoveryRequest( 1, new( ) { IncludeNew = true, Roles = [new( ) { Name = "desk", Make = "Dell", Model = "U2720Q" }] } );
        var written = MonitorDiscoveryProtocol.Write( request );
        var received = MonitorDiscoveryProtocol.ReadRequest( written );

        Assert.Equal( request, received );
        Assert.Contains( "\"includeNew\":true", written );
        Assert.Null( MonitorDiscoveryProtocol.Read( written ) );
        Assert.Null( MonitorDiscoveryProtocol.ReadRequest( "{\"version\":2,\"monitors\":{}}" ) );
        Assert.Null( MonitorDiscoveryProtocol.Read( "{\"version\":1,\"available\":true}" ) );
        Assert.Null( MonitorDiscoveryProtocol.Read( "{\"version\":1,\"available\":true,\"outputs\":null}" ) );
        Assert.Null( MonitorDiscoveryProtocol.ReadRequest( "not JSON" ) );
    }
}
