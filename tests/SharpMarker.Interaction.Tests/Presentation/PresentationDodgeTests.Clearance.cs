using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed partial class PresentationDodgeTests
{
    public static IEnumerable<object[]> RestingHomes( ) => Enum
        .GetValues<BadgePosition>( )
        .SelectMany( corner => Enum
            .GetValues<InputHudPosition>( )
            .Select( hud => new object[] { corner, hud } ) );

    [Theory]
    [MemberData( nameof( RestingHomes ) )]
    public void TheBadgeDodgesContactAtItsRepositionedVisibleHome( BadgePosition corner, InputHudPosition hud )
    {
        var config = Scenario.StillToolbar( );
        var s = Scenario
            .Start(
                config with
                {
                    Overlay = config.Overlay with { ShowStatusBar = false, FloatingBadgePosition = corner },
                    Toolbar = config.Toolbar with { Visible = false },
                    InputHud = config.InputHud with { Enabled = true, Position = hud, DisplayMs = 10000 }
                }, size: new( 800, 600 ) )
            .Key( TestKeys.CtrlAltJ );

        var badge = Badge( s.App.Build( ) );
        var home = badge.Bounds.Translate( badge.Offset );
        var point = new Point2( home.Center.X, corner is BadgePosition.TopLeft or BadgePosition.TopRight ? home.Bottom + 20 : home.Top - 20 );
        s
            .Press( 400, 300 )
            .Move( point.X, point.Y )
            .Advance( 200 );

        var aside = Badge( s.App.Build( ) );
        var zone = new Rect2( point.X - 43, point.Y - 43, point.X + 43, point.Y + 43 );
        Assert.True( aside
            .Bounds.Translate( aside.Offset )
            .Intersect( zone ) is not { IsEmpty: false } );

        s.Release( );
        Assert.Single( s.Scene.Shapes );
    }

    public static IEnumerable<object[]> ClearanceCases( ) => Enum
        .GetValues<BadgePosition>( )
        .SelectMany( corner => new[] { 0, 1, 4 }.SelectMany( zoom => Enum
            .GetValues<InputHudPosition>( )
            .SelectMany( hud => new[] { false, true }.Select( help => new object[] { corner, zoom, hud, help } ) ) ) );

    [Fact]
    public void TheBottomRightBadgeCannotSlideDownOverAStationaryZoomPill( )
    {
        var config = Scenario.StillToolbar( );
        var s = Scenario
            .Start(
                config with
                {
                    Overlay = config.Overlay with { ShowStatusBar = false, FloatingBadgePosition = BadgePosition.BottomRight },
                    Toolbar = config.Toolbar with { Visible = false }
                }, size: new( 800, 600 ) )
            .Command( CommandNames.ZoomIn );

        var home = Badge( s.App.Build( ) );
        s
            .Press( 400, 300 )
            .Move( 780, 520 );

        foreach ( var delay in new[] { 0, 1, 15, 19, 35, 70, 100 } )
        {
            s.Advance( delay );
            var frame = s.App.Build( );
            Assert.Contains( frame, node => node.Key.Owner.StartsWith( TestNodeNames.ZoomPill, StringComparison.Ordinal ) && node.Offset == default );
            AssertBadgeClearance( frame, home.Bounds, false );
        }

        s.Release( );
        Assert.Single( s.Scene.Shapes );
    }

    [Theory]
    [MemberData( nameof( ClearanceCases ) )]
    public void DrawnBadgeBoundsClearAllChromeAcrossCornersZoomAndAnimatedOffsets( BadgePosition corner, int zoom, InputHudPosition hud, bool help )
    {
        var s = ClearanceScenario( corner, zoom, hud );
        var home = Badge( s.App.Build( ) ).Bounds;

        AssertBadgeClearance( s.App.Build( ), home, false );
        ISurface? card = null;
        if ( help )
        {
            s.Command( CommandNames.ToggleQuickHelp );
            AssertBadgeClearance( s.App.Build( ), home, true );
            card = s.App.State.Surfaces.Items.Single( surface => surface.Id.Value == TestSurfaceNames.Help );
            s.Key( TestKeys.Escape );
        }

        s.Press( 400, 300 );
        if ( card is not null )
        {
            // As in the shared dodge contract test, retain a previously opened card under an existing canvas capture.
            s.App.State.Surfaces.Push( card );
        }

        var random = new Random( 7731 + ( int ) corner * 13 + zoom );
        var points = new[] { home.Center, new Point2( 780, 520 ), new( 20, 520 ), new( 400, 548 ), new( 20, 24 ), new( 780, 24 ), new( 400, 24 ) }.Concat(
            Enumerable
                .Range( 0, 6 )
                .Select( _ => new Point2( random.Next( 8, 792 ), random.Next( 8, 592 ) ) ) );

        foreach ( var point in points )
        {
            s
                .Move( point.X, point.Y )
                .Key( TestKeys.ShiftF1 )
                .Key( TestKeys.ShiftF1, pressed: false );

            foreach ( var delay in new[] { 0, 1, 15, 19, 35, 70 } )
            {
                s.Advance( delay );
                AssertBadgeClearance( s.App.Build( ), home, help );
            }
        }

        s
            .Release( )
            .Advance( 601 );

        foreach ( var delay in new[] { 0, 1, 16, 90, 114 } )
        {
            s.Advance( delay );
            AssertBadgeClearance( s.App.Build( ), home, help );
        }

        Assert.Single( s.Scene.Shapes );
    }

    private static Scenario ClearanceScenario( BadgePosition corner, int zoom, InputHudPosition hud )
    {
        var config = Scenario.StillToolbar( );
        var s = Scenario.Start(
            config with
            {
                Overlay = config.Overlay with { ShowStatusBar = ( int ) hud % 2 != 0, FloatingBadgeAlways = true, FloatingBadgePosition = corner },
                Toolbar = config.Toolbar with { Visible = ( int ) hud >= 2 },
                InputHud = config.InputHud with { Enabled = true, Position = hud, DisplayMs = 10000 }
            }, size: new( 800, 600 ) );

        for ( var step = 0; step < zoom; step++ )
        {
            s.Command( CommandNames.ZoomIn );
        }

        return s.Key( TestKeys.CtrlAltJ );
    }

    private static void AssertBadgeClearance( IReadOnlyList<DisplayNode> frame, Rect2 home, bool help )
    {
        var obstacles = frame
            .Where( node => node.Key.Owner.StartsWith( "toolbar:", StringComparison.Ordinal ) ||
                            node.Key.Owner == TestNodeNames.Status ||
                            node.Key.Owner.StartsWith( TestNodeNames.ZoomPill, StringComparison.Ordinal ) ||
                            node.Key.Owner.StartsWith( "input-hud:", StringComparison.Ordinal ) ||
                            node.Key.Owner == "help:panel" )
            .Select( node => node.Bounds.Translate( node.Offset ) )
            .ToArray( );

        var badge = frame.SingleOrDefault( node => node.Key.Owner == "board-badge" );
        if ( badge is not null )
        {
            var drawn = badge.Bounds.Translate( badge.Offset );
            Assert.All( obstacles, obstacle => Assert.Null( obstacle.Intersect( drawn ) ) );

            return;
        }

        Assert.True( help );

        // Independent room witnesses prevent hiding the badge from satisfying the clearance assertion.
        foreach ( var x in new[] { 8, (800 - home.Width) / 2, 792 - home.Width } )
        {
            foreach ( var y in new[] { 8, (600 - home.Height) / 2, 592 - home.Height } )
            {
                var witness = new Rect2( x, y, x + home.Width, y + home.Height ).Inflate( 8 );
                Assert.Contains( obstacles, obstacle => obstacle.Intersect( witness ) is not null );
            }
        }
    }
}
