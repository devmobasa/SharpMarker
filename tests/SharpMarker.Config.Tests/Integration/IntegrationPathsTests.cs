using SharpMarker.Config;

namespace SharpMarker.Config.Tests;

[Trait( "Category", "WindowsKnownFailure" )]
public sealed class IntegrationPathsTests
{
    [Theory]
    [InlineData( "", "", "/profile/.config/systemd/user/wayscriber.service", "/profile/.local/share/applications/wayscriber.desktop" )]
    [InlineData( "relative", "also-relative", "/profile/.config/systemd/user/wayscriber.service", "/profile/.local/share/applications/wayscriber.desktop" )]
    [InlineData( "/profile/config", "/profile/data", "/profile/config/systemd/user/wayscriber.service", "/profile/data/applications/wayscriber.desktop" )]
    public void IntegrationUsesTheSameXdgRootsAndFallbacksAsTheProfile( string config, string data, string service, string desktop )
    {
        var paths = new AppPaths( "/profile/state", config, "/profile", data );
        Assert.Equal( service, paths.ServiceUnit );
        Assert.Equal( desktop, paths.DesktopEntry );
    }
}
