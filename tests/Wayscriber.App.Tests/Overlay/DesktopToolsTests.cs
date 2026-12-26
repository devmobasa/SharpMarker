using Wayscriber.App;
using Wayscriber.Services.Processes;
using Wayscriber.TestSupport;

namespace Wayscriber.App.Tests;

public sealed class DesktopToolsTests
{
    private const string InertHelper = "/usr/bin/true";

    [Fact]
    public void ToolsKeepTheOneSecondNotifierBudgetUnlessATestWidensIt( )
    {
        var tools = new DesktopTools( "git", InertHelper, AppContext.BaseDirectory, DesktopSessionIsolation.DeadAddress, new DesktopHelper( InertHelper ) );

        Assert.Equal( 1, tools.NotificationTimeoutSeconds );
    }
}
