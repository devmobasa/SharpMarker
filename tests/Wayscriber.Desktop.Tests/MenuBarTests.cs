using System.Reflection;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Wayscriber.Config;
using Wayscriber.Domain;
using Wayscriber.Interaction;
using Wayscriber.Interaction.Input;
using Wayscriber.Interaction.Runtime.Host;
using Wayscriber.Services.Capture;
using Wayscriber.TestSupport;

namespace Wayscriber.Desktop.Tests;

public sealed class MenuBarTests
{
    [AvaloniaFact]
    public void MenuCanRecoverHiddenControlsWithoutLosingInkAndToggleFromPassThrough( )
    {
        var session = new PreviewSession( );
        using var panel = PanelTestFactory.Create( windowed: true, ( ) => { }, session );
        using var menuBar = new PreviewMenu( Application.Current!, panel, session );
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
    public async Task MenuStartsWithAMutedCaptionAndOmitsShortcutHints( )
    {
        using var host = new ShortcutBindingHost( );
        await host.InitializeAsync( );
        Assert.Equal( PreviewShortcut.Default, host.Panel.Shortcuts.RegisteredShortcut( PreviewShortcutAction.Toggle ) );
        using var menuBar = new PreviewMenu( Application.Current!, host.Panel, host.Session );
        var menu = menuBar.CreateMenu( );
        var header = Assert.IsType<NativeMenuItem>( menu.Items[0] );
        var toggle = menu.Items.OfType<NativeMenuItem>( ).Single( item => item.Header == "Draw" );

        Assert.Equal( "Hidden", header.Header );
        Assert.False( header.IsEnabled );

        toggle.Command!.Execute( null );
        host.Complete( );
        Assert.True( host.Panel.IsDrawing );
        Assert.Equal( "Hide drawing", toggle.Header );
        toggle.Command!.Execute( null );
        EditingTestHost.Pump( );
        Assert.False( host.Panel.IsDrawing );
        Assert.Equal( "Draw", toggle.Header );
    }

    [AvaloniaFact]
    public async Task HideInkImmediatelyClearsTheBoardNameFromTheMenuAndTooltip( )
    {
        using var host = new ShortcutBindingHost( );
        // Windows loads the profile here, and a new profile would open the tour on its practice board.
        Assert.True( new OnboardingStore( AppPaths.ForProfile( host.DirectoryRoot ).Onboarding ).Save( OnboardingDocument.Seen ).Success );

        await host.InitializeAsync( );
        var application = Application.Current!;
        using var menuBar = new PreviewMenu( application, host.Panel, host.Session );
        var menu = menuBar.CreateMenu( );
        var header = Assert.IsType<NativeMenuItem>( menu.Items[0] );
        var icon = Assert.Single( Assert.IsType<TrayIcons>( TrayIcon.GetIcons( application ) ) );
        Invoke( menu, "Draw" );
        host.Complete( );
        host.Time.Advance( 1000 );
        host.Session.Execute( CommandNames.SwitchBoard, BoardId.Whiteboard );

        Assert.Contains( "Whiteboard", header.Header, StringComparison.Ordinal );
        Assert.Equal( header.Header, icon.ToolTipText );

        Invoke( menu, "Hide ink" );

        Assert.False( host.Panel.IsInkVisible );
        Assert.Equal( "Hidden", header.Header );
        Assert.Equal( header.Header, icon.ToolTipText );

        host.Session.Apply( host.Session.Controller.ApplyInterfaceLanguage( UiText.SimplifiedChinese ) );

        Assert.Equal( "隐藏", header.Header );
        Assert.Equal( header.Header, icon.ToolTipText );
    }

    [AvaloniaTheory]
    [InlineData( true )]
    [InlineData( false )]
    public async Task LongBoardAndPageNamesUseTheSameCaptionInTheMenuAndTooltip( bool windowsTooltip )
    {
        using var host = new ShortcutBindingHost( );
        await host.InitializeAsync( );
        var board = $"Sprint_1{new string( 'B', 56 )}";
        var pagePrefix = $"Draft__2{new string( 'P', 25 )}";
        var page = $"{pagePrefix}🌿{new string( 'P', 29 )}";
        var session = host.Session.Snapshot;
        var renamed = BoardEdits.Rename( session, session.Document.ActiveBoard.Id, board ).Value;
        host.Session.Restore( DocumentEdits.Rename( renamed, renamed.Document.Active.Id, page ).Value );

        var application = Application.Current!;
        using var menuBar = new PreviewMenu( application, host.Panel, host.Session, windowsTooltip );
        var menu = menuBar.CreateMenu( );
        var header = Assert.IsType<NativeMenuItem>( menu.Items[0] );
        var icon = Assert.Single( Assert.IsType<TrayIcons>( TrayIcon.GetIcons( application ) ) );

        Invoke( menu, "Pass through" );
        host.Complete( );
        host.Time.Advance( 1000 );
        host.Session.Apply( Outcome.Ignored );

        var expectedPage = windowsTooltip ? $"{pagePrefix}…" : page;
        var expected = $"Passthrough · {board} · Page 1/1 · {expectedPage}";
        Assert.Equal( expected, icon.ToolTipText );
        Assert.Equal( expected, windowsTooltip ? RenderedWindowsHeader( header ) : header.Header );
    }

    private static string RenderedWindowsHeader( NativeMenuItem header )
    {
        // Fluent's menu header presenter enables access-key processing.
        var presenter = new ContentPresenter { Content = header.Header, RecognizesAccessKey = true, Padding = new( 12 ) };
        var window = new Window { Content = presenter, SizeToContent = SizeToContent.WidthAndHeight, Background = Brushes.White };
        try
        {
            window.Show( );
            window.UpdateLayout( );
            var caption = Assert.IsType<AccessText>( presenter.Child );
            CaptureWindowsHeader( window );

            return string.Concat( caption.TextLayout.TextLines
                .SelectMany( line => line.TextRuns )
                .Select( run => run.Text.ToString( ) ) );
        }
        finally
        {
            window.Close( );
        }
    }

    private static void CaptureWindowsHeader( Window window )
    {
        if ( Environment.GetEnvironmentVariable( "WAYSCRIBER_SCREENSHOT_OUTPUT" ) is not { Length: > 0 } folder )
        {
            return;
        }

        AvaloniaHeadlessPlatform.ForceRenderTimerTick( 3 );
        using var frame = window.CaptureRenderedFrame( );
        Assert.NotNull( frame );
        frame.Save( Path.Combine( folder, "windows-tray-status-1x.png" ), PngBitmapEncoderOptions.Default );
    }

    [AvaloniaFact]
    public async Task MenuExposesSettingsAcrossDesktopPlatforms( )
    {
        using var session = new PreviewSession( );
        using var panel = PanelTestFactory.Create( windowed: true, ( ) => { }, session );
        using var closing = PanelTestFactory.Closing( panel );
        var requested = false;
        session.CompanionRequested = ( request, _ ) =>
        {
            requested = request is LaunchConfigurator;

            return Task.FromResult<OperationCompletion>( OperationCompletion<OperationMessage>.Noted( WorkerNoticeId.SettingsClosed ) );
        };

        using var menuBar = new PreviewMenu( Application.Current!, panel, session );
        var menu = menuBar.CreateMenu( );

        Invoke( menu, "Settings…" );
        await session.CompanionWork;

        Assert.True( requested );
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
        using var session = new PreviewSession( new PreviewSessionServices { Recents = history } );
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

        using var session = new PreviewSession( new PreviewSessionServices { Recents = history } );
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

    [AvaloniaFact]
    public void ApplyMarksIsApplyingOnlyDuringApplyAndLeavesOtherDrawingChangesOutside( )
    {
        using var session = new PreviewSession( );
        var seenApplying = new List<bool>( );
        session.DrawingChanged += ( ) => seenApplying.Add( session.IsApplying );

        session.Execute( CommandNames.EnterPenMode );
        session.Handle( new PointerButton( session.Now, new( 10, 10 ), MouseButton.Left, true, Modifiers.None ) );
        session.Handle( new PointerMoved( session.Now, new( 40, 40 ), PointerButtons.Left, Modifiers.None ) );
        session.Handle( new PointerButton( session.Now, new( 40, 40 ), MouseButton.Left, false, Modifiers.None ) );

        Assert.NotEmpty( seenApplying );
        Assert.All( seenApplying, Assert.True );

        seenApplying.Clear( );
        session.MarkSaved( session.Snapshot );
        Assert.Equal( [false], seenApplying );

        seenApplying.Clear( );
        session.Restore( session.Snapshot );
        Assert.NotEmpty( seenApplying );
        Assert.False( seenApplying[^1] );

        seenApplying.Clear( );
        session.ApplyPreferences( session.Preferences );
        Assert.NotEmpty( seenApplying );
        Assert.False( seenApplying[^1] );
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
