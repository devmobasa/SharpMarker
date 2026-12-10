using SharpMarker.App;
using SharpMarker.Services;

namespace SharpMarker.App.Tests;

public sealed class CliTextTests
{
    [Theory]
    [InlineData( "en", DaemonControlRefusal.ActiveOnly, "Close the active overlay to release this profile." )]
    [InlineData( "en", DaemonControlRefusal.Stopping, "Wait for it to exit before trying again." )]
    [InlineData( "zh-CN", DaemonControlRefusal.ActiveOnly, "请关闭该实例的叠层。" )]
    [InlineData( "zh-CN", DaemonControlRefusal.Stopping, "请等待实例退出后重试。" )]
    public void DaemonRefusalAdviceMatchesTheInstanceAndLanguage( string language, DaemonControlRefusal refusal, string next )
    {
        var text = CliText.For( language );

        var message = text.ControlRefusal( refusal );

        Assert.EndsWith( next, message, StringComparison.Ordinal );
        Assert.DoesNotContain( "--stop", message, StringComparison.Ordinal );
    }
}
