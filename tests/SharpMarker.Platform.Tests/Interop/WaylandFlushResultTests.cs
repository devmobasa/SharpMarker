using SharpMarker.Platform.Wayland;
using SharpMarker.TestSupport;

namespace SharpMarker.Platform.Tests;

public sealed class WaylandFlushResultTests
{
    [Fact]
    public void Eagain_RequestsWritablePollingInsteadOfFailingDispatch( )
    {
        var result = new WaylandFlushResult( -1, 11 );

        Assert.False( result.Succeeded );
        Assert.True( result.WouldBlock );
    }

    [Fact]
    public void OtherErrors_AreNotClassifiedAsWouldBlock( )
    {
        var result = new WaylandFlushResult( -1, 32 );

        Assert.False( result.Succeeded );
        Assert.False( result.WouldBlock );
    }
}
