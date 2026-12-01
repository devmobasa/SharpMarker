using SharpMarker.Tooling;

namespace SharpMarker.Tooling.Tests;

[Trait( "Category", "Linux" )]
public sealed class PointerDeviceTests
{
    [Fact]
    public async Task ReleasesAllHeldInputsOnCancellationAndEofWithoutOwnership( )
    {
        using var root = new TemporaryDirectory( );
        using var children = new HarnessProcesses( root.Root, root.Root );
        var child = children.Spawn( ["/bin/sh", "-c", "cat; printf 'EOF release\\n'"], "pointer", new Dictionary<string, string> { ["PATH"] = "/usr/bin:/bin" },
            input: true );

        await using ( var pointer = new PointerDevice( child, Path.Combine( root.Root, "pointer.trace" ), ( ) => new( false, false, null ), ( ) => { } ) )
        {
            await Assert.ThrowsAsync<BaselineAborted>( ( ) => pointer.Send( "mods ctrl-alt", TestContext.Current.CancellationToken ) );
        }

        var text = File.ReadAllText( Path.Combine( root.Root, "pointer.trace" ) );
        Assert.Equal( "mods none\nup\nup middle\nup right\nEOF release\n", text );
    }

    [Fact]
    public async Task BarrierRequiresAnAcknowledgementAndNeverFabricatesATimestamp( )
    {
        using var root = new TemporaryDirectory( );
        using var children = new HarnessProcesses( root.Root, root.Root );
        var child = children.Spawn( ["/bin/sh", "-c", "while read cmd id; do test \"$cmd\" = barrier && printf '%s 86401000000\\n' \"$id\"; done"], "pointer",
            new Dictionary<string, string> { ["PATH"] = "/usr/bin:/bin" }, input: true );

        await using var pointer = new PointerDevice( child, Path.Combine( root.Root, "pointer.trace" ), ( ) => new( true, true, 7 ), ( ) => { } );

        Assert.Equal( 1, await pointer.Barrier( TestContext.Current.CancellationToken ) );
    }
}
