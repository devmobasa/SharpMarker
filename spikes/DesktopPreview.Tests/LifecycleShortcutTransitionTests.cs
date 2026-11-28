using Avalonia.Headless.XUnit;

namespace SharpMarker.DesktopPreview.Tests;

public sealed class LifecycleShortcutTransitionTests
{
    [AvaloniaTheory]
    [InlineData( "MachineSleep", "MachineWake" )]
    [InlineData( "DisplaysSleep", "DisplaysWake" )]
    [InlineData( "SessionInactive", "SessionActive" )]
    public void MissingReleaseThenWakeAllowsExactlyOneFreshPress( string sleep, string wake )
    {
        using var host = new ShortcutTransitionHost( );
        host.Deliver( true );
        Assert.Equal( 1, host.Toggles );
        host.Source.Send( Enum.Parse<PreviewLifecycleSignal>( sleep ) );
        EditingTestHost.Pump( );
        host.Source.Send( Enum.Parse<PreviewLifecycleSignal>( wake ) );
        EditingTestHost.Pump( );
        Assert.Equal( 1, host.Toggles );
        host.Deliver( true );
        host.Deliver( true );
        Assert.Equal( 2, host.Toggles );
    }

    [AvaloniaFact]
    public void ChordHeldThroughWakeMustReleaseBeforeItCanToggleAgain( )
    {
        using var host = new ShortcutTransitionHost( );
        host.Deliver( true );
        host.KeyDown = true;
        host.Source.Send( PreviewLifecycleSignal.MachineSleep );
        EditingTestHost.Pump( );
        host.Source.Send( PreviewLifecycleSignal.MachineWake );
        EditingTestHost.Pump( );
        host.Deliver( true );
        Assert.Equal( 1, host.Toggles );
        host.KeyDown = false;
        host.Deliver( false );
        host.Deliver( true );
        Assert.Equal( 2, host.Toggles );
    }

    [AvaloniaFact]
    public void OrdinaryCancellationAfterWakeCannotRearmAKeyThatStillNeedsRelease( )
    {
        using var host = new ShortcutTransitionHost( );
        host.KeyDown = true;
        host.Source.Send( PreviewLifecycleSignal.SessionInactive );
        host.Source.Send( PreviewLifecycleSignal.SessionActive );
        EditingTestHost.Pump( );
        host.Delivery.Reset( );
        host.Deliver( true );
        Assert.Equal( 0, host.Toggles );
        host.Deliver( false );
        host.Deliver( true );
        Assert.Equal( 1, host.Toggles );
    }

    [AvaloniaFact]
    public void StalePressAndReleaseAfterWakeCannotToggleOrUnlatchTheFreshContact( )
    {
        using var host = new ShortcutTransitionHost( );
        host.Delivery.Post( true );
        host.Delivery.Post( false );
        var stalePress = host.Queued.Dequeue( );
        var staleRelease = host.Queued.Dequeue( );
        host.Source.Send( PreviewLifecycleSignal.DisplaysSleep );
        host.Source.Send( PreviewLifecycleSignal.DisplaysWake );
        EditingTestHost.Pump( );
        host.Deliver( true );
        stalePress( );
        staleRelease( );
        host.Deliver( true );
        Assert.Equal( 1, host.Toggles );
    }
}

internal sealed class ShortcutTransitionHost : IDisposable
{
    private readonly PreviewLifecycleCoordinator _coordinator;

    internal ShortcutTransitionHost( )
    {
        Delivery = new( ( ) => Toggles++, Queued.Enqueue );
        _coordinator = new( Source, _ => { }, _ => Delivery.ResetForLifecycle( KeyDown ) );
    }

    internal LifecycleSource Source { get; } = new( );

    internal Queue<Action> Queued { get; } = new( );

    internal PreviewShortcutDelivery Delivery { get; }

    internal bool KeyDown { get; set; }

    internal int Toggles { get; private set; }

    internal void Deliver( bool pressed )
    {
        Delivery.Post( pressed );
        Queued.Dequeue( )( );
    }

    public void Dispose( )
    {
        _coordinator.Dispose( );
        Delivery.Dispose( );
    }
}
