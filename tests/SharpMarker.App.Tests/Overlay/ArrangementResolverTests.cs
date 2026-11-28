using System.Collections.Immutable;
using SharpMarker.Config;

namespace SharpMarker.App.Tests;

/// <summary>Choosing the monitors a showing covers from the monitor settings and the connected outputs.</summary>
public sealed class ArrangementResolverTests
{
    private static readonly ConnectedMonitor Left = new( 7, "DP-1", "Dell", "U2720Q", new( -1920, 0, 0, 1080 ) );

    private static readonly ConnectedMonitor Right = new( 9, "HDMI-A-1", "LG", "27UL850", new( 0, 0, 2560, 1440 ) );

    [Fact]
    public void TheFirstShowingGivesEveryMonitorARoleNamedAfterItsConnectorLeftToRight( )
    {
        var resolution = ArrangementResolver.Resolve( new( ), [Right, Left] );

        Assert.Equal( [7u, 9u], resolution.Arrangement!.Monitors.Select( taking => taking.Id ) );
        Assert.Equal( ["DP-1", "HDMI-A-1"], resolution.Arrangement.Monitors.Select( taking => taking.Role ) );
        Assert.Equal( ["DP-1", "HDMI-A-1"], resolution.Filled!.Roles.Select( role => role.Output ) );
        Assert.Equal( ["DP-1", "HDMI-A-1"], resolution.Filled.Roles.Select( role => role.Name ) );
    }

    [Fact]
    public void AnOutputWithoutAConnectorNameIsKnownByMakeAndModel( )
    {
        var unnamed = Left with { Name = null };

        var role = ArrangementResolver.Resolve( new( ), [unnamed, Right] ).Filled!.Roles[0];

        Assert.Equal( "monitor-1", role.Name );
        Assert.Null( role.Output );
        Assert.Equal( ("Dell", "U2720Q"), (role.Make, role.Model) );
    }

    [Fact]
    public void SettingsThatAlreadyHaveRolesAreLeftAsTheyAreAndKeepTheirOrder( )
    {
        var settings = new MonitorsConfig
        {
            Roles = [new( ) { Name = "projector", Output = "HDMI-A-1" }, new( ) { Name = "laptop", Make = "Dell", Model = "U2720Q" }]
        };

        var resolution = ArrangementResolver.Resolve( settings, [Left, Right] );

        Assert.Null( resolution.Filled );
        Assert.Equal( [9u, 7u], resolution.Arrangement!.Monitors.Select( taking => taking.Id ) );
    }

    [Fact]
    public void AMonitorWithoutARoleIsLeftOutEvenWhenOneRoleIsLeft( )
    {
        var settings = new MonitorsConfig { Roles = [new( ) { Name = "left", Output = "DP-1" }] };

        var arrangement = ArrangementResolver.Resolve( settings, [Left, Right] ).Arrangement!;

        Assert.Equal( [new MonitorTaking( 7, "left" )], arrangement.Monitors );
    }

    [Fact]
    public void NoRoleMatchingIsSingle( )
    {
        var settings = new MonitorsConfig { Roles = [new( ) { Name = "projector", Output = "HDMI-A-9" }] };

        Assert.Null( ArrangementResolver.Resolve( settings, [Left, Right] ).Arrangement );
    }

    [Fact]
    public void AnAmbiguousRuleIsRefusedRatherThanGuessed( )
    {
        var twin = Right with { Id = 11, Name = "HDMI-A-2", Make = "Dell", Model = "U2720Q", Logical = new( 2560, 0, 4480, 1080 ) };
        var settings = new MonitorsConfig { Roles = [new( ) { Name = "dell", Make = "Dell", Model = "U2720Q" }, new( ) { Name = "lg", Output = "HDMI-A-1" }] };

        var arrangement = ArrangementResolver.Resolve( settings, [Left, Right, twin] ).Arrangement!;

        Assert.Equal( [new MonitorTaking( 9, "lg" )], arrangement.Monitors );
    }

    [Fact]
    public void OneConnectedMonitorIsSingleAndWritesNothing( )
    {
        var resolution = ArrangementResolver.Resolve( new( ), ImmutableArray.Create( Left ) );

        Assert.Null( resolution.Arrangement );
        Assert.Null( resolution.Filled );
    }

    [Theory]
    [InlineData( "projector", "projector" )]
    [InlineData( "unplugged", null )]
    [InlineData( null, null )]
    public void TheToolbarKeepsToItsMonitorOnlyWhileThatMonitorTakesPart( string? toolbar, string? kept )
    {
        var settings = new MonitorsConfig
        {
            Roles = [new( ) { Name = "projector", Output = "HDMI-A-1" }, new( ) { Name = "laptop", Output = "DP-1" }],
            Toolbar = toolbar
        };

        var arrangement = ArrangementResolver.Resolve( settings, [Left, Right] ).Arrangement!;

        Assert.Equal( kept, arrangement.ToolbarRole );
    }

    [Fact]
    public void RemovingTheToolbarsRoleLetsTheToolbarFollowThePointer( )
    {
        var settings = new MonitorsConfig { Roles = [new( ) { Name = "projector", Output = "HDMI-A-1" }], Toolbar = "projector" };

        var removed = settings.Without( "projector" );

        Assert.Empty( removed.Roles );
        Assert.Null( removed.Toolbar );
        Assert.Null( (settings with { Toolbar = "  " }).Normalize( ).Toolbar );
    }
}
