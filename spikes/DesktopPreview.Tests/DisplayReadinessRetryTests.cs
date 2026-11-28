using Avalonia.Headless.XUnit;

namespace SharpMarker.DesktopPreview.Tests;

public sealed class DisplayReadinessRetryTests
{
    [AvaloniaFact]
    public void RetiredDeadlineDeliveryCannotExpireANewWindowedResizePreparation( )
    {
        using var host = new DisplayTestHost( windowed: true );
        var retiredDeadline = host.Time.CaptureDeadlineCallback( );
        EditingTestHost.Pump( );
        host.Complete( );
        Assert.True( host.Panel.IsDrawing );

        host.Time.Advance( 900 );
        host.Displays.Window!.Width--;
        EditingTestHost.Pump( );
        Assert.False( host.Displays.HasInput );
        host.Time.Advance( 100 );
        retiredDeadline( );
        EditingTestHost.Pump( );
        Assert.True( host.Panel.IsInkVisible );
        host.Complete( );
        Assert.True( host.Panel.IsDrawing );
        Assert.Equal( 0, host.Time.ActiveTimers );
    }

    [AvaloniaFact]
    public void RefreshAfterFailedValidationCanRecoverImmediatelyUsingTheCurrentDisplaySnapshot( )
    {
        using var host = new DisplayTestHost( );
        host.Displays.Placed = ( ) =>
        {
            host.Displays.ValidationAllowed = false;
            host.Displays.Placed = null;
            host.Displays.Reading = ( ) =>
            {
                host.Displays.ValidationAllowed = true;
                host.Displays.Items = [DisplayTestHost.BuiltIn with { Name = "Refreshed" }];
            };
        };

        host.Panel.ToggleDrawing( );
        EditingTestHost.Pump( );
        Assert.Equal( "Refreshed", host.Panel.SelectedDisplay!.Name );
        Assert.False( host.Displays.HasInput );
        host.Complete( );
        Assert.True( host.Panel.IsDrawing );
    }

    [AvaloniaFact]
    public void GeometryEventCanRecoverBeforeTheTimedRetry( )
    {
        using var host = new DisplayTestHost( );
        host.Displays.ValidationAllowed = false;
        host.Panel.ToggleDrawing( );
        EditingTestHost.Pump( );
        host.Displays.ValidationAllowed = true;
        host.Displays.Window!.Width--;
        EditingTestHost.Pump( );
        Assert.False( host.Displays.HasInput );
        host.Complete( );
        Assert.True( host.Panel.IsDrawing );
        Assert.Equal( 0, host.Time.ActiveTimers );
    }

    [AvaloniaFact]
    public void FailedValidationRefreshesAndReplacesBeforeWaitingForATimedRetry( )
    {
        using var host = new DisplayTestHost( );
        host.Displays.ValidationAllowed = false;
        var reads = host.Displays.Reads;
        host.Panel.ToggleDrawing( );
        EditingTestHost.Pump( );
        Assert.Equal( reads + 2, host.Displays.Reads );
        Assert.Equal( 3, host.Displays.Placements );
        Assert.False( host.Displays.HasInput );
        Assert.Empty( host.Composition.Pending );

        host.Displays.ValidationAllowed = true;
        host.Time.Advance( 100 );
        EditingTestHost.Pump( );
        Assert.False( host.Displays.HasInput );
        host.Complete( );
        Assert.True( host.Panel.IsDrawing );
        Assert.Equal( 0, host.Time.ActiveTimers );
    }

    [AvaloniaFact]
    public void PermanentlyInvalidGeometryHidesAtDeadlineAndExplicitDrawCanRetry( )
    {
        using var host = new DisplayTestHost( );
        host.Displays.ValidationAllowed = false;
        host.Panel.ToggleDrawing( );
        EditingTestHost.Pump( );
        host.Time.Advance( 999 );
        EditingTestHost.Pump( );
        Assert.True( host.Panel.IsInkVisible );

        host.Time.Advance( 1 );
        EditingTestHost.Pump( );
        Assert.False( host.Panel.IsInkVisible );
        Assert.False( host.Displays.HasInput );
        Assert.False( host.Panel.IsDrawing );
        Assert.Equal( "Drawing could not become ready within 1 second. Ink hidden; choose Draw or use the drawing shortcut to retry.",
            host.Panel.DisplayStatus );
        Assert.Equal( 0, host.Time.ActiveTimers );

        host.Displays.ValidationAllowed = true;
        host.Draw( );
        Assert.True( host.Panel.IsDrawing );
    }

    [AvaloniaFact]
    public void GeometryEventRetriesWithoutExtendingTheShowingDeadline( )
    {
        using var host = new DisplayTestHost( );
        host.Displays.ValidationAllowed = false;
        host.Panel.ToggleDrawing( );
        EditingTestHost.Pump( );
        host.Time.Advance( 900 );
        host.Displays.Window!.Width--;
        EditingTestHost.Pump( );

        host.Time.Advance( 100 );
        EditingTestHost.Pump( );
        Assert.False( host.Panel.IsInkVisible );
        Assert.False( host.Displays.HasInput );
        Assert.Equal( 0, host.Time.ActiveTimers );
    }

    [AvaloniaFact]
    public void UnacknowledgedFrameExpiresAndLateAcknowledgementCannotAcquireInput( )
    {
        using var host = new DisplayTestHost( );
        host.Panel.ToggleDrawing( );
        EditingTestHost.Pump( );
        var frame = host.Composition.Pending.Dequeue( );
        host.Time.Advance( 1000 );
        EditingTestHost.Pump( );
        Assert.False( host.Panel.IsInkVisible );
        frame.SetResult( );
        EditingTestHost.Pump( );
        Assert.False( host.Displays.HasInput );
        Assert.Equal( 0, host.Time.ActiveTimers );
    }

    [AvaloniaFact]
    public void QueuedRetryAndDeadlineCannotAffectANewerShowingOrDisposedPanel( )
    {
        using var host = new DisplayTestHost( );
        host.Displays.ValidationAllowed = false;
        host.Panel.ToggleDrawing( );
        host.Time.Advance( 1000 );
        host.Panel.HideOverlay( );
        host.Displays.ValidationAllowed = true;
        host.Draw( );
        Assert.True( host.Panel.IsDrawing );

        host.Panel.HideOverlay( );
        host.Displays.ValidationAllowed = false;
        host.Panel.ToggleDrawing( );
        host.Time.Advance( 1000 );
        host.Panel.Dispose( );
        var reads = host.Displays.Reads;
        EditingTestHost.Pump( );
        Assert.Equal( reads, host.Displays.Reads );
        Assert.False( host.Displays.HasInput );
        Assert.False( host.Panel.IsInkVisible );
        Assert.Equal( 0, host.Time.ActiveTimers );
    }
}
