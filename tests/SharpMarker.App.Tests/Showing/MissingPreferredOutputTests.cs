using SharpMarker.App;
using SharpMarker.Config;

namespace SharpMarker.App.Tests;

/// <summary>
/// The preferred monitor is a wish. When it is not connected, as with an unplugged dock, the overlay opens on a monitor that is, and a notice
/// names the missing one.
/// </summary>
[Collection( "Native overlay" )]
public sealed class MissingPreferredOutputTests
{
    private const string Unplugged = "DP-9";

    [Theory]
    [InlineData( "en", "Preferred monitor DP-9 is not connected · opened on another monitor" )]
    [InlineData( "zh-CN", "首选显示器 DP-9 未连接 · 已在其他显示器上打开" )]
    public void AShowingOpensOnAnotherMonitorAndSaysSo( string language, string expected )
    {
        using var daemon = new DaemonControlTests.Daemon( language: language, outputs: 2, prepare: PreferUnplugged );

        daemon.ShowThroughApplication( );
        daemon.PumpUntilShown( );

        Assert.NotNull( daemon.Overlay );
        Assert.Equal( expected, daemon.Controller.State.Notices.Text );
    }

    [Fact]
    public void ALaunchWithoutTheDaemonOpensOnAnotherMonitorToo( )
    {
        using var overlay = new DaemonControlTests.Daemon( language: "en", launch: ["--active"], prepare: PreferUnplugged );

        overlay.ShowThroughApplication( );
        overlay.PumpUntilShown( );

        Assert.Contains( Unplugged, overlay.Controller.State.Notices.Text, StringComparison.Ordinal );
    }

    [Fact]
    public void AConnectedPreferredMonitorNeedsNoNotice( )
    {
        using var daemon = new DaemonControlTests.Daemon( outputs: 2 );

        daemon.ShowThroughApplication( );
        daemon.PumpUntilShown( );

        Assert.Null( daemon.Controller.State.Notices.Text );
        Assert.Equal( "TEST", daemon.Controller.State.ActiveOutputName );
    }

    private static void PreferUnplugged( AppPaths paths, ConfigurationStore store )
    {
        var config = store.Load( ).Config;
        Assert.True( store.Save( config with { Overlay = config.Overlay with { PreferredOutput = Unplugged } } ).Success );
    }
}
