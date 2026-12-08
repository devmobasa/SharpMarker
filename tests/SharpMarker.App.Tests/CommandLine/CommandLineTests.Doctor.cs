using System.Text.Json;

namespace SharpMarker.App.Tests;

public sealed partial class CommandLineTests
{
    [Fact]
    public async Task DoctorReportsWithoutADisplayAndCreatesNothingInTheProfile( )
    {
        var result = await Run( "--doctor" );

        Assert.Equal( 0, result.ExitCode );
        Assert.Matches( @"^\d+ need a look\nWayscriber diagnostics · Generated ", result.Output );
        Assert.Contains( "\nWayland protocols\n  missing  Registry  No Wayland display: WAYLAND_DISPLAY is not set\n", result.Output );
        Assert.Contains( "  info     Configuration ", result.Output );
        foreach ( var variable in new[] { "XDG_CONFIG_HOME", "XDG_STATE_HOME", "XDG_DATA_HOME" } )
        {
            Assert.False( Directory.Exists( Profile( variable ) ), variable + " must not be created by --doctor" );
        }
    }

    [Fact]
    public async Task DoctorJsonIsTheReportsWireShape( )
    {
        var result = await Run( "--doctor", "--json" );

        Assert.Equal( 0, result.ExitCode );
        using var report = JsonDocument.Parse( result.Output );
        Assert.Equal( 1, report
            .RootElement.GetProperty( "schema" )
            .GetInt32( ) );

        Assert.Equal( "unset", report
            .RootElement.GetProperty( "wayland" )
            .GetProperty( "reach" )
            .GetString( ) );

        Assert.Equal( "not-hyprland", report
            .RootElement.GetProperty( "hyprlandKeys" )
            .GetProperty( "state" )
            .GetString( ) );

        Assert.Equal( _paths.Config, report
            .RootElement.GetProperty( "paths" )[0]
            .GetProperty( "path" )
            .GetString( ) );
    }

    [Fact]
    public async Task JsonWithoutAnActionIsAUsageError( )
    {
        var result = await Run( "--json" );

        Assert.Equal( 2, result.ExitCode );
        Assert.Empty( result.Error );
        using var report = JsonDocument.Parse( result.Output );
        Assert.Equal( "usage", report.RootElement.GetProperty( "code" ).GetString( ) );
    }
}
