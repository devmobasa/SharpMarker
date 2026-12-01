using System.Runtime.Versioning;
using SharpMarker.Services.Processes;
using SharpMarker.TestSupport;

namespace SharpMarker.Services.Tests;

[SupportedOSPlatform( "linux" )]
public sealed class DesktopNotificationTests
{
    private const double TimeoutFailureSeconds = 0.1;

    [Fact]
    public void TheProductBudgetIsOneSecond( ) => Assert.Equal( 1, DesktopNotification.DefaultTimeoutSeconds );

    [Fact]
    [Trait( "Category", "Linux" )]
    public async Task AHelperThatExceedsTheTimeoutCountsAsAFailure( )
    {
        using var helper = new StandInTool( "exec sleep 30\n" );

        var result = await DesktopNotification.ShowAsync( "Show overlay", "Refusal", TestContext.Current.CancellationToken,
            helper.Path, timeoutSeconds: TimeoutFailureSeconds );

        Assert.False( result.Success );
        Assert.Equal( ProcessFailure.Timeout, result.Failure );
    }
}
