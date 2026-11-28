using SharpMarker.App;
using SharpMarker.Services.Integration;

namespace SharpMarker.App.Tests;

public sealed class IntegrationLaunchOptionsTests
{
    [Theory]
    [InlineData( "--install-service", SetupAction.InstallService )]
    [InlineData( "--remove-service", SetupAction.RemoveService )]
    [InlineData( "--install-desktop-entry", SetupAction.InstallDesktopEntry )]
    [InlineData( "--remove-desktop-entry", SetupAction.RemoveDesktopEntry )]
    [InlineData( "--service-status", SetupAction.Status )]
    public void SetupActionsNeedNoOverlay( string flag, SetupAction expected )
    {
        var options = LaunchOptions.Parse( [flag] );
        Assert.Equal( expected, options.Setup );
        Assert.False( options.Active );
        Assert.False( options.Daemon );
    }

    [Fact]
    public void InstallCanExplicitlyLeaveTheServiceDisabled( ) => Assert.True( LaunchOptions.Parse( ["--install-service", "--no-enable"] )
        .NoEnable );

    [Theory]
    [InlineData( "--no-enable" )]
    [InlineData( "--service-status", "--no-enable" )]
    [InlineData( "--remove-service", "--no-enable" )]
    [InlineData( "--install-service", "--remove-service" )]
    [InlineData( "--install-service", "--active" )]
    [InlineData( "--install-service", "--daemon" )]
    [InlineData( "--install-service", "--toggle" )]
    [InlineData( "--install-desktop-entry", "--session-info" )]
    [InlineData( "--service-status", "--print-config" )]
    [InlineData( "--service-status", "--config=config.json" )]
    [InlineData( "--service-status", "--no-tray" )]
    [InlineData( "--service-status", "--about" )]
    [InlineData( "--service-status", "--help" )]
    [InlineData( "--install-service=true" )]
    public void ConflictingAndAttachedOptionsRefuse( params string[] flags ) => Assert.Throws<ArgumentException>( ( ) => LaunchOptions.Parse( flags ) );
}
