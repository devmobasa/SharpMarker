using System.Reflection;
using SharpMarker.App;

namespace SharpMarker.App.Tests;

[Collection( "Native overlay" )]
public sealed class DaemonDesktopIsolationTests
{
    [Fact]
    public void ADefaultDaemonCannotLaunchTheDesktopNotifierOrUseTheSessionBus( )
    {
        using var daemon = new DaemonControlTests.Daemon( );
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var tools = ( DesktopTools ) typeof( DesktopIntegration ).GetField( "_tools", flags )!.GetValue( daemon.Desktop )!;

        Assert.True( Path.IsPathFullyQualified( tools.Notifier ), "The notifier must be a stand-in executable path." );
        Assert.True( File.Exists( tools.Notifier ) );
        Assert.Equal( "unix:path=/nonexistent/wayscriber-test-session-bus", tools.DesktopBus );
        Assert.Equal( tools.Notifier, tools.Helper.Program );
    }
}
