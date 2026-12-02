using SharpMarker.Services.Integration;

namespace SharpMarker.Services.Tests;

public sealed partial class IntegrationSetupTests
{
    [Fact]
    [Trait( "Category", "Linux" )]
    public async Task BackgroundSetupPublishesPortalIdentityAndEnablesAtLoginWithoutStartingASecondInstance( )
    {
        using var work = new SetupWorkspace( );

        var installed = await work.Setup.EnableAtLoginAsync( TestContext.Current.CancellationToken );

        Assert.Equal( work.Paths.ServiceUnit, installed.Path );
        Assert.Equal( work.Service, File.ReadAllText( work.Paths.ServiceUnit ) );
        Assert.Equal( work.Desktop, File.ReadAllText( work.Paths.DesktopEntry ) );
        Assert.Contains( "--user daemon-reload", work.Calls );
        Assert.Contains( "--user enable wayscriber.service", work.Calls );
        Assert.DoesNotContain( "--user enable --now wayscriber.service", work.Calls );
        Assert.DoesNotContain( "--user start wayscriber.service", work.Calls );
    }
}
