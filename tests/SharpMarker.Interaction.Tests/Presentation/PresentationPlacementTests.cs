using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class PresentationPlacementTests
{
    public static IEnumerable<object[]> Layouts( )
    {
        foreach ( var status in new[] { false, true } )
        {
            foreach ( var layout in Enum.GetValues<ToolbarLayout>( ) )
            {
                foreach ( var dock in new[] { 0f, 0.5f, 1f } )
                {
                    yield return [layout, ToolbarDisplay.Full, dock, true, true, 800, 600, status];
                }
            }

            yield return [ToolbarLayout.Regular, ToolbarDisplay.Micro, 0f, true, true, 800, 600, status];
            yield return [ToolbarLayout.Regular, ToolbarDisplay.Hidden, 0f, true, true, 800, 600, status];
            yield return [ToolbarLayout.Regular, ToolbarDisplay.Full, 0f, false, true, 800, 600, status];
            yield return [ToolbarLayout.Regular, ToolbarDisplay.Full, 0f, true, false, 800, 600, status];
            yield return [ToolbarLayout.Regular, ToolbarDisplay.Full, 0f, true, true, 320, 240, status];
            yield return [ToolbarLayout.Regular, ToolbarDisplay.Full, 1f, true, true, 320, 240, status];
            yield return [ToolbarLayout.Regular, ToolbarDisplay.Full, 0f, true, true, 1280, 800, status];
            yield return [ToolbarLayout.Regular, ToolbarDisplay.Full, 1f, true, true, 1280, 800, status];
        }
    }

    public static IEnumerable<object[]> BadgePlacements( ) => Variants( Enum
        .GetValues<BadgePosition>( )
        .Cast<object>( ) );

    public static IEnumerable<object[]> HelpPlacements( ) => Variants( [false, true] );

    private static IEnumerable<object[]> Variants( IEnumerable<object> variants )
    {
        foreach ( var layout in Layouts( ) )
        {
            foreach ( var variant in variants )
            {
                yield return [variant, .. layout];
            }
        }
    }

    [Theory]
    [MemberData( nameof( BadgePlacements ) )]
    public void BadgeClearsCurrentChromeInTheFirstBuildAfterToolChanges( BadgePosition corner, ToolbarLayout layout, ToolbarDisplay display, float dock,
        bool visible, bool enabled, int width, int height, bool status )
    {
        var s = Start( corner, layout, display, dock, visible, enabled,
            width, height, status );

        s
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.ZoomIn );

        s.App.Build( );
        s.Key( TestKeys.F );
        Assert.Equal( Tool.Pen, s.Session.Tools.CurrentTool );
        var frame = s.App.Build( );
        var badge = Assert.Single( frame.Where( node => node.Key.Owner == "board-badge" ) );
        AssertClear( frame, badge, new( width, height ) );
        Assert.Equal( corner is BadgePosition.TopLeft or BadgePosition.BottomLeft ? 8 : width - badge.Bounds.Width - 8, badge.Bounds.Left );
        if ( display == ToolbarDisplay.Full && visible && enabled && !frame.Any( node => node.Key.Owner == "toolbar:recover" ) )
        {
            AssertToolbarSide( frame, badge, above: dock >= 0.5f );
        }

        s.Command( CommandNames.EnterSelectMode );
        frame = s.App.Build( );
        badge = Assert.Single( frame.Where( node => node.Key.Owner == "board-badge" ) );
        AssertClear( frame, badge, new( width, height ) );
        if ( display == ToolbarDisplay.Full && visible && enabled && !frame.Any( node => node.Key.Owner == "toolbar:recover" ) )
        {
            AssertToolbarSide( frame, badge, above: dock > 0.5f );
        }
    }

    [Theory]
    [MemberData( nameof( HelpPlacements ) )]
    public void QuickHelpClearsCurrentChromeWhenOpeningOrAlreadyOpen( bool open, ToolbarLayout layout, ToolbarDisplay display, float dock, bool visible,
        bool enabled, int width, int height, bool status )
    {
        var s = Start( BadgePosition.TopLeft, layout, display, dock, visible, enabled,
            width, height, status );

        s
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.ZoomIn );

        s.App.Build( );
        if ( open )
        {
            s.Command( CommandNames.ToggleQuickHelp );
            s.App.Build( );
            s.Command( CommandNames.EnterPenMode );
        }
        else
        {
            s
                .Key( TestKeys.F )
                .Command( CommandNames.ToggleQuickHelp );
        }

        var frame = s.App.Build( );
        AssertClear( frame, Assert.Single( frame.Where( node => node.Key.Owner == "help:panel" ) ), new( width, height ) );
        s.App.ResizeViewport( new( width + 80, height + 60 ) );
        frame = s.App.Build( );
        AssertClear( frame, Assert.Single( frame.Where( node => node.Key.Owner == "help:panel" ) ), new( width + 80, height + 60 ) );
    }

    [Theory]
    [InlineData( CommandNames.TogglePresenterMode )]
    [InlineData( CommandNames.ToggleFocusMode )]
    [InlineData( CommandNames.TogglePassthrough )]
    public void EveryCornerAndQuickHelpRespectChromeModesOnTheFirstBuild( string mode )
    {
        foreach ( var corner in Enum.GetValues<BadgePosition>( ) )
        {
            var s = Start( corner, ToolbarLayout.Regular, ToolbarDisplay.Full, 0, true, true,
                800, 600, false );

            s.App.PassthroughSupported = true;
            s
                .Command( CommandNames.EnterSelectMode )
                .Command( CommandNames.ToggleQuickHelp );

            s.App.Build( );
            s.Command( mode );
            var frame = s.App.Build( );
            Assert.DoesNotContain( frame, node => node.Key.Owner is "board-badge" or "help:panel" );
            s
                .Command( CommandNames.EnterPenMode )
                .Command( mode )
                .Command( CommandNames.ToggleQuickHelp );

            frame = s.App.Build( );
            AssertClear( frame, Assert.Single( frame.Where( node => node.Key.Owner == "board-badge" ) ), new( 800, 600 ) );
            AssertClear( frame, Assert.Single( frame.Where( node => node.Key.Owner == "help:panel" ) ), new( 800, 600 ) );
        }
    }

    private static Scenario Start( BadgePosition corner, ToolbarLayout layout, ToolbarDisplay display, float dock, bool visible, bool enabled,
        int width, int height, bool status ) => Scenario.Start(
        new AppConfig
        {
            Overlay = new( ) { ShowStatusBar = status, FloatingBadgeAlways = true, FloatingBadgePosition = corner },
            Toolbar = new( )
            {
                Layout = layout,
                Display = display,
                PositionY = dock,
                Visible = visible,
                Enabled = enabled,
                IdleFade = false
            }
        }, size: new( width, height ) );

    private static void AssertClear( IEnumerable<DisplayNode> frame, DisplayNode placed, Size2 size )
    {
        Assert.InRange( placed.Bounds.Left, 0, size.Width );
        Assert.InRange( placed.Bounds.Right, 0, size.Width );
        Assert.InRange( placed.Bounds.Top, 0, size.Height );
        Assert.InRange( placed.Bounds.Bottom, 0, size.Height );
        Assert.All(
            frame.Where( node =>
                node.Key.Owner.StartsWith( "toolbar:", StringComparison.Ordinal ) ||
                node.Key.Owner.StartsWith( TestNodeNames.ZoomPill, StringComparison.Ordinal ) ||
                node.Key.Owner == TestNodeNames.Status ), node => Assert.Null( node.Bounds.Intersect( placed.Bounds ) ) );
    }

    private static void AssertToolbarSide( IEnumerable<DisplayNode> frame, DisplayNode placed, bool above )
    {
        var toolbar = frame
            .Where( node => node.Key.Owner.StartsWith( "toolbar:", StringComparison.Ordinal ) )
            .ToArray( );

        Assert.NotEmpty( toolbar );
        if ( above )
        {
            Assert.True( placed.Bounds.Bottom <= toolbar.Min( node => node.Bounds.Top ) - 8 );
        }
        else
        {
            Assert.True( placed.Bounds.Top >= toolbar.Max( node => node.Bounds.Bottom ) + 8 );
        }
    }
}
