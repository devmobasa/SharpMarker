using System.Reflection;
using SharpMarker.App;
using SharpMarker.Platform.Wayland;

namespace SharpMarker.App.Tests;

/// <summary>
/// An overlay is made only for a showing that takes it. One asked for while a lookup still runs is refused before it is made, so no mapped
/// overlay is left without an owner.
/// </summary>
[Collection( "Native overlay" )]
public sealed class ShowingOverlayCreationTests
{
    [Fact]
    public void AnOverlayIsNotMadeForAShowingThatCannotTakeIt( )
    {
        using var lookup = new CancellationTokenSource( );
        using var daemon = new DaemonControlTests.Daemon( );
        var created = 0;
        ShowingInternals.Field( daemon.Showing, "_createOverlay", new Func<WaylandRuntimeOptions, string?, string?, WaylandOverlayRuntime>( ( _, _, _ ) =>
        {
            created++;

            throw new IOException( "No overlay is made in this test." );
        } ) );

        ShowingInternals.Move( daemon.Showing, new ShowingState.FindingOutput( 1, lookup ) );

        var refused = Assert.Throws<TargetInvocationException>( ( ) => ShowingInternals.Invoke( daemon.Showing, "CreateOverlay" ) );

        Assert.IsType<InvalidOperationException>( refused.InnerException );
        Assert.Equal( 0, created );
        Assert.IsType<ShowingState.FindingOutput>( daemon.Showing.State );
    }
}
