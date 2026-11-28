using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>Production pointer routing and popup actions, including dismissal and the canvas below each kind of chrome.</summary>
public sealed partial class ChromeMenuTests
{
    [Theory]
    [InlineData( TestNodeNames.ZoomPill, "chrome:hide-zoom", "Zoom pill" )]
    [InlineData( TestNodeNames.Status, "chrome:hide-status", "Status bar" )]
    [InlineData( "board-badge", "chrome:hide-badge", "Board badge" )]
    [InlineData( "input-hud:0", "chrome:hide-hud", "Input HUD" )]
    public void EachChromeOpensItsOwnMenuClosesWithoutDrawingAndHidesWithARestoreNotice( string owner, string hide, string title )
    {
        var s = Start( );
        var bounds = Node( s, owner ).Bounds;
        Open( s, bounds.Center );
        Assert.Contains( TestSurfaceNames.ToolbarPopup, s.Surfaces );
        Assert.Equal( title.ToUpperInvariant( ), Visual( s, "title" ).Label );
        Assert.DoesNotContain( TestSurfaceNames.Menu, s.Surfaces );
        Assert.DoesNotContain( TestSurfaceNames.RadialMenu, s.Surfaces );
        Assert.Empty( s.Scene.Shapes );

        s.Key( TestKeys.Escape );
        Assert.DoesNotContain( TestSurfaceNames.ToolbarPopup, s.Surfaces );
        Open( s, Node( s, owner ).Bounds.Center );
        s.Press( 0, 450 ).Release( );
        Assert.DoesNotContain( TestSurfaceNames.ToolbarPopup, s.Surfaces );
        Assert.Empty( s.Scene.Shapes );
        Open( s, Node( s, owner ).Bounds.Center );
        Click( s, hide );
        Assert.DoesNotContain( TestSurfaceNames.ToolbarPopup, s.Surfaces );
        Assert.Contains( "command palette", ResultButtonTests.Message( s ), StringComparison.Ordinal );
        Assert.Contains( s.Effects, effect => effect is SaveOverlayPreferences );
        if ( owner == TestNodeNames.Status )
        {
            Assert.False( s.App.State.StatusVisible );
        }
        else
        {
            Assert.DoesNotContain( s.App.Build( ), node => node.Key.Owner == owner );
        }

        ResultButtonTests.Click( s, "Show again" );
        s.Key( TestKeys.LowerA );
        Assert.Contains( s.App.Build( ), node => node.Key.Owner == owner );
    }

    [Theory]
    [InlineData( TestNodeNames.ZoomPill, "chrome:settings:chrome-zoom", ConfiguratorSections.Overlay, "showZoomPill" )]
    [InlineData( TestNodeNames.Status, "chrome:settings:status-bar", ConfiguratorSections.Overlay, "showStatusBar" )]
    [InlineData( "board-badge", "chrome:settings:chrome-badge", ConfiguratorSections.Overlay, "showFloatingBadge" )]
    [InlineData( "input-hud:0", "app.open-input-hud-settings", "inputHud", "enabled" )]
    public void SettingsLinksUseTheExistingFieldTarget( string owner, string action, string section, string key )
    {
        var s = Start( );
        Open( s, Node( s, owner ).Bounds.Center );
        Click( s, action );
        var launched = Assert.Single( s.Effects.OfType<LaunchConfigurator>( ) );
        Assert.Equal( section, launched.Field?.Section );
        Assert.Equal( key, launched.Field?.Key );
        Assert.DoesNotContain( TestSurfaceNames.ToolbarPopup, s.Surfaces );
    }

    [Theory]
    [InlineData( 1f, "1" )]
    [InlineData( 1.5f, "1.5" )]
    [InlineData( 2f, "2" )]
    [InlineData( 4f, "4" )]
    public void ExactZoomsUseTheViewportFreezePathAndTickTheChosenLevel( float level, string token )
    {
        var s = Start( );
        Open( s, Node( s, TestNodeNames.ZoomPill ).Bounds.Center );
        if ( level == 1 )
        {
            Click( s, "chrome:zoom:2" );
        }

        Click( s, "chrome:zoom:" + token );
        Assert.Equal( level, s.App.State.Viewport.Zoom );
        Assert.True( Visual( s, "chrome:zoom:" + token ).Checked );
        Assert.Single( s.Effects.OfType<CaptureBackground>( ) );
        Assert.Empty( s.Scene.Shapes );
    }

    [Theory]
    [InlineData( BadgePosition.TopLeft )]
    [InlineData( BadgePosition.TopRight )]
    [InlineData( BadgePosition.BottomLeft )]
    [InlineData( BadgePosition.BottomRight )]
    public void BothCornerMenusTickAndApplyEachPosition( BadgePosition position )
    {
        var s = Start( );
        Open( s, Node( s, TestNodeNames.ZoomPill ).Bounds.Center );
        Click( s, "chrome:zoom-position:" + position );
        Assert.Equal( position, s.App.State.StatusBarOptions.ZoomPillPosition );
        Assert.True( Visual( s, "chrome:zoom-position:" + position ).Checked );
        s.Key( TestKeys.Escape );
        Open( s, Node( s, "board-badge" ).Bounds.Center );
        Click( s, "chrome:badge-position:" + position );
        Assert.Equal( position, s.App.State.Config.Overlay.FloatingBadgePosition );
        Assert.True( Visual( s, "chrome:badge-position:" + position ).Checked );
        Assert.Single( s.Effects.OfType<SaveConfiguration>( ) );
    }

    [Theory]
    [InlineData( InputHudPosition.TopLeft )]
    [InlineData( InputHudPosition.TopCenter )]
    [InlineData( InputHudPosition.TopRight )]
    [InlineData( InputHudPosition.BottomLeft )]
    [InlineData( InputHudPosition.BottomCenter )]
    [InlineData( InputHudPosition.BottomRight )]
    public void HudMenuAppliesAndTicksItsExistingPositions( InputHudPosition position )
    {
        var s = Start( );
        Open( s, Node( s, "input-hud:0" ).Bounds.Center );
        Click( s, "hud-place:" + position );
        Assert.Equal( position, s.App.Widgets.InputHudPosition );
        Assert.True( Visual( s, "hud-place:" + position ).Checked );
    }

    [Fact]
    public void OnlyWhileZoomedHidesAtLive100PercentAndSurvivesReload( )
    {
        var s = Start( );
        Open( s, Node( s, TestNodeNames.ZoomPill ).Bounds.Center );
        Click( s, "chrome:only-zoomed" );
        Assert.True( Visual( s, "chrome:only-zoomed" ).Checked );
        s.Key( TestKeys.Escape );
        Assert.DoesNotContain( s.App.Build( ), node => node.Key.Owner == TestNodeNames.ZoomPill );
        Assert.Empty( s.Effects.OfType<CaptureBackground>( ) );
        s.App.ApplyConfiguration( s.App.State.Config with { Drawing = new( ) { FontSize = 24 } } );
        Assert.True( s.App.State.StatusBarOptions.ZoomPillOnlyWhenZoomed );
        s.Command( CommandNames.ZoomIn );
        Assert.NotNull( Node( s, TestNodeNames.ZoomPill ) );
        s.Command( CommandNames.ResetZoom );
        Assert.DoesNotContain( s.App.Build( ), node => node.Key.Owner == TestNodeNames.ZoomPill );
        var preferences = s.Effects.OfType<SaveOverlayPreferences>( ).Last( ).Preferences;
        var restarted = Scenario.Start( s.App.State.Config );
        restarted.App.ConfigureOverlayPreferences( preferences );
        Assert.DoesNotContain( restarted.App.Build( ), node => node.Key.Owner == TestNodeNames.ZoomPill );
    }

    [Theory]
    [InlineData( CommandNames.TogglePresenterMode, TestNodeNames.ZoomPill )]
    [InlineData( CommandNames.ToggleFocusMode, TestNodeNames.ZoomPill )]
    [InlineData( CommandNames.TogglePresenterMode, TestNodeNames.ToolbarGrip )]
    [InlineData( CommandNames.ToggleFocusMode, TestNodeNames.ToolbarGrip )]
    public void HiddenChromeCannotOpenMenusInAChromeMode( string mode, string owner )
    {
        var s = Start( );
        var at = Node( s, owner ).Bounds.Center;
        s.Command( mode );
        Open( s, at );
        Assert.DoesNotContain( TestSurfaceNames.ToolbarPopup, s.Surfaces );
    }

    [Fact]
    public void AModalSurfaceKeepsRightClicksFromTheChromeBeneathIt( )
    {
        var s = Start( );
        var at = Node( s, TestNodeNames.ZoomPill ).Bounds.Center;
        s.Command( CommandNames.OpenCommandPalette );
        Open( s, at );
        Assert.DoesNotContain( TestSurfaceNames.ToolbarPopup, s.Surfaces );
        Assert.Empty( s.Scene.Shapes );
    }

    private static Scenario Start( )
    {
        var config = new AppConfig
        {
            Overlay = new( ) { FloatingBadgeAlways = true, ControlsDodge = false },
            InputHud = new( ) { Enabled = true },
            Ui = new( ) { ReducedMotion = ReducedMotion.On }
        };

        return Scenario
            .Start( config, size: new( 1200, 900 ) )
            .Command( CommandNames.EnterPenMode )
            .Key( TestKeys.LowerA );
    }

    private static void Open( Scenario s, Point2 at ) => s.Press( at.X, at.Y, button: MouseButton.Right ).Release( button: MouseButton.Right );

    private static void Click( Scenario s, string id )
    {
        var at = Node( s, "toolbar-popup:" + id ).Bounds.Center;
        s.Press( at.X, at.Y ).Release( );
    }

    private static DisplayNode Node( Scenario s, string owner ) => s.App.Build( ).Single( node => node.Key.Owner == owner );

    private static WidgetVisual Visual( Scenario s, string id ) => Assert.IsType<WidgetVisual>( Node( s, "toolbar-popup:" + id ).Payload );
}
