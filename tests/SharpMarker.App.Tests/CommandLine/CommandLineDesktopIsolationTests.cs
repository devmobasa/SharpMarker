using System.Runtime.Versioning;

namespace SharpMarker.App.Tests;

[SupportedOSPlatform( "linux" )]
public sealed class CommandLineDesktopIsolationTests
{
    [Fact]
    public async Task StartupFailureUsesTheFixturesNotifierInsteadOfTheDesktops( )
    {
        using var commandLine = new CommandLineTests( );
        var home = commandLine.Profile( "HOME" );
        var session = Path.Combine( home, "broken.session" );
        File.WriteAllText( session, "broken JSON" );

        var result = await commandLine.Run( "--active", "--session", session );

        Assert.Equal( 1, result.ExitCode );
        var calls = Path.Combine( Path.GetDirectoryName( home )!, "notify-send.calls" );
        Assert.True( File.Exists( calls ), "The CLI fixture must route its startup failure through its own notifier." );
        Assert.Contains( session, File.ReadAllText( calls ), StringComparison.Ordinal );
    }
}
