using Avalonia.Headless.XUnit;

namespace SharpMarker.DesktopPreview.Tests;

public sealed class LifecycleShortcutTests
{
    [AvaloniaFact]
    public void ReleaseQueuedBeforeSuspensionCannotClearAFreshHeldPress( )
    {
        var queued = new Queue<Action>( );
        var toggles = 0;
        using var delivery = new PreviewShortcutDelivery( ( ) => toggles++, queued.Enqueue );
        delivery.Post( false );
        var staleRelease = queued.Dequeue( );
        delivery.ResetForLifecycle( held: false );
        delivery.Post( true );
        queued.Dequeue( )( );
        staleRelease( );
        delivery.Post( true );
        queued.Dequeue( )( );
        Assert.Equal( 1, toggles );
    }

    [AvaloniaFact]
    public void QueuedReleaseClearsTheLatchAfterThePressInvalidatesItsEpoch( )
    {
        var queued = new Queue<Action>( );
        var toggles = 0;
        PreviewShortcutDelivery? delivery = null;
        using ( delivery = new( ( ) =>
        {
            toggles++;
            delivery!.Reset( );
        }, queued.Enqueue ) )
        {
            delivery.Post( true );
            delivery.Post( false );
            queued.Dequeue( )( );
            queued.Dequeue( )( );
            Assert.Equal( 1, toggles );

            delivery.Post( true );
            delivery.Post( false );
            queued.Dequeue( )( );
            queued.Dequeue( )( );
            Assert.Equal( 2, toggles );
        }
    }

    [AvaloniaFact]
    public void CancellationInsideTheToggleStillConsumesTheHeldPress( )
    {
        var queued = new Queue<Action>( );
        var toggles = 0;
        PreviewShortcutDelivery? delivery = null;
        using ( delivery = new( ( ) =>
        {
            toggles++;
            delivery!.Reset( );
        }, queued.Enqueue ) )
        {
            delivery.Post( true );
            queued.Dequeue( )( );
            delivery.Post( true );
            queued.Dequeue( )( );
            Assert.Equal( 1, toggles );
            delivery.Post( false );
            queued.Dequeue( )( );
            delivery.Post( true );
            queued.Dequeue( )( );
            Assert.Equal( 2, toggles );
        }
    }

    [AvaloniaFact]
    public void ResetDropsOldDeliveriesAndMissingReleaseDoesNotLatchTheNextPress( )
    {
        var queued = new Queue<Action>( );
        var toggles = 0;
        using var delivery = new PreviewShortcutDelivery( ( ) => toggles++, queued.Enqueue );
        delivery.Post( true );
        queued.Dequeue( )( );
        delivery.Post( true );
        queued.Dequeue( )( );
        Assert.Equal( 1, toggles );
        delivery.Post( false );
        delivery.Post( true );
        delivery.Reset( );
        delivery.Post( true );
        queued.Dequeue( )( );
        queued.Dequeue( )( );
        queued.Dequeue( )( );
        Assert.Equal( 2, toggles );
        delivery.Post( true );
        queued.Dequeue( )( );
        Assert.Equal( 2, toggles );
    }

    [AvaloniaFact]
    public void DisposalMakesQueuedAndFutureDeliveriesInert( )
    {
        var queued = new Queue<Action>( );
        var toggles = 0;
        var delivery = new PreviewShortcutDelivery( ( ) => toggles++, queued.Enqueue );
        delivery.Post( true );
        delivery.Dispose( );
        delivery.Dispose( );
        delivery.Post( true );
        while ( queued.TryDequeue( out var callback ) )
        {
            callback( );
        }

        Assert.Equal( 0, toggles );
    }
}
