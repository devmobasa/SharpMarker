using SharpMarker.Tooling;

namespace SharpMarker.Tooling.Tests;

[Trait( "Category", "Linux" )]
public sealed class OwnerCommandTests
{
    [Fact]
    public async Task OwnerRunWithoutDesktopOptInRefusesBeforeCreatingFiles( )
    {
        using var work = new Workspace( );
        var output = Path.Combine( work.Root, "untouched" );
        var result = await ToolCliTests.Run( "owner-checks", "run", "--monitor", "DP-1", "--output", output );
        Assert.Equal( 2, result.ExitCode );
        Assert.Contains( "--run-on-desktop", result.Error );
        Assert.False( Directory.Exists( output ) );
    }

    [Fact]
    public async Task ViewOnlyCannotBeCombinedWithManualResume( )
    {
        using var work = new Workspace( );
        var output = Path.Combine( work.Root, "untouched" );
        var result = await ToolCliTests.Run( "owner-checks", "resume-manual", "--view-only", "--monitor", "DP-1", "--output",
            output );

        Assert.Equal( 2, result.ExitCode );
        Assert.Contains( "--view-only", result.Error );
        Assert.False( Directory.Exists( output ) );
    }
}
