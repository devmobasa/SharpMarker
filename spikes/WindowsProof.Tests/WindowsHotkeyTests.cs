using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using SharpMarker.DesktopPreview;

namespace SharpMarker.WindowsProof.Tests;

/// <summary>The holder against the shared delivery rules, with the chord's keys read from a field instead of the keyboard.</summary>
[Trait( "Category", "MacKnownFailure" )]
public sealed class WindowsHotkeyTests
{
    private bool _down = true;

    private int _presses;

    private int _releases;

    private int _retired;

    [AvaloniaFact]
    public void EachTogglePressTogglesOnceWithoutAPoll( )
    {
        var toggle = new WindowsHotkey( ( ) => _presses++, null, ( ) => _down, ( ) => _retired++ );

        toggle.Pressed( );
        Dispatcher.UIThread.RunJobs( );
        toggle.Pressed( );
        Dispatcher.UIThread.RunJobs( );

        Assert.Equal( 2, _presses );
    }

    [AvaloniaFact]
    public void AHoldPressesOnceAndReleasesWhenThePollFindsTheChordUp( )
    {
        var hold = Hold( );

        hold.Pressed( );
        hold.PollCurrent( );
        Dispatcher.UIThread.RunJobs( );
        Assert.Equal( (1, 0), (_presses, _releases) );

        _down = false;
        hold.PollCurrent( );
        Dispatcher.UIThread.RunJobs( );
        Assert.Equal( (1, 1), (_presses, _releases) );
    }

    [AvaloniaFact]
    public void AFreshPressAfterALifecycleResetWithTheChordHeldIsDelivered( )
    {
        var hold = Hold( );
        hold.Pressed( );
        Dispatcher.UIThread.RunJobs( );

        hold.ResetForLifecycle( );
        Dispatcher.UIThread.RunJobs( );
        _down = false;
        hold.PollCurrent( );
        _down = true;
        hold.Pressed( );
        Dispatcher.UIThread.RunJobs( );

        Assert.Equal( 2, _presses );
    }

    [AvaloniaFact]
    public void ASecondPressWhileStillWatchingEndsTheFirstHoldBeforeTheSecondStarts( )
    {
        var hold = Hold( );

        hold.Pressed( );
        hold.Pressed( );
        Dispatcher.UIThread.RunJobs( );

        Assert.Equal( (2, 1), (_presses, _releases) );
    }

    [AvaloniaFact]
    public void ARetiredRegistrationIgnoresPressesAndPollsAndRetiresOnce( )
    {
        var hold = Hold( );

        hold.Dispose( );
        hold.Pressed( );
        hold.PollCurrent( );
        hold.Dispose( );
        Dispatcher.UIThread.RunJobs( );

        Assert.Equal( (0, 0, 1), (_presses, _releases, _retired) );
    }

    [AvaloniaFact]
    public void TemporaryF6IgnoresThePressAlreadyDownAtRegistration( )
    {
        using var f6 = new WindowsHotkey( ( ) => _presses++, null, ( ) => _down, ( ) => _retired++, alreadyDown: true );

        f6.Pressed( );
        f6.PollCurrent( );
        f6.Pressed( );
        Dispatcher.UIThread.RunJobs( );
        Assert.Equal( 0, _presses );

        _down = false;
        f6.PollCurrent( );
        _down = true;
        f6.Pressed( );
        Dispatcher.UIThread.RunJobs( );
        Assert.Equal( 1, _presses );
    }

    [AvaloniaFact]
    public void RegistrationConflictLeavesTheModifiedChordLive( )
    {
        using var service = new WindowsHotkeys( ( _, _, key ) => key == 0x75 ? 1409 : 0, _ => 0, _ => false );
        using var chord = service.TryRegister( PreviewShortcut.Default, ( ) => _presses++, out var status, released: null );
        Assert.NotNull( chord );
        Assert.Equal( 0, status );

        Assert.Null( service.TryRegisterTemporaryF6( ( ) => throw new InvalidOperationException( ), out status ) );
        Assert.Equal( 1409, status );
        service.Deliver( 1 );
        service.Deliver( 2 );
        Dispatcher.UIThread.RunJobs( );

        Assert.Equal( 1, _presses );
    }

    [AvaloniaFact]
    public void RetirementRejectsQueuedAndLateNativeEventsAcrossReRegistration( )
    {
        var retired = new List<int>( );
        using var service = new WindowsHotkeys( ( _, _, _ ) => 0, id =>
        {
            retired.Add( id );

            return 0;
        }, _ => false );
        var original = service.TryRegisterTemporaryF6( ( ) => _presses++, out _ );
        Assert.NotNull( original );
        service.Deliver( 1 );
        original.Dispose( );

        using var replacement = service.TryRegisterTemporaryF6( ( ) => _presses++, out _ );
        Assert.NotNull( replacement );
        service.Deliver( 1 );
        service.Deliver( 2 );
        Dispatcher.UIThread.RunJobs( );

        Assert.Equal( [1], retired );
        Assert.Equal( 1, _presses );
    }

    [AvaloniaFact]
    public void TemporaryRegistrationReleaseFailureSignalsTheOwnerAndStopsDelivery( )
    {
        var reported = new List<Exception>( );
        using var service = new WindowsHotkeys( ( _, _, _ ) => 0, _ => 5, _ => false, reported.Add );
        var f6 = service.TryRegisterTemporaryF6( ( ) => _presses++, out _ );
        Assert.NotNull( f6 );

        f6.Dispose( );
        service.Deliver( 1 );
        Dispatcher.UIThread.RunJobs( );

        Assert.Single( reported );
        Assert.Equal( 0, _presses );
    }

    private WindowsHotkey Hold( ) => new( ( ) => _presses++, ( ) => _releases++, ( ) => _down, ( ) => _retired++ );
}
