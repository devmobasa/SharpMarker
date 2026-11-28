using System.Net.Sockets;
using SharpMarker.TestSupport;

namespace SharpMarker.Platform.Tests;

public sealed class FakeWaylandCompositorLifetimeTests
{
    [Fact]
    public void ABindFailureRemovesTheCompositorsOwnedTemporaryDirectory( )
    {
        var directory = Directory.CreateTempSubdirectory( TestPaths.Prefix );
        try
        {
            Assert.Throws<SocketException>( ( ) => new FakeWaylandCompositor( directory, TestPaths.MissingSocket ) );
            Assert.False( Directory.Exists( directory.FullName ) );
        }
        finally
        {
            // This test also removes its directory when run before the constructor cleanup exists.
            if ( Directory.Exists( directory.FullName ) )
            {
                directory.Delete( true );
            }
        }
    }

    private static class TestPaths
    {
        internal const string Prefix = "sm-wayland-constructor-";

        internal const string MissingSocket = "missing/wayland";
    }
}
