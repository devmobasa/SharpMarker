using SharpMarker.TestSupport;
using static SharpMarker.App.Tests.DaemonControlTests;

namespace SharpMarker.App.Tests;

public sealed partial class PortalDrawToggleTests
{
    [Fact]
    public void APortalTapReleasedInTimeExpiresBeforeItsFirstFrame( )
    {
        var time = new ManualTimeProvider( );
        using var daemon = new Daemon( time: time );
        using var shortcuts = Shortcuts( daemon, generation: 7 );
        PortalDrawToggle( daemon, pressed: true );
        time.Advance( TimeSpan.FromMilliseconds( 40 ) );
        PortalDrawToggle( daemon, pressed: false );

        Assert.Equal( DrawRequest.Held, daemon.Pending.Drawing );

        daemon.ShowThroughApplication( );
        time.Advance( TimeSpan.FromMilliseconds( 960 ) );
        daemon.PumpUntilShown( settleOwner: false );

        Assert.True( daemon.Controller.PassingThrough );
        Assert.Equal( DrawRequest.Off, daemon.Controller.State.Drawing.Requested );
    }
}
