using Avalonia.Headless.XUnit;

namespace SharpMarker.DesktopPreview.Tests;

public sealed class WorkspaceObserverTests
{
    [AvaloniaFact]
    public async Task WorkspaceCallbacksQueueImmutableSignalsAndDisposalRemovesTheObserverOnce( )
    {
        var notifications = new FakeWorkspaceNotifications( );
        var source = new MacWorkspaceLifecycleSource( notifications );
        var cancellations = new List<PreviewLifecycleAction>( );
        using var coordinator = new PreviewLifecycleCoordinator( source, cancellations.Add );
        Assert.Equal( 1, notifications.Registrations );

        await Task.Run( ( ) => notifications.Publish!( PreviewLifecycleSignal.MachineSleep ) );
        EditingTestHost.Pump( );
        Assert.Equal( [PreviewLifecycleAction.Hide], cancellations );
        notifications.Publish!( PreviewLifecycleSignal.MachineWake );
        coordinator.Dispose( );
        source.Dispose( );
        Assert.Equal( 1, notifications.Removals );
        notifications.Publish!( PreviewLifecycleSignal.SessionActive );
        EditingTestHost.Pump( );
        Assert.False( coordinator.CanShow );
        Assert.Equal( [PreviewLifecycleAction.Hide], cancellations );
    }

    [AvaloniaFact]
    public void RetainedNativeCallbackAfterDisposalCannotPublish( )
    {
        var notifications = new FakeWorkspaceNotifications( );
        var source = new MacWorkspaceLifecycleSource( notifications );
        var calls = 0;
        source.Changed += _ => calls++;
        notifications.Publish!( PreviewLifecycleSignal.DisplaysSleep );
        Assert.Equal( 1, calls );
        source.Dispose( );
        source.Changed += _ => calls++;
        notifications.Publish!( PreviewLifecycleSignal.DisplaysWake );
        Assert.Equal( 1, calls );
    }

    [AvaloniaFact]
    [Trait( "Category", "Mac" )]
    public void NativeWorkspaceRegistersSevenNotificationsAndDisposesWithoutSleepingOrOpeningWindows( )
    {
        Assert.SkipUnless( OperatingSystem.IsMacOS( ), "This test exercises macOS behaviour." );

        var notifications = new MacWorkspaceNotifications( );
        using var source = new MacWorkspaceLifecycleSource( notifications );
        Assert.Equal( 7, notifications.RegisteredCount );
        Assert.Throws<InvalidOperationException>( ( ) => notifications.Register( _ => { } ) );
        source.Dispose( );
        source.Dispose( );
        Assert.Equal( 0, notifications.RegisteredCount );
        Assert.Throws<ObjectDisposedException>( ( ) => notifications.Register( _ => { } ) );
    }
}

internal sealed class FakeWorkspaceNotifications : IMacWorkspaceNotifications
{
    internal Action<PreviewLifecycleSignal>? Publish { get; private set; }

    internal int Registrations { get; private set; }

    internal int Removals { get; private set; }

    public void Register( Action<PreviewLifecycleSignal> publish )
    {
        Registrations++;
        Publish = publish;
    }

    public void Dispose( ) => Removals++;
}
