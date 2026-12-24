using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>Pan buttons are a non-drag route through the same board and viewport moves, without borrowing the keyboard arrows.</summary>
public sealed class ZoomPillPanTests
{
    [Theory]
    [InlineData( "left", 320, 0 )]
    [InlineData( "up", 0, 200 )]
    [InlineData( "down", 0, -200 )]
    [InlineData( "right", -320, 0 )]
    public void EachArrowMovesABoardByAQuarterOfTheVisibleSizeAndSavesOnRelease( string direction, float x, float y )
    {
        var s = Board( );
        var before = s.App.State.Viewport;
        Press( s, direction );
        Assert.Equal( before, s.App.State.Viewport );
        Assert.Empty( s.Session.PageOffsets );

        s.Advance( 50 );
        var midway = s.App.State.Viewport.Offset;
        Assert.NotEqual( before.Offset, midway );
        Assert.NotEqual( new Vector2( -x, -y ), midway );
        Assert.Empty( s.Session.PageOffsets );

        s
            .Move( 640, 400 )
            .Release( )
            .Advance( 50 );
        Assert.Equal( new Vector2( -x, -y ), s.App.State.Viewport.Offset );
        Assert.Equal( s.App.State.Viewport.Offset, s.Session.PageOffsets[s.Scene.Id] );
        Assert.Contains( s.App.Build( ), node => node.Payload is StatusVisual status && status.Text.Contains( "Moved", StringComparison.Ordinal ) );
        Assert.Empty( s.Scene.Shapes );

        var restored = Scenario.Start( session: s.Session, size: new( 1280, 800 ) );
        Assert.Equal( s.App.State.Viewport.Offset, restored.App.State.Viewport.Offset );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void ZoomedBoardMovesItsOffsetWhileDesktopMovesOnlyItsClampedPan( bool board )
    {
        var s = board ? Board( reduced: true ) : Start( reduced: true );
        if ( !board )
        {
            s.Command( CommandNames.ZoomIn );
            var capture = s.Effects
                .OfType<CaptureBackground>( )
                .Last( );
            var pixels = new FrozenBackground( new( new string( 'a', 64 ) ), true );
            s.Complete( capture, new FrozenCaptured( s.Scene.Id, pixels, new byte[] { 1 } ) );
        }
        else
        {
            s.Command( CommandNames.ZoomIn );
        }

        var before = s.App.State.Viewport;
        Press( s, "right" ).Release( );
        var after = s.App.State.Viewport;
        Assert.Equal( before.Zoom, after.Zoom );
        if ( board )
        {
            Assert.Equal( before.Pan, after.Pan );
            Assert.Equal( before.Offset.X + 320 / before.Zoom, after.Offset.X, 3 );
        }
        else
        {
            Assert.Equal( before.Offset, after.Offset );
            Assert.Equal( -(before.Zoom - 1) * 1280, after.Pan.X, 3 );
            Assert.False( Visual( s, "right" ).Enabled );
            Assert.Empty( s.Session.PageOffsets );
        }
    }

    [Fact]
    public void HoldRepeatsAt400ThenEvery100MillisecondsAndReleaseStopsIt( )
    {
        var s = Board( reduced: true );
        Press( s, "right" );
        Assert.Equal( 320, s.App.State.Viewport.Offset.X );
        s.Advance( 399 );
        Assert.Equal( 320, s.App.State.Viewport.Offset.X );
        s.Advance( 1 );
        Assert.Equal( 640, s.App.State.Viewport.Offset.X );
        s.Advance( 99 );
        Assert.Equal( 640, s.App.State.Viewport.Offset.X );
        s.Advance( 1 );
        Assert.Equal( 960, s.App.State.Viewport.Offset.X );
        Assert.Empty( s.Session.PageOffsets );

        s
            .Release( )
            .Advance( 1000 );
        Assert.Equal( 960, s.App.State.Viewport.Offset.X );
        Assert.Equal( new Vector2( 960, 0 ), s.Session.PageOffsets[s.Scene.Id] );
    }

    [Fact]
    public void ReducedMotionMovesAtOnceWithoutAnAnimationDeadline( )
    {
        var s = Board( reduced: true );
        Press( s, "down" ).Release( );
        Assert.Equal( new Vector2( 0, 200 ), s.App.State.Viewport.Offset );
        Assert.False( s.App.IsTransitioning );
    }

    [Fact]
    public void DesktopAt100PercentLockedViewsDisabledBoardsAndHiddenPillsHaveNoArrows( )
    {
        var s = Start( );
        NoArrows( s );
        s.Command( CommandNames.ToggleWhiteboard );
        Assert.Equal( 4, Arrows( s ).Count( ) );
        s
            .Command( CommandNames.ZoomIn )
            .Command( CommandNames.ToggleZoomLock );
        NoArrows( s );
        s
            .Command( CommandNames.ToggleZoomLock )
            .Command( CommandNames.ToggleZoomChip );
        NoArrows( s );

        var disabled = Scenario.Start( new AppConfig { Boards = new( ) { PanEnabled = false } }, size: new( 1280, 800 ) );
        TouchPill( disabled );
        disabled
            .Command( CommandNames.ToggleWhiteboard )
            .Command( CommandNames.ZoomIn );
        NoArrows( disabled );
    }

    [Fact]
    public void ABoardAtItsLimitDisablesOnlyTheBlockedDirectionAndNeverDraws( )
    {
        var board = Board( reduced: true );
        var session = board.Session with { PageOffsets = board.Session.PageOffsets.SetItem( board.Scene.Id, new( Viewport.MaxOffset, 0 ) ) };
        var s = Scenario.Start( session: session, size: new( 1280, 800 ) );
        TouchPill( s );
        Assert.False( Visual( s, "right" ).Enabled );
        Assert.True( Visual( s, "left" ).Enabled );
        Press( s, "right" )
            .Release( )
            .Advance( 1000 );
        Assert.Equal( Viewport.MaxOffset, s.App.State.Viewport.Offset.X );
        Assert.Empty( s.Scene.Shapes );
    }

    [Theory]
    [InlineData( "focus" )]
    [InlineData( "leave" )]
    [InlineData( "page" )]
    [InlineData( "reset" )]
    [InlineData( "lock" )]
    [InlineData( "hide" )]
    public void LosingOwnershipStopsTheSlideAndHeldRepeats( string action )
    {
        var s = Board( );
        if ( action == "lock" )
        {
            s.Command( CommandNames.ZoomIn );
        }

        var page = s.Scene.Id;
        Press( s, "right" ).Advance( 50 );
        switch ( action )
        {
            case "focus":
                s.Send( new FocusChanged( s.App.State.Clock.Timestamp, false, false, false ) );
                break;
            case "leave":
                s.Send( new PointerLeft( s.App.State.Clock.Timestamp ) );
                break;
            case "page":
                s.Command( CommandNames.NewScene );
                break;
            case "reset":
                s.Command( CommandNames.ResetCanvasPosition );
                break;
            case "lock":
                s.Command( CommandNames.ToggleZoomLock );
                break;
            case "hide":
                s.App.Suspend( );
                break;
        }

        var offset = s.App.State.Viewport.Offset;
        s.Advance( 1000 );
        Assert.Equal( offset, s.App.State.Viewport.Offset );
        Assert.Empty( s.Scene.Shapes );
        if ( action == "page" )
        {
            Assert.Equal( default, offset );
            Assert.Equal( new Vector2( 320, 0 ), s.Session.PageOffsets[page] );
        }
    }

    [Theory]
    [InlineData( false, "Scroll left" )]
    [InlineData( true, "向左滚动" )]
    public void ArrowsHaveLocalizedNamesAndHoverTooltips( bool chinese, string name )
    {
        var s = Board( chinese: chinese );
        Assert.Equal( name, Visual( s, "left" ).AccessibleName );
        var hit = Node( s, "left" ).Bounds.Center;
        s
            .Move( hit.X, hit.Y )
            .Advance( 250 );
        Assert.Contains( s.App.Build( ), node => node.Payload is WidgetVisual { Kind: WidgetKind.Tooltip } tip && tip.Label == name );
    }

    [Fact]
    public void OneFingerCanTapAndHoldTheButtonsWithGesturesEnabled( )
    {
        var d = new TouchViewDriver( config: new AppConfig { Ui = new( ) { ReducedMotion = ReducedMotion.On } } );
        var s = d.Scenario;
        var hit = Node( s, "right" ).Bounds.Center;
        d.Down( 1, hit.X, hit.Y );
        Assert.Equal( 200, s.App.State.Viewport.Offset.X );
        s.Advance( 400 );
        Assert.Equal( 400, s.App.State.Viewport.Offset.X );
        d.Up( 1, hit.X, hit.Y );
        s.Advance( 1000 );
        Assert.Equal( 400, s.App.State.Viewport.Offset.X );
        Assert.Equal( new Vector2( 400, 0 ), s.Session.PageOffsets[s.Scene.Id] );
        Assert.Empty( s.Scene.Shapes );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void HelpDescribesPanButtonsOnlyWhenTheyAreAvailable( bool quick )
    {
        var command = quick ? CommandNames.ToggleQuickHelp : CommandNames.ToggleHelp;
        var s = Start( touchUser: false );
        s.App.ResizeViewport( new( 1280, 1400 ) );
        s.Command( command );
        Assert.DoesNotContain( s.App.Build( ), node => node.Payload is WidgetVisual { Label: "Zoom pill arrows" } );
        s
            .Command( command )
            .Command( CommandNames.ToggleWhiteboard );
        TouchPill( s );
        s.Command( command );
        if ( !quick )
        {
            s.Text( "Zoom pill arrows" );
        }

        Assert.Contains( s.App.Build( ), node => node.Payload is WidgetVisual { Label: "Zoom pill arrows" } );
    }

    [Theory]
    [InlineData( "left", 320, 0 )]
    [InlineData( "up", 0, 200 )]
    [InlineData( "down", 0, -200 )]
    [InlineData( "right", -320, 0 )]
    public void DesktopStepsUseScreenDistanceWithoutMovingTheBoard( string direction, float x, float y )
    {
        var s = Start( reduced: true );
        s.App.State.Viewport = s.App.State.Viewport with { Zoom = 4, Pan = new( -1280, -800 ) };
        Press( s, direction ).Release( );
        Assert.Equal( new Vector2( -1280 + x, -800 + y ), s.App.State.Viewport.Pan );
        Assert.Equal( default, s.App.State.Viewport.Offset );
        Assert.Empty( s.Scene.Shapes );
    }

    [Theory]
    [InlineData( BadgePosition.TopLeft )]
    [InlineData( BadgePosition.TopRight )]
    [InlineData( BadgePosition.BottomLeft )]
    [InlineData( BadgePosition.BottomRight )]
    public void AuthoredCornersAndSizesKeepAllArrowHitsSeparateFromZoomAndReset( BadgePosition corner )
    {
        var s = Board( reduced: true );
        var config = s.App.State.Config;
        s.App.ApplyConfiguration( config with
        {
            Overlay = config.Overlay with { ZoomPillPosition = corner, ZoomPillFontSize = 24, ZoomPillPadding = 8 }
        } );
        var controls = new[] { "out", "value", "in", "move-left", "move-up", "move-down", "move-right", "reset" };
        var nodes = controls
            .Select( name => s.App.Build( ).Single( node => node.Key.Owner == "zoom-pill:" + name ) )
            .ToArray( );
        for ( var index = 1; index < nodes.Length; index++ )
        {
            Assert.True( nodes[index - 1].Bounds.Right <= nodes[index].Bounds.Left );
        }

        Press( s, "right" ).Release( );
        Assert.Equal( 320, s.App.State.Viewport.Offset.X );
        Assert.Equal( 1, s.App.State.Viewport.Zoom );
    }

    [Fact]
    public void NarrowBottomDockKeepsTheBadgeAndQuickHelpClearOfThePanPill( )
    {
        var s = Scenario.Start( new AppConfig
        {
            Overlay = new( ) { FloatingBadgeAlways = true },
            Toolbar = new( ) { PositionY = 1, IdleFade = false }
        }, size: new( 320, 240 ) );
        s
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.ZoomIn )
            .Command( CommandNames.EnterPenMode );
        s.Send( new StylusProximity( s.App.State.Clock.Timestamp, 1, true, false ) );
        var nodes = s.App.Build( );
        Assert.True( nodes.Any( node => node.Key.Owner == "board-badge" ), s.DisplayText( ) );

        s.Command( CommandNames.ToggleQuickHelp );
        Assert.Contains( s.App.Build( ), node => node.Key.Owner == "help:panel" );
    }

    private static Scenario Start( bool reduced = false, bool chinese = false, bool touchUser = true )
    {
        var s = Scenario.Start( new AppConfig
        {
            Toolbar = new( ) { Visible = false, IdleFade = false },
            Ui = new( ) { ReducedMotion = reduced ? ReducedMotion.On : ReducedMotion.Off },
            Overlay = new( ) { ControlsDodge = false }
        }, size: new( 1280, 800 ), uiText: chinese ? UiText.SimplifiedChinese : UiText.English );

        if ( touchUser )
        {
            TouchPill( s );
        }

        return s;
    }

    private static void TouchPill( Scenario s )
    {
        var bounds = s
            .App.Build( )
            .Single( node => node.Key.Owner == "zoom-pill" ).Bounds;
        var point = new Point2( bounds.Right - 1, bounds.Top + 1 );
        var now = s.App.State.Clock.Timestamp;
        s.Send( new TouchFrame( now, 1, 0, [new( 1, 42, point, TouchPhase.Down, now, 0 )], Modifiers.None, false ) );
        s.Send( new TouchFrame( now, 1, 0, [new( 1, 42, point, TouchPhase.Up, now, 0 )], Modifiers.None, false ) );
    }

    private static Scenario Board( bool reduced = false, bool chinese = false ) => Start( reduced, chinese )
        .Command( CommandNames.ToggleWhiteboard );

    private static IEnumerable<DisplayNode> Arrows( Scenario s ) => s
        .App.Build( )
        .Where( node => node.Key.Owner.StartsWith( "zoom-pill:move-", StringComparison.Ordinal ) );

    private static void NoArrows( Scenario s ) => Assert.Empty( Arrows( s ) );

    private static DisplayNode Node( Scenario s, string direction ) => s
        .App.Build( )
        .Single( node => node.Key.Owner == "zoom-pill:move-" + direction );

    private static WidgetVisual Visual( Scenario s, string direction ) => Assert.IsType<WidgetVisual>( Node( s, direction ).Payload );

    private static Scenario Press( Scenario s, string direction )
    {
        var hit = Node( s, direction ).Bounds.Center;

        return s.Press( hit.X, hit.Y );
    }
}
