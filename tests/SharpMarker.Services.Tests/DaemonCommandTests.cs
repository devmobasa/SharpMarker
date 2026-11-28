using SharpMarker.Config;
using SharpMarker.Services;

namespace SharpMarker.Services.Tests;

public sealed class DaemonCommandTests
{
    [Theory]
    [InlineData( true, "capture_clipboard_region", "capture_file_region" )]
    [InlineData( false, "capture_file_region", "capture_clipboard_region" )]
    public void RegionAliasUsesTheCurrentConfigurationForEveryRequest( bool clipboard, string expected, string reloaded )
    {
        var config = new AppConfig { Capture = new( ) { CopyToClipboard = clipboard } };
        Assert.Equal( expected, DaemonCommands.ResolveInDaemon( "capture_region", config ) );
        var changed = config with { Capture = config.Capture with { CopyToClipboard = !clipboard } };
        Assert.Equal( reloaded, DaemonCommands.ResolveInDaemon( "capture_region", changed ) );
    }
}
