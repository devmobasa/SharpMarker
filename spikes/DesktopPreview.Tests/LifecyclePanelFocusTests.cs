using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using SharpMarker.Config;
using SharpMarker.Interaction;
using MouseButton = SharpMarker.Interaction.Input.MouseButton;

namespace SharpMarker.DesktopPreview.Tests;

public sealed class LifecyclePanelFocusTests
{
    [AvaloniaFact]
    public void PanelDeactivationKeepsTheCanvasGestureAndItsSingleHistoryStep( )
    {
        using var host = new LifecycleTestHost( );
        host.Session.Execute( CommandNames.EnterRectangleMode );
        var before = host.Session.Snapshot;
        var history = before.Histories[before.Document.ActiveScene];
        host.Session.Handle( new PointerButton( host.Session.Now, new( 400, 350 ), MouseButton.Left, true, Modifiers.None ) );
        host.Session.Handle( new PointerMoved( host.Session.Now, new( 500, 450 ), PointerButtons.Left, Modifiers.None ) );
        Assert.True( host.Session.Controller.HasGesture );
        var captured = host.Session.Controller.Router.Captured;
        Assert.NotNull( captured );

        var deactivate = host.Panel.PlatformImpl!.Deactivated;
        Assert.NotNull( deactivate );
        deactivate( );
        deactivate( );
        EditingTestHost.Pump( );

        Assert.True( host.Panel.IsDrawing );
        Assert.True( host.Session.Controller.HasGesture );
        Assert.Equal( captured, host.Session.Controller.Router.Captured );
        Assert.Same( before.Document, host.Session.Snapshot.Document );
        Assert.Same( before.Histories, host.Session.Snapshot.Histories );

        host.Session.Handle( new PointerButton( host.Session.Now, new( 500, 450 ), MouseButton.Left, false, Modifiers.None ) );
        Assert.Equal( before.Document.Active.Shapes.Length + 1, host.Session.Snapshot.Document.Active.Shapes.Length );
        Assert.Equal( history.Undo.Length + 1, host.Session.Snapshot.Histories[before.Document.ActiveScene].Undo.Length );
        host.Session.Execute( CommandNames.Undo );
        Assert.Equal( before.Document.Active.Shapes, host.Session.Snapshot.Document.Active.Shapes );
    }

    [AvaloniaFact]
    public void PanelDeactivationEndsShortcutRecordingWithoutConsumingTheNextDraw( )
    {
        using var host = new LifecycleTestHost( );
        var record = host.Panel
            .GetVisualDescendants( )
            .OfType<Button>( )
            .Single( button => button.Content as string == "Record shortcut…" );
        record.RaiseEvent( new RoutedEventArgs( Button.ClickEvent ) );
        Assert.False( host.Panel.IsInkVisible );

        host.Panel.PlatformImpl!.Deactivated!( );
        var key = new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.K, KeyModifiers = KeyModifiers.Control };
        host.Panel.RaiseEvent( key );
        Assert.False( key.Handled );
        host.Panel.ToggleDrawing( );
        EditingTestHost.Pump( );
        Assert.True( host.Panel.IsDrawing );
    }
}
