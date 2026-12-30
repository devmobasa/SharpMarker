using System.Text.Json;
using Wayscriber.Config;
using Wayscriber.Services;
using Wayscriber.TestSupport;

namespace Wayscriber.App.Tests;

public sealed partial class CliMannersTests
{
    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task ServiceStatusJsonReportsStatusOrAClassifiedError( bool failed )
    {
        var script = failed ? "echo manager-offline >&2\nexit 1\n" : "printf 'LoadState=loaded\nUnitFileState=enabled\nActiveState=active\n'";
        using var systemctl = new StandInTool( script, "systemctl" );
        _cli.HelperPath = systemctl.Folder;

        var result = await _cli.Run( "--service-status", "--json" );

        Assert.Equal( failed ? 1 : 0, result.ExitCode );
        Assert.Empty( result.Error );
        using var report = JsonDocument.Parse( result.Output );
        if ( failed )
        {
            Assert.Equal( "unavailable", report.RootElement.GetProperty( "code" ).GetString( ) );
            Assert.Contains( "manager-offline", report.RootElement.GetProperty( "message" ).GetString( ) );
        }
        else
        {
            Assert.Equal( 1, report.RootElement.GetProperty( "version" ).GetInt32( ) );
            Assert.Equal( "enabled", report.RootElement.GetProperty( "enabled" ).GetString( ) );
        }
    }

    [Fact]
    public async Task InstallServiceReturnsFailureWhenTheUserServiceManagerRejectsTheInstall( )
    {
        using var systemctl = new StandInTool( "echo 'test service manager refusal' >&2\nexit 1\n", "systemctl" );
        _cli.HelperPath = systemctl.Folder;

        var result = await _cli.Run( "--install-service" );

        Assert.Equal( 1, result.ExitCode );
        Assert.Contains( "test service manager refusal", result.Error );
        Assert.Empty( result.Output );
    }

    [Fact]
    public async Task RemoveDesktopEntryReturnsFailureForAnUnownedFile( )
    {
        var entry = Path.Combine( _cli.Profile( "XDG_DATA_HOME" ), "applications", "wayscriber.desktop" );
        CommandLineTests.WriteConfig( entry, "[Desktop Entry]" );

        var result = await _cli.Run( "--remove-desktop-entry" );

        Assert.Equal( 1, result.ExitCode );
        Assert.Contains( entry, result.Error );
        Assert.Empty( result.Output );
        Assert.Equal( "[Desktop Entry]", File.ReadAllText( entry ) );
    }

    [Theory]
    [InlineData( null, "already running", "Close the active overlay, or run wayscriber --stop if a daemon holds the profile. Then retry." )]
    [InlineData( "--no-tray", "Launch overrides", "Close the active overlay, or run wayscriber --stop if a daemon holds the profile. Then retry." )]
    [InlineData( "--language=zh-CN", "启动选项无法更改运行中的实例。", "如果是活动叠层，请关闭它。如果后台实例占用此配置，请运行 wayscriber --stop。然后重试。" )]
    public async Task CompetingDaemonExplainsHowToReleaseTheProfileAndReturnsTheNonRestartableExitCode( string? option, string reason, string advice )
    {
        // Keep the plain --daemon case on a bare lease so one CLI test still exercises the full 10 s startup budget.
        using var holder = AcquireCompetingHolder( _cli.Paths.StateDirectory, bareLease: option is null );

        CommandLineTests.WriteConfig( _cli.Paths.Config,
            """{"schemaVersion":1,"overlay":{"preferredOutput":"TEST"},"session":{"save":false,"restoreOnStart":false}}""" );

        var result = await _cli.Run( option is null ? ["--daemon"] : ["--daemon", option] );

        Assert.Equal( 75, result.ExitCode );
        Assert.Contains( reason, result.Error, StringComparison.Ordinal );
        Assert.EndsWith( advice, result.Error.Trim( ), StringComparison.Ordinal );
        Assert.DoesNotContain( "stop it before launching", result.Error, StringComparison.Ordinal );
        Assert.Empty( result.Output );
    }

    [Fact]
    public async Task DaemonLeaseRefusalUsesTheLanguageFromTheEnvironment( )
    {
        using var holder = AcquireCompetingHolder( _cli.Paths.StateDirectory, bareLease: false );
        _cli.InterfaceLanguage = UiLanguageNames.SimplifiedChinese;

        var result = await _cli.Run( "--daemon" );

        Assert.Equal( 75, result.ExitCode );
        Assert.Empty( result.Output );
        Assert.Equal( ["此状态配置中已有 Wayscriber 实例。", "如果是活动叠层，请关闭它。如果后台实例占用此配置，请运行 wayscriber --stop。然后重试。"],
            result.Error.Trim( ).Split( '\n' ) );
    }

    /// <summary>
    /// Holds the profile as either a bare lease (exercising the real 10 s startup wait) or a live daemon that refuses Yield.
    /// </summary>
    private static DaemonInstance AcquireCompetingHolder( string stateDirectory, bool bareLease )
    {
        if ( bareLease )
        {
            return DaemonInstance.Acquire( stateDirectory );
        }

        var holder = DaemonInstance.TryAcquire( stateDirectory, daemon: true );
        Assert.NotNull( holder );
        holder.RegisterDispatch( static ( _, _ ) => Task.FromResult( false ), TimeProvider.System );

        return holder;
    }

    [Fact]
    public async Task ServiceStatusUsesPrivateXdgAndFakeSystemctlWithoutCreatingAProfileOrDisplay( )
    {
        using var systemctl = new StandInTool( """
                                               printf '%s\n' "$*" > "$0.calls"
                                               printf 'LoadState=not-found\nUnitFileState=\nActiveState=inactive\n'
                                               exit 1
                                               """, "systemctl" );

        _cli.HelperPath = systemctl.Folder;
        var result = await _cli.Run( "--service-status" );
        Assert.Equal( 0, result.ExitCode );
        Assert.Equal( "Service file: not installed\nService enabled: not-found\nService active: inactive\nDesktop entry: not installed\n", result.Output );
        Assert.Empty( result.Error );
        Assert.Equal( "--user show wayscriber.service --property=LoadState,UnitFileState,ActiveState", File
            .ReadAllText( systemctl.Path + ".calls" )
            .Trim( ) );

        Assert.False( Directory.Exists( _cli.Profile( "XDG_CONFIG_HOME" ) ) );
        Assert.False( Directory.Exists( _cli.Profile( "XDG_DATA_HOME" ) ) );
        Assert.False( Directory.Exists( _cli.Profile( "XDG_STATE_HOME" ) ) );
    }

    [Fact]
    public async Task ServiceStatusReportsSystemdFailureOnStandardErrorWithFailureExit( )
    {
        using var systemctl = new StandInTool( "echo private-manager-unavailable >&2\nexit 1\n", "systemctl" );
        _cli.HelperPath = systemctl.Folder;
        var result = await _cli.Run( "--service-status" );
        Assert.Equal( 1, result.ExitCode );
        Assert.Empty( result.Output );
        Assert.Contains( "private-manager-unavailable", result.Error );
        Assert.False( Directory.Exists( _cli.Profile( "XDG_STATE_HOME" ) ) );
    }
}
