using SharpMarker.App;
using SharpMarker.Config;
using SharpMarker.TestSupport;

namespace SharpMarker.App.Tests;

/// <summary>A hold's limit runs on the application's clock, so moving that clock retires it; it used to wait on the system clock.</summary>
[Collection( "Native overlay" )]
public sealed class HoldLimitClockTests
{
    [Fact]
    public void AHoldRetiresWhenTheApplicationsClockPassesItsLimitAndNotBefore( )
    {
        var time = new ManualTimeProvider( timers: ManualTimeProvider.TimerScheduling.Manual );
        using var daemon = new DaemonControlTests.Daemon( time: time );
        daemon.ShowThroughApplication( );
        daemon.PumpUntilShown( );
        daemon.Controller.Execute( CommandNames.TogglePassthrough );
        var armed = time.ArmedTimers( );
        daemon.Handle( new DrawRequested( DrawAction.Press ) );
        Assert.True( daemon.Controller.AcquiringInput );

        // The hold arms one timer on the application's clock, due in one second; on the system clock it would arm none here.
        Assert.Equal( [.. armed, TimeSpan.FromSeconds( 1 )], time.ArmedTimers( ) );

        time.Advance( TimeSpan.FromSeconds( 1 ) );
        daemon.PumpUntil( ( ) => ShowingInternals.Field( daemon.Showing.Drawing, "_heldGeneration" ) is null );

        Assert.Equal( DrawRequest.Off, daemon.Controller.State.Drawing.Requested );
        Assert.True( daemon.Controller.PassingThrough );
    }
}
