using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed partial class ChromeMenuTests
{
    [Theory]
    [InlineData( 1f, "1" )]
    [InlineData( 1.5f, "1.5" )]
    [InlineData( 2f, "2" )]
    [InlineData( 4f, "4" )]
    public void ExactZoomChoicesCanReduceTheMaximumZoom( float level, string token )
    {
        var s = Start( );
        while ( s.App.State.Viewport.Zoom < Viewport.MaxZoom )
        {
            s.Command( CommandNames.ZoomIn );
        }

        Open( s, Node( s, TestNodeNames.ZoomPill ).Bounds.Center );
        Assert.True( Visual( s, "chrome:zoom:" + token ).Enabled );
        Click( s, "chrome:zoom:" + token );
        Assert.Equal( level, s.App.State.Viewport.Zoom );
        Assert.True( Visual( s, "chrome:zoom:" + token ).Checked );
        Assert.Single( s.Effects.OfType<CaptureBackground>( ) );
    }

    [Theory]
    [InlineData( TestNodeNames.ZoomPill, 0.5f )]
    [InlineData( TestNodeNames.ZoomPill, 1f )]
    [InlineData( TestNodeNames.ZoomPill, 2f )]
    [InlineData( TestNodeNames.ToolbarPen, 0.5f )]
    [InlineData( TestNodeNames.ToolbarPen, 1f )]
    [InlineData( TestNodeNames.ToolbarPen, 2f )]
    [InlineData( TestNodeNames.Status, 1f )]
    [InlineData( TestNodeNames.Status, 2f )]
    [InlineData( "board-badge", 1f )]
    [InlineData( "board-badge", 2f )]
    [InlineData( "input-hud:0", 1f )]
    [InlineData( "input-hud:0", 2f )]
    public void MenusAnchorToTheirDrawnControlAtEveryToolbarScale( string owner, float scale )
    {
        var s = Scenario.Start( new( )
        {
            Toolbar = new( ) { Scale = scale },
            Overlay = new( ) { ControlsDodge = false, FloatingBadgeAlways = true },
            InputHud = new( ) { Enabled = true }
        }, size: new( 1600, 1200 ) ).Key( TestKeys.LowerA );

        var anchor = Node( s, owner ).Bounds;
        Open( s, anchor.Center );
        var panel = Node( s, "toolbar-popup:panel" ).Bounds;
        var free = s.App.Widgets.FreeArea;
        Assert.Equal( Math.Clamp( anchor.Left, free.Left, free.Right - panel.Width ), panel.Left, 3 );
        Assert.Equal( Math.Clamp( anchor.Bottom + 8 * scale, free.Top, free.Bottom - panel.Height ), panel.Top, 3 );
        Assert.InRange( panel.Left, free.Left, free.Right );
        Assert.InRange( panel.Bottom, free.Top, free.Bottom );
        Assert.Empty( s.Scene.Shapes );
    }

    [Fact]
    public void ToolbarBackgroundClaimsOnlyTheSecondaryButton( )
    {
        var s = Start( );
        var grip = Node( s, "toolbar:grip-island:panel" ).Bounds;
        var tools = Node( s, "toolbar:tools:panel" ).Bounds;
        var gap = new Point2( (grip.Right + tools.Left) / 2, grip.Center.Y );
        Open( s, gap );
        Assert.Equal( "TOOLBAR", Visual( s, "title" ).Label );
        s.Key( TestKeys.Escape );
        s.Press( gap.X, gap.Y ).Move( gap.X, gap.Y + 40 ).Release( );
        Assert.Single( s.Scene.Shapes );
    }

    [Fact]
    public void OnlyWhileZoomedStillShowsAUserFreezeWhenTheFrozenChipIsDisabled( )
    {
        var s = Scenario.Start( new( )
        {
            Overlay = new( ) { ZoomPillOnlyWhenZoomed = true, ShowFrozenBadge = false, ShowStatusBar = false }
        } ).Command( CommandNames.ToggleFreeze );
        var capture = Assert.Single( s.Effects.OfType<CaptureBackground>( ) );
        var pixels = new AssetId( new string( 'c', 64 ) );
        s.Complete( capture, new FrozenCaptured( s.Scene.Id, new( pixels, true ), new byte[] { 1 } ) );
        s.Move( 300, 400 ).Advance( 9000 );
        Assert.Equal( 1, s.App.State.Viewport.Zoom );
        Assert.NotNull( Node( s, TestNodeNames.ZoomPill ) );
        s.Command( CommandNames.ToggleFreeze );
        Assert.DoesNotContain( s.App.Build( ), node => node.Key.Owner == TestNodeNames.ZoomPill );
    }

    [Fact]
    public void ToolbarSettingsAndHiddenDisplayUseTheExistingCompanionAndDisplay( )
    {
        var s = Start( );
        OpenToolbar( s );
        Click( s, "chrome:settings:chrome-toolbar" );
        var effect = Assert.Single( s.Effects.OfType<LaunchConfigurator>( ) );
        Assert.Equal( new( "toolbar", "layout" ), effect.Field );

        var hidden = Start( );
        OpenToolbar( hidden );
        Click( hidden, "chrome:display:Hidden" );
        Assert.Equal( ToolbarDisplay.Hidden, hidden.App.State.Toolbar.Display );
        Assert.DoesNotContain( TestSurfaceNames.ToolbarPopup, hidden.Surfaces );
    }
}
