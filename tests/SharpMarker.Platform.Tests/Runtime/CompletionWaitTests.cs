using SharpMarker.Platform.Wayland;

namespace SharpMarker.Platform.Tests;

public sealed class CompletionWaitTests
{
    [Fact]
    public void APostedCompletionWakesAnOwnerWithoutAWaylandConnection( )
    {
        using var queue = new OwnerCompletionQueue<string>( _ => { } );

        queue.Post( "ready" );
        Assert.True( queue.Wait( TimeSpan.FromSeconds( 1 ) ) );
        var seen = new List<string>( );
        queue.Drain( seen.Add );
        Assert.Equal( new[] { "ready" }, seen );
        Assert.False( queue.Wait( TimeSpan.Zero ) );
    }
}
