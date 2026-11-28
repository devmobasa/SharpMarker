using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.App.Tests;

public sealed class MonitorDiscoveryTests
{
    private static readonly ConnectedMonitor Left = new( 7, "DP-1", "Dell", "U2720Q", new( -1920, 0, 0, 1080 ) );

    private static readonly ConnectedMonitor Right = new( 9, "HDMI-A-1", "LG", "27UL850", new( 0, 0, 2560, 1440 ) );

    private static readonly ConnectedMonitor New = new( 11, "DP-2", "Epson", "EB-W49", new( 2560, -200, 3840, 520 ) );

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void HotplugOnlyIncludesUnknownOutputsWhenEnabledAndNeverAuthorsRoles( bool include )
    {
        var settings = new MonitorsConfig
        {
            IncludeNew = include,
            Roles = [new( ) { Name = "left", Output = "DP-1" }, new( ) { Name = "right", Output = "HDMI-A-1" }]
        };
        ImmutableArray<ConnectedMonitor>[] topologies = [[Left, Right], [Left, Right, New], [Left, Right], [Left, Right, New with { Id = 42 }]];
        foreach ( var connected in topologies )
        {
            var resolution = ArrangementResolver.Resolve( settings, connected );
            var expectedCount = include ? connected.Length : 2;
            Assert.Equal( expectedCount, resolution.Arrangement!.Monitors.Length );
            Assert.Null( resolution.Filled );
            Assert.All( resolution.Arrangement.Monitors.Skip( 2 ), monitor => Assert.Null( monitor.Role ) );
        }
    }

    [Fact]
    public void IncludingNewOutputsWithNoRolesNeverFillsTheAuthoredConfiguration( )
    {
        var result = ArrangementResolver.Resolve( new( ) { IncludeNew = true }, [Left, Right] );

        Assert.Null( result.Filled );
        Assert.Equal( [7u, 9u], result.Arrangement!.Monitors.Select( monitor => monitor.Id ) );
        Assert.All( result.Arrangement.Monitors, monitor => Assert.Null( monitor.Role ) );
    }

    [Fact]
    public void IncludeNewCannotBypassAmbiguousRulesOrUnavailableGeometry( )
    {
        var twin = New with { Make = Left.Make, Model = Left.Model };
        var settings = new MonitorsConfig { IncludeNew = true, Roles = [new( ) { Name = "dell", Make = "Dell", Model = "U2720Q" }] };
        var unavailable = Right with { HasLogicalGeometry = false };

        Assert.Null( ArrangementResolver.Resolve( settings, [Left, twin, unavailable] ).Arrangement );

        var discovery = ArrangementResolver.Discover( settings, [Left, twin, unavailable] );
        Assert.All( discovery.Outputs, output => Assert.Null( output.Role ) );
        Assert.All( discovery.Outputs, output => Assert.False( output.CanJoin ) );
        Assert.Null( discovery.Outputs[2].Logical );
    }

    [Fact]
    public void DiscoveryStillNamesAMatchedRoleWhenTheOutputCannotJoinWithoutGeometry( )
    {
        var settings = new MonitorsConfig { Roles = [new( ) { Name = "desk", Output = "DP-1" }] };
        var output = Left with { HasLogicalGeometry = false };

        var discovered = Assert.Single( ArrangementResolver.Discover( settings, [output] ).Outputs );

        Assert.Equal( "desk", discovered.Role );
        Assert.Null( discovered.Logical );
        Assert.False( discovered.CanJoin );
    }

    [Fact]
    public void TwoRolesForOneOutputAreBothRefusedAndDiscoveryAgreesWithTheArrangement( )
    {
        var settings = new MonitorsConfig
        {
            IncludeNew = true,
            Roles = [new( ) { Name = "by-name", Output = "DP-1" }, new( ) { Name = "by-model", Make = "Dell", Model = "U2720Q" }]
        };

        var arrangement = ArrangementResolver.Resolve( settings, [Left, Right] ).Arrangement!;
        var discovery = ArrangementResolver.Discover( settings, [Left, Right with { Description = "Desk monitor", Scale = 1.5 }] );

        Assert.Equal( [new MonitorTaking( 9, null )], arrangement.Monitors );
        Assert.False( discovery.Outputs[0].CanJoin );
        Assert.True( discovery.Outputs[1].CanJoin );
        Assert.Equal( "Desk monitor", discovery.Outputs[1].Description );
        Assert.Equal( 1.5, discovery.Outputs[1].Scale );
        Assert.Equal( new MonitorRect( 0, 0, 2560, 1440 ), discovery.Outputs[1].Logical );
    }
}
