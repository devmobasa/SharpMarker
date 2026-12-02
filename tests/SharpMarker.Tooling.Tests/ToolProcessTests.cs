using SharpMarker.Tooling;

namespace SharpMarker.Tooling.Tests;

[Trait( "Category", "Linux" )]
public sealed class ToolProcessTests
{
    [Fact]
    public async Task BothStreamsAreDrainedAndTheExitCodeIsPreserved( )
    {
        var result = await ToolProcess.Run( "/bin/sh", ["-c", "printf output; printf error >&2; exit 7"], cancellation: TestContext.Current.CancellationToken );
        Assert.Equal( new CommandResult( 7, "output", "error" ), result );
    }

    [Fact]
    public async Task ADeadlineTerminatesTheOwnedChildInsteadOfHangingTheTool( )
    {
        using var work = new Workspace( );
        var marker = Path.Combine( work.Root, "continued" );
        await Assert.ThrowsAsync<TimeoutException>( ( ) => ToolProcess.Run( "/bin/sh", ["-c", "sleep 2; printf survived > \"$1\"", "test", marker],
            timeout: TimeSpan.FromMilliseconds( 100 ), cancellation: TestContext.Current.CancellationToken ) );

        await Task.Delay( 2100, TestContext.Current.CancellationToken );
        Assert.False( File.Exists( marker ) );
    }
}
