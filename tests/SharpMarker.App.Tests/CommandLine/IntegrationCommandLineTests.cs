using SharpMarker.TestSupport;

namespace SharpMarker.App.Tests;

public sealed partial class CommandLineTests
{
    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task CompetingDaemonReturnsTheServicesNonRestartableExitCode( bool overrides )
    {
        using var holder = SharpMarker.Services.DaemonInstance.Acquire( _paths.StateDirectory );
        WriteConfig( _paths.Config, """{"schemaVersion":1,"overlay":{"preferredOutput":"TEST"},"session":{"save":false,"restoreOnStart":false}}""" );
        var result = await Run( overrides ? ["--daemon", "--no-tray"] : ["--daemon"] );
        Assert.Equal( 75, result.ExitCode );
        Assert.Contains( overrides ? "Launch overrides" : "already running", result.Error );
        Assert.Empty( result.Output );
    }

    [Fact]
    public async Task ServiceStatusUsesPrivateXdgAndFakeSystemctlWithoutCreatingAProfileOrDisplay( )
    {
        using var systemctl = new StandInTool( """
                                               printf '%s\n' "$*" > "$0.calls"
                                               printf 'LoadState=not-found\nUnitFileState=\nActiveState=inactive\n'
                                               exit 1
                                               """, "systemctl" );

        _helperPath = systemctl.Folder;
        var result = await Run( "--service-status" );
        Assert.Equal( 0, result.ExitCode );
        Assert.Equal( "Service file: not installed\nService enabled: not-found\nService active: inactive\nDesktop entry: not installed\n", result.Output );
        Assert.Empty( result.Error );
        Assert.Equal( "--user show wayscriber.service --property=LoadState,UnitFileState,ActiveState", File
            .ReadAllText( systemctl.Path + ".calls" )
            .Trim( ) );

        Assert.False( Directory.Exists( Profile( "XDG_CONFIG_HOME" ) ) );
        Assert.False( Directory.Exists( Profile( "XDG_DATA_HOME" ) ) );
        Assert.False( Directory.Exists( Profile( "XDG_STATE_HOME" ) ) );
    }

    [Fact]
    public async Task ServiceStatusReportsSystemdFailureOnStandardErrorWithFailureExit( )
    {
        using var systemctl = new StandInTool( "echo private-manager-unavailable >&2\nexit 1\n", "systemctl" );
        _helperPath = systemctl.Folder;
        var result = await Run( "--service-status" );
        Assert.Equal( 1, result.ExitCode );
        Assert.Empty( result.Output );
        Assert.Contains( "private-manager-unavailable", result.Error );
        Assert.False( Directory.Exists( Profile( "XDG_STATE_HOME" ) ) );
    }
}
