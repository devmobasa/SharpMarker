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

        var result = await commandLine.Run( "--active" );

        Assert.Equal( 1, result.ExitCode );
        var calls = Path.Combine( Path.GetDirectoryName( home )!, "notify-send.calls" );
        Assert.True( File.Exists( calls ), "The CLI fixture must route its startup failure through its own notifier." );
        Assert.Contains( "Wayscriber could not start", File.ReadAllText( calls ), StringComparison.Ordinal );
    }

    /// <summary>A launch that ends before the application exists is told as well; a command that shows no overlay is not.</summary>
    [Theory]
    [InlineData( "--active", true )]
    [InlineData( "--freeze", true )]
    [InlineData( "--daemon", false )]
    public async Task OnlyALaunchThatOpensTheOverlayTellsAnUnreadableConfiguration( string mode, bool told )
    {
        using var commandLine = new CommandLineTests( );
        var home = commandLine.Profile( "HOME" );
        var config = Path.Combine( home, "broken.json" );
        File.WriteAllText( config, "{" );

        var result = await commandLine.Run( mode, "--config", config );

        Assert.Equal( 1, result.ExitCode );
        Assert.Equal( told, File.Exists( Path.Combine( Path.GetDirectoryName( home )!, "notify-send.calls" ) ) );
    }
}
