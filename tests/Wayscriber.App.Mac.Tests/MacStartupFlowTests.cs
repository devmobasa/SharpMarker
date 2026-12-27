using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Headless.XUnit;

namespace Wayscriber.App.Mac.Tests;

public sealed class MacStartupFlowTests
{
    [Fact]
    public void KnownOptionsIncludeBackgroundAndLaunchModesDecideInitialDrawing( )
    {
        Assert.True( Program.IsKnownOption( "--background" ) );
        Assert.True( Program.IsKnownOption( "--software" ) );
        Assert.True( Program.IsKnownOption( "--windowed" ) );
        Assert.False( Program.IsKnownOption( "--unknown" ) );

        Assert.True( PreviewApplication.ShouldOpenDrawingOnStartup( windowed: false, launchCheck: false, background: false,
            PermissionRelaunchOverlay.Hidden ) );
        Assert.True( PreviewApplication.ShouldOpenDrawingOnStartup( windowed: false, launchCheck: false, background: false,
            PermissionRelaunchOverlay.Drawing ) );
        Assert.False( PreviewApplication.ShouldOpenDrawingOnStartup( windowed: false, launchCheck: false, background: true,
            PermissionRelaunchOverlay.Hidden ) );
        Assert.False( PreviewApplication.ShouldOpenDrawingOnStartup( windowed: false, launchCheck: false, background: false,
            PermissionRelaunchOverlay.PassThrough ) );
        Assert.False( PreviewApplication.ShouldOpenDrawingOnStartup( windowed: false, launchCheck: true, background: false,
            PermissionRelaunchOverlay.Hidden ) );
        Assert.False( PreviewApplication.ShouldOpenDrawingOnStartup( windowed: true, launchCheck: false, background: false,
            PermissionRelaunchOverlay.Hidden ) );
    }

    [AvaloniaTheory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task HiddenOwnerOpensDrawingNormallyAndStaysQuietWithBackground( bool background )
    {
        Assert.SkipWhen( OperatingSystem.IsWindows( ), "Mac startup owner flow uses the macOS profile path." );

        using var directory = new PreviewTemporaryDirectory( );
        using var session = new PreviewSession( );
        using var panel = PanelTestFactory.Create( windowed: true, ( ) => { }, session, settingsPath: directory.File( "settings.json" ),
            windowedSample: false );
        using var closing = PanelTestFactory.Closing( panel );

        var openDrawing = PreviewApplication.ShouldOpenDrawingOnStartup( windowed: false, launchCheck: false, background,
            PermissionRelaunchOverlay.Hidden );
        await PreviewApplication.InitializeMacOwnerAsync( panel, PermissionRelaunchOverlay.Hidden, openDrawing, initializeShortcuts: false );
        EditingTestHost.Pump( );

        Assert.False( panel.IsVisible );
        Assert.Equal( !background, panel.IsDrawing );
        Assert.Equal( !background, panel.IsInkVisible );
        await panel.CloseRecoveryAsync( );
    }

    [AvaloniaFact]
    public async Task ReopenOpensDrawingWhenHiddenWithoutHijackingVisibleControls( )
    {
        Assert.SkipWhen( OperatingSystem.IsWindows( ), "Mac reopen handling uses the macOS profile path." );

        using var directory = new PreviewTemporaryDirectory( );
        using var session = new PreviewSession( );
        using var panel = PanelTestFactory.Create( windowed: true, ( ) => { }, session, settingsPath: directory.File( "settings.json" ),
            windowedSample: false );
        using var closing = PanelTestFactory.Closing( panel );
        await PreviewApplication.InitializeMacOwnerAsync( panel, PermissionRelaunchOverlay.Hidden, openDrawing: false, initializeShortcuts: false );
        EditingTestHost.Pump( );

        PreviewApplication.HandleReopen( panel, new ActivatedEventArgs( ActivationKind.Background ) );
        EditingTestHost.Pump( );
        Assert.False( panel.IsDrawing );

        PreviewApplication.HandleReopen( panel, new ActivatedEventArgs( ActivationKind.Reopen ) );
        EditingTestHost.Pump( );
        Assert.True( panel.IsDrawing );
        Assert.False( panel.IsVisible );

        panel.HideOverlay( );
        panel.ShowControls( );
        EditingTestHost.Pump( );

        PreviewApplication.HandleReopen( panel, new ActivatedEventArgs( ActivationKind.Reopen ) );
        EditingTestHost.Pump( );
        Assert.True( panel.IsVisible );
        Assert.False( panel.IsDrawing );

        await panel.CloseRecoveryAsync( );
    }

    [AvaloniaFact]
    public async Task ClipboardResolvesFromHiddenOwnerWithoutMainWindow( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        using var session = new PreviewSession( );
        using var panel = PanelTestFactory.Create( windowed: true, ( ) => { }, session, settingsPath: directory.File( "settings.json" ),
            windowedSample: false );
        using var closing = PanelTestFactory.Closing( panel );

        var clipboard = new PreviewClipboard( ( ) => PreviewApplication.ResolveClipboard( panel ) );
        await clipboard.WriteAsync( "wayscriber-hidden-owner", TestContext.Current.CancellationToken );
        var read = await clipboard.ReadAsync( TestContext.Current.CancellationToken );

        Assert.False( panel.IsVisible );
        Assert.Equal( "wayscriber-hidden-owner", read );
    }
}
