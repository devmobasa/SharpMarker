using System.Reflection;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Runtime.Host;
using SharpMarker.TestSupport;

namespace SharpMarker.DesktopPreview.Tests;

public sealed class MenuBarTests
{
    [AvaloniaFact]
    public async Task TheTrayArmsItsClockOnlyUntilRecordingEnds( )
    {
        var clock = new ManualTimeProvider( );
        using var files = new PreviewTemporaryDirectory( );
        using var session = ScreenRecordingLifetimeTests.Session( files, new RecordingTestBackend( ), clock );
        using var panel = PanelTestFactory.Create( windowed: true, ( ) => { }, session );
        session.RecordingDisplayRequested = ( _, _ ) => Task.FromResult<PreviewCaptureTarget?>( ScreenCaptureTests.PreviewTarget );
        using var menu = new PreviewMenu( Application.Current!, panel, session );
        var field = typeof( PreviewMenu ).GetField( "_refresh", BindingFlags.Instance | BindingFlags.NonPublic );
        var timer = Assert.IsType<DispatcherTimer>( field?.GetValue( menu ) );
        var statusField = typeof( PreviewMenu ).GetField( "_status", BindingFlags.Instance | BindingFlags.NonPublic );
        var status = Assert.IsType<TrayStatus>( statusField?.GetValue( menu ) );
        var header = Assert.IsType<NativeMenuItem>( menu.CreateMenu( ).Items[0] );

        Assert.False( timer.IsEnabled );

        clock.Advance( TimeSpan.FromSeconds( 2 ) );
        ScreenRecordingLifetimeTests.Begin( session );
        await session.RecordingWork;
        clock.Advance( TimeSpan.FromSeconds( 2 ) );
        session.Apply( Outcome.Ignored );

        Assert.Equal( "Recording 00:02", header.Header );
        Assert.True( timer.IsEnabled );

        var deadline = Assert.IsType<long>( status.RefreshAt );
        clock.OnStamp = ( ) => clock.Advance( TimeSpan.FromMilliseconds( 1 ) );
        for ( var offset = 0; offset < 4; offset++ )
        {
            session.Handle( new PointerMoved( clock.Timestamp, new( 300 + offset, 200 ), PointerButtons.None, Modifiers.None ) );

            Assert.Equal( deadline, status.RefreshAt );
        }

        clock.OnStamp = null;
        session.Execute( CommandNames.RecordScreen );
        await session.RecordingWork;
        clock.Advance( TimeSpan.FromSeconds( 2 ) );
        session.Apply( Outcome.Ignored );

        Assert.Equal( RecordingPhase.Idle, session.Controller.State.Recording );
        Assert.StartsWith( "Hidden", header.Header );
        Assert.False( timer.IsEnabled );
        await session.ShutdownRecordingAsync( );
    }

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

    private static void Invoke( NativeMenu menu, string label )
    {
        var item = menu.Items.OfType<NativeMenuItem>( ).Single( item => item.Header == label );
        item.Command!.Execute( null );
    }
}
