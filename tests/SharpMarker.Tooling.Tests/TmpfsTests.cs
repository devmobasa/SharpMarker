using SharpMarker.Tooling;

namespace SharpMarker.Tooling.Tests;

[Trait( "Category", "Linux" )]
public sealed class TmpfsTests
{
    [Fact]
    public void DeepestMountWinsAndEscapedMountNamesAreDecoded( )
    {
        const string mounts = "1 0 0:1 / / rw - ext4 disk rw\n2 1 0:2 / /tmp rw - tmpfs tmpfs rw\n" +
                              "3 2 0:3 / /tmp/disk rw - ext4 disk rw\n4 1 0:4 / /space\\040name rw - tmpfs tmpfs rw\n";

        TmpfsTraces.Require( "/tmp/file", mounts );
        TmpfsTraces.Require( "/space name/file", mounts );
        Assert.Throws<IOException>( ( ) => TmpfsTraces.Require( "/tmp/disk/file", mounts ) );
        Assert.Throws<IOException>( ( ) => TmpfsTraces.Require( "/tmp-other/file", mounts ) );
    }

    [Fact]
    public void TracesStayInMemoryUntilExplicitArchiveAndClosedDestinationsAreRefused( )
    {
        using var space = new Workspace( );
        var traces = new TmpfsTraces( space.Root );
        TmpfsTraces.Require( traces.Root );
        var path = traces.PathFor( "wire.trace" );
        File.WriteAllText( path, "evidence" );
        Assert.False( File.Exists( Path.Combine( space.Root, "wire.trace" ) ) );
        Assert.Throws<ArgumentException>( ( ) => traces.PathFor( "../escape" ) );
        Assert.Throws<ArgumentException>( ( ) => traces.PathFor( ".." ) );
        traces.Archive( );
        Assert.Equal( "evidence", File.ReadAllText( Path.Combine( space.Root, "wire.trace" ) ) );
        Assert.False( Directory.Exists( traces.Root ) );
        Assert.Throws<ArgumentException>( ( ) => traces.PathFor( "after.trace" ) );
        traces.Archive( );
    }

    [Fact]
    public void ArchiveFailurePreservesTheOriginalMemoryEvidence( )
    {
        using var space = new Workspace( );
        var output = space.Write( "not-a-directory", "" );
        var traces = new TmpfsTraces( output );
        var path = traces.PathFor( "retained.trace" );
        try
        {
            File.WriteAllText( path, "retained" );
            Assert.ThrowsAny<IOException>( traces.Archive );
            Assert.Equal( "retained", File.ReadAllText( path ) );
        }
        finally
        {
            Directory.Delete( traces.Root, recursive: true );
        }
    }
}
