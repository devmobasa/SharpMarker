namespace SharpMarker.Tooling.Tests;

[Trait( "Category", "Linux" )]
public sealed class DemoCliTests
{
    [Fact]
    public async Task OwnedInputRefusesAnOwnerDesktopOptionBeforeCreatingArtifacts( )
    {
        using var work = new Workspace( );
        var output = Path.Combine( work.Root, "untouched" );
        var result = await ToolCliTests.Run( "demo", "owned-input", "--run-on-desktop", "--output", output );
        Assert.Equal( 2, result.ExitCode );
        Assert.Contains( "Unknown or repeated option: --run-on-desktop", result.Error );
        Assert.False( Directory.Exists( output ) );
    }
}
