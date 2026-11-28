using SharpMarker.DesktopPreview;

namespace SharpMarker.WindowsProof.Tests;

public sealed class WindowsLifecycleSignalsTests
{
    [Theory]
    [InlineData( 0x1, nameof( PreviewLifecycleSignal.SessionActive ) )]
    [InlineData( 0x2, nameof( PreviewLifecycleSignal.SessionInactive ) )]
    [InlineData( 0x3, nameof( PreviewLifecycleSignal.SessionActive ) )]
    [InlineData( 0x4, nameof( PreviewLifecycleSignal.SessionInactive ) )]
    [InlineData( 0x7, nameof( PreviewLifecycleSignal.SessionInactive ) )]
    [InlineData( 0x8, nameof( PreviewLifecycleSignal.SessionActive ) )]
    public void SessionChangesMapToSessionSignals( int code, string expected ) =>
        Assert.Equal( expected, WindowsLifecycleSignals.FromSession( code )?.ToString( ) );

    [Theory]
    [InlineData( 0x5 )]
    [InlineData( 0x6 )]
    [InlineData( 0x9 )]
    public void LogonLogoffAndRemoteControlMeanNothingToThePreview( int code ) => Assert.Null( WindowsLifecycleSignals.FromSession( code ) );

    [Fact]
    public void SuspendAndAutomaticResumeAreSleepAndWake( )
    {
        Assert.Equal( PreviewLifecycleSignal.MachineSleep, WindowsLifecycleSignals.FromPower( 0x4 ) );
        Assert.Equal( PreviewLifecycleSignal.MachineWake, WindowsLifecycleSignals.FromPower( 0x12 ) );
        Assert.Null( WindowsLifecycleSignals.FromPower( 0x7 ) );
    }

    [Fact]
    public void TheConsoleDisplayTurningOffAndOnIsDisplaySleepAndWakeAndDimmingIsNothing( )
    {
        Assert.Equal( PreviewLifecycleSignal.DisplaysSleep, WindowsLifecycleSignals.FromDisplayState( 0 ) );
        Assert.Equal( PreviewLifecycleSignal.DisplaysWake, WindowsLifecycleSignals.FromDisplayState( 1 ) );
        Assert.Null( WindowsLifecycleSignals.FromDisplayState( 2 ) );
    }
}
