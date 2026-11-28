using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;

namespace SharpMarker.DesktopPreview.Tests;

public sealed class MenuBarTests
{
    [AvaloniaFact]
    public void MenuCanRecoverHiddenControlsWithoutLosingInkAndToggleFromPassThrough( )
    {
        var session = new PreviewSession( );
        using var panel = PanelTestFactory.Create( windowed: true, ( ) => { }, session );
        using var menuBar = new PreviewMenu( Application.Current!, panel );
        var menu = menuBar.CreateMenu( );
        try
        {
            panel.Show( );
            EditingTestHost.Pump( );
            var snapshot = session.Snapshot;
            panel.Close( );
            Assert.False( panel.IsVisible );
            Invoke( menu, "Show controls" );
            Assert.True( panel.IsVisible );
            Assert.Same( snapshot, session.Snapshot );
            Invoke( menu, "Pass through" );
            Assert.False( panel.IsDrawing );
            var toggle = menu.Items.OfType<NativeMenuItem>( ).Single( item => item.Header == "Draw" );
            toggle.Command!.Execute( null );
            EditingTestHost.Pump( );
            Assert.True( panel.IsDrawing );
            Assert.Equal( "Hide drawing", toggle.Header );
            toggle.Command!.Execute( null );
            Assert.False( panel.IsDrawing );
            Assert.Same( snapshot, session.Snapshot );
        }
        finally
        {
            panel.Dispose( );
            panel.Close( );
        }
    }

    [AvaloniaFact]
    public async Task DrawingItemNamesTheRegisteredToggleShortcut( )
    {
        using var host = new ShortcutBindingHost( );
        await host.InitializeAsync( );
        Assert.Equal( PreviewShortcut.Default, host.Panel.Shortcuts.RegisteredShortcut( PreviewShortcutAction.Toggle ) );
        var shortcut = host.Panel.Shortcuts.DisplayShortcut( PreviewShortcut.Default );
        using var menuBar = new PreviewMenu( Application.Current!, host.Panel );
        var menu = menuBar.CreateMenu( );
        var toggle = menu.Items.OfType<NativeMenuItem>( ).Single( item => item.Header is "Draw" || item.Header == $"Draw ({shortcut})" );

        toggle.Command!.Execute( null );
        host.Complete( );
        Assert.True( host.Panel.IsDrawing );
        Assert.Equal( $"Hide drawing ({shortcut})", toggle.Header );
        toggle.Command!.Execute( null );
        EditingTestHost.Pump( );
        Assert.False( host.Panel.IsDrawing );
        Assert.Equal( $"Draw ({shortcut})", toggle.Header );
    }

    private static void Invoke( NativeMenu menu, string label )
    {
        var item = menu.Items.OfType<NativeMenuItem>( ).Single( item => item.Header == label );
        item.Command!.Execute( null );
    }
}
