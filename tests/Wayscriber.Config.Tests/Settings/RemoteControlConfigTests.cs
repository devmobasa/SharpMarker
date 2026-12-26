using Wayscriber.Config;

namespace Wayscriber.Config.Tests;

public sealed class RemoteControlConfigTests
{
    [Fact]
    public void AProfileAllowsRemoteControlByDefault( )
    {
        var config = new AppConfig( ).Normalize( );

        Assert.True( config.Daemon.AllowRemoteControl );
    }
}
