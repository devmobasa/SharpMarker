using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using SharpMarker.Config;
using SharpMarker.Services.Capture;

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

    [AvaloniaFact]
    public async Task RecentScreenshotsLoadAndUpdateWithoutANativeMenuOpenEvent( )
    {
        using var files = new PreviewTemporaryDirectory( );
        var history = new CaptureRecents( AppPaths.ForProfile( files.Root ) );
        var first = files.File( "first.png" );
        var second = files.File( "second.png" );
        File.WriteAllBytes( first, [1] );
        File.WriteAllBytes( second, [2] );
        var now = DateTimeOffset.UnixEpoch;
        history.Record( new( now, first, false ) );
        using var session = new PreviewSession( recents: history );
        using var panel = PanelTestFactory.Create( windowed: true, ( ) => { }, session, settingsPath: files.File( "settings.json" ) );

        using var menuBar = new PreviewMenu( Application.Current!, panel, session );
        var menu = menuBar.CreateMenu( );
        var text = session.Controller.UiText.Capture;
        var recent = menu.Items.OfType<NativeMenuItem>( ).Single( item => item.Header == text.RecentScreenshots );
        await WaitForItemAsync( recent, text.RecentScreenshotLabel( "first.png", now ) );
        await Task.Run( ( ) => history.Record( new( now.AddMinutes( 1 ), second, false ) ) );
        await WaitForItemAsync( recent, text.RecentScreenshotLabel( "second.png", now.AddMinutes( 1 ) ) );

        Assert.True( recent.IsEnabled );
        Assert.Collection( recent.Menu!.Items,
            item => Assert.Equal( text.RecentScreenshotLabel( "second.png", now.AddMinutes( 1 ) ), Assert.IsType<NativeMenuItem>( item ).Header ),
            item => Assert.Equal( text.RecentScreenshotLabel( "first.png", now ), Assert.IsType<NativeMenuItem>( item ).Header ) );
    }

    [AvaloniaTheory]
    [InlineData( null )]
    [InlineData( "Copy" )]
    [InlineData( "Show in folder" )]
    public async Task ATrayPopupOrStaleActionFillsSlotsWithOlderScreenshots( string? action )
    {
        const int newest = CaptureRecents.MenuLimit;
        using var files = new PreviewTemporaryDirectory( );
        var history = new CaptureRecents( AppPaths.ForProfile( files.Root ) );
        var now = DateTimeOffset.UnixEpoch;
        for ( var index = 0; index <= newest; index++ )
        {
            var path = files.File( $"capture-{index}.png" );
            File.WriteAllBytes( path, [1] );
            history.Record( new( now.AddMinutes( index ), path, false ) );
        }

        using var session = new PreviewSession( recents: history );
        using var panel = PanelTestFactory.Create( windowed: true, ( ) => { }, session, settingsPath: files.File( "settings.json" ) );
        var app = Application.Current!;
        using var menuBar = new PreviewMenu( app, panel, session );
        var menu = Assert.Single( TrayIcon.GetIcons( app )! ).Menu!;
        var text = session.Controller.UiText.Capture;
        var recent = menu.Items.OfType<NativeMenuItem>( ).Single( item => item.Header == text.RecentScreenshots );
        await WaitForItemAsync( recent, text.RecentScreenshotLabel( $"capture-{newest}.png", now.AddMinutes( newest ) ) );
        Assert.Equal( CaptureRecents.MenuLimit, recent.Menu!.Items.Count );

        for ( var index = 1; index <= newest; index++ )
        {
            File.Delete( files.File( $"capture-{index}.png" ) );
        }

        if ( action is null )
        {
            var popup = new Window { Content = new MenuFlyoutPresenter { ItemsSource = menu.Items } };
            popup.RaiseEvent( new RoutedEventArgs( Window.WindowOpenedEvent ) );
        }
        else
        {
            var stale = Assert.IsType<NativeMenuItem>( recent.Menu.Items[0] );
            Invoke( stale.Menu!, action );
        }

        var oldest = text.RecentScreenshotLabel( "capture-0.png", now );
        await WaitForItemAsync( recent, oldest );

        Assert.Equal( oldest, Assert.IsType<NativeMenuItem>( Assert.Single( recent.Menu.Items ) ).Header );
    }

    private static async Task WaitForItemAsync( NativeMenuItem parent, string label )
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource( TestContext.Current.CancellationToken );
        timeout.CancelAfter( TimeSpan.FromSeconds( 5 ) );
        while ( !parent.Menu!.Items.OfType<NativeMenuItem>( ).Any( item => item.Header == label ) )
        {
            await Task.Delay( 10, timeout.Token );
        }
    }
}
