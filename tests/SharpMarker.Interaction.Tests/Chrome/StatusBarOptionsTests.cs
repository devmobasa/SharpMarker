using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;
using TokenNames = SharpMarker.Interaction.Names.TokenNames;

namespace SharpMarker.Interaction.Tests;

public sealed class StatusBarOptionsTests
{
    [Theory]
    [InlineData( StatusBarItem.Board, StatusAction.Background )]
    [InlineData( StatusBarItem.Page, StatusAction.Scenes )]
    [InlineData( StatusBarItem.Color, StatusAction.Color )]
    [InlineData( StatusBarItem.Tool, StatusAction.Tools )]
    [InlineData( StatusBarItem.Size, StatusAction.Style )]
    [InlineData( StatusBarItem.Help, StatusAction.Help )]
    [InlineData( StatusBarItem.ContextIndicators, StatusAction.ClickHighlights )]
    [InlineData( StatusBarItem.ToolbarHint, StatusAction.Toolbar )]
    public void AnItemToggleRemovesOnlyItsSegmentsAndSurvivesAnUnrelatedReload( StatusBarItem item, StatusAction action )
    {
        var s = Scenario.Start( size: new( 1920, 1080 ) )
            .Command( CommandNames.ToggleWhiteboard )
            .Command( CommandNames.NewScene )
            .Command( CommandNames.EnterPenMode )
            .Command( CommandNames.ToggleClickHighlights )
            .Command( CommandNames.ToggleToolbar );
        var before = Line( s ).Segments;
        Assert.Contains( before, segment => segment.Action == action );
        var option = StatusBarNames.Items.Single( option => option.Item == item );
        var saved = s
            .Effects.OfType<SaveOverlayPreferences>( )
            .Count( );
        s.Effects.AddRange( s.App.Widgets.ToolbarPreference( StatusBarNames.ItemPrefix + option.Id ).Effects );
        Assert.DoesNotContain( Line( s ).Segments, segment => segment.Action == action );
        var other = before.First( segment => segment.Action is not StatusAction.None && segment.Action != action );
        Assert.Contains( other, Line( s ).Segments );
        Assert.Equal( saved + 1, s
            .Effects.OfType<SaveOverlayPreferences>( )
            .Count( ) );

        s.App.ApplyConfiguration( s.App.State.Config with { Drawing = s.App.State.Config.Drawing with { FontSize = 32 } } );
        Assert.DoesNotContain( Line( s ).Segments, segment => segment.Action == action );
    }

    [Theory]
    [InlineData( BadgePosition.TopLeft )]
    [InlineData( BadgePosition.TopRight )]
    [InlineData( BadgePosition.BottomLeft )]
    [InlineData( BadgePosition.BottomRight )]
    public void EachCornerKeepsThePillOnScreenAndClearOfZoomTheBadgeAndInputHud( BadgePosition position )
    {
        var config = new AppConfig
        {
            Toolbar = new( ) { Enabled = false, Visible = false },
            Overlay = new( ) { StatusBarPosition = position, FloatingBadgeAlways = true, FloatingBadgePosition = position },
            InputHud = new( )
            {
                Enabled = true,
                Position = position is BadgePosition.TopLeft or BadgePosition.TopRight
                ? InputHudPosition.TopCenter : InputHudPosition.BottomCenter
            }
        };
        var s = Scenario.Start( config, size: new( 800, 600 ) ).Command( CommandNames.ToggleWhiteboard ).Key( TestKeys.LowerA );
        var status = Node( s, TestNodeNames.Status ).Bounds;
        Assert.InRange( status.Left, 8, 792 );
        Assert.InRange( status.Right, status.Left, 792 );
        var bottom = position == BadgePosition.BottomRight ? Node( s, TestNodeNames.ZoomPill ).Bounds.Top - 8 : 592;
        Assert.Equal( position is BadgePosition.TopLeft or BadgePosition.TopRight ? 8 : bottom - status.Height, status.Top );
        var neighbors = s.App.Build( ).Where( node => node.Key.Owner is TestNodeNames.ZoomPill or "board-badge" ||
            node.Key.Owner.StartsWith( "input-hud:", StringComparison.Ordinal ) );

        Assert.NotEmpty( neighbors );
        Assert.All( neighbors, node => Assert.Null( status.Intersect( node.Bounds.Translate( node.Offset ) ) ) );
        var tool = Line( s ).Parts.Single( part => part.Segment.Action == StatusAction.Tools ).Hit.Center;
        s.Press( tool.X, tool.Y ).Release( );
        Assert.Contains( TestSurfaceNames.RadialMenu, s.Surfaces );
    }

    [Fact]
    public void ADisplayOnlyBarHasNoHoverTooltipOrClickOwnership( )
    {
        var config = new AppConfig { Overlay = new( ) { StatusBarInteractive = false, ControlsDodge = false } };
        var s = Scenario.Start( config ).Command( CommandNames.EnterPenMode );
        var at = Line( s ).Parts.Single( part => part.Segment.Action == StatusAction.Tools ).Hit.Center;
        s.Move( at.X, at.Y ).Advance( 500 );
        Assert.Null( Line( s ).Hovered );
        Assert.DoesNotContain( s.App.Build( ), node => node.Key.Owner == "status:tooltip" );
        s.Press( at.X, at.Y ).Move( at.X + 30, at.Y ).Release( );
        Assert.Single( s.App.State.Scene.Shapes );
        Assert.DoesNotContain( TestSurfaceNames.RadialMenu, s.Surfaces );
        var right = Scenario.Start( config );
        var center = Node( right, TestNodeNames.Status ).Bounds.Center;
        right.Press( center.X, center.Y, button: MouseButton.Right ).Release( button: MouseButton.Right );
        Assert.Contains( TestSurfaceNames.ToolbarPopup, right.Surfaces );
    }

    [Fact]
    public void RightClickOffersTheSameRememberedTogglesAsMoreSettings( )
    {
        var s = Scenario.Start( size: new( 1280, 900 ) );
        var at = Node( s, TestNodeNames.Status ).Bounds.Center;
        s.Press( at.X, at.Y, button: MouseButton.Right ).Release( button: MouseButton.Right );
        Assert.Contains( TestSurfaceNames.ToolbarPopup, s.Surfaces );
        Assert.DoesNotContain( TestSurfaceNames.Menu, s.Surfaces );
        Click( s, "toolbar-popup:showStatusColor" );
        Assert.False( s.App.State.StatusBarOptions.ShowStatusColor );
        Assert.DoesNotContain( Line( s ).Segments, segment => segment.IsDot );
        Assert.Single( s.Effects.OfType<SaveOverlayPreferences>( ) );
        s.Key( TestKeys.Escape );

        s.App.Widgets.OpenToolbarMenu( TokenNames.Settings, new( 300, 100, 350, 130 ) );
        Click( s, "toolbar-popup:status-bar" );
        Assert.Contains( s.App.Build( ), node => node.Key.Owner == "toolbar-popup:showStatusColor" &&
            node.Payload is WidgetVisual { Checked: false } );
        Click( s, "toolbar-popup:showStatusColor" );
        Assert.True( s.App.State.StatusBarOptions.ShowStatusColor );
        Assert.Contains( Line( s ).Segments, segment => segment.IsDot );
    }

    [Fact]
    public void TheAboutSegmentNamesTheRunningBuildAndOpensAbout( )
    {
        var s = Scenario.Start( new( ) { Overlay = new( ) { ShowStatusAbout = true } }, size: new( 1600, 900 ) );
        s.App.ConfigureProductVersion( "0.7.0+1234" );
        var about = Line( s ).Parts.Single( part => part.Segment.Action == StatusAction.About );
        Assert.Equal( "Wayscriber 0.7.0+1234", about.Segment.Label );
        s.Press( about.Hit.Center.X, about.Hit.Center.Y ).Release( );
        Assert.Contains( s.Effects, effect => effect is LaunchAbout );
    }

    private static void Click( Scenario s, string owner )
    {
        var center = Node( s, owner ).Bounds.Center;
        s.Press( center.X, center.Y ).Release( );
    }

    private static DisplayNode Node( Scenario s, string owner ) => s.App.Build( ).Single( node => node.Key.Owner == owner );

    private static StatusVisual Line( Scenario s ) => Assert.IsType<StatusVisual>( Node( s, TestNodeNames.Status ).Payload );
}
