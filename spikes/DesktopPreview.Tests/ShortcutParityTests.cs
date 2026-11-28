using Avalonia.Headless.XUnit;
using SharpMarker.Interaction;

namespace SharpMarker.DesktopPreview.Tests;

public sealed class ShortcutParityTests
{
    [AvaloniaFact]
    public void RememberedToggleActsOnPressAndHoldingNeverStartsAHold( )
    {
        using var host = new HeldShortcutHost( toggle: true );
        host.Deliver( true );
        host.Complete( );
        Assert.True( host.Panel.IsDrawing );
        host.Time.Advance( ToggleObservationMilliseconds );
        EditingTestHost.Pump( );
        host.Deliver( true );
        Assert.True( host.Panel.IsDrawing );
        Assert.NotEqual( DrawRequest.Held, host.Session.Controller.State.Drawing.Requested );
        host.Deliver( false );
        Assert.True( host.Panel.IsDrawing );
        host.Deliver( true );
        Assert.False( host.Panel.IsInkVisible );
    }

    private const int ToggleObservationMilliseconds = 2000;
}
