using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed partial class PresentationDodgeTests
{
    public static IEnumerable<object[]> CornersAndSettings( ) => Enum
        .GetValues<BadgePosition>( )
        .SelectMany( corner =>
            new[] { false, true }.SelectMany( enabled => new[] { false, true }.Select( toolbar => new object[] { corner, enabled, toolbar } ) ) );

    public static IEnumerable<object[]> CornersAndToolbars( ) => Enum
        .GetValues<BadgePosition>( )
        .SelectMany( corner => Enum
            .GetValues<ToolbarLayout>( )
            .SelectMany( layout =>
                new[] { 0f, 0.5f, 1f }.SelectMany( dock => new[] { false, true }.Select( pen => new object[] { corner, layout, dock, pen } ) ) ) );

    [Theory]
    [MemberData( nameof( CornersAndSettings ) )]
    public void TheBadgeUsesTheSharedSlideAndReturnAtEveryCorner( BadgePosition corner, bool enabled, bool toolbar )
    {
        var config = Scenario.StillToolbar( );
        var s = Scenario.Start(
            config with
            {
                Overlay = config.Overlay with { ShowStatusBar = false, FloatingBadgePosition = corner, ControlsDodge = enabled },
                Toolbar = config.Toolbar with { Visible = toolbar }
            }, size: new( 800, 600 ) );

        var home = Badge( s.App.Build( ) );
        s
            .Press( 400, 300 )
            .Move( home.Bounds.Center.X, home.Bounds.Center.Y )
            .Advance( 200 );

        var aside = Badge( s.App.Build( ) );
        Assert.Equal( enabled, aside.Offset != default );
        if ( enabled )
        {
            var point = home.Bounds.Center;
            var zone = new Rect2( point.X - 43, point.Y - 43, point.X + 43, point.Y + 43 ).Intersect( new( 0, 0, 800, 600 ) )!.Value;
            Assert.True( aside
                .Bounds.Translate( aside.Offset )
                .Intersect( zone ) is not { IsEmpty: false } );

            AssertClear( s.App.Build( ), aside );
        }

        s
            .Release( )
            .Advance( 300 );

        Assert.Equal( enabled, Badge( s.App.Build( ) )
                                   .Offset !=
                               default );

        s
            .Advance( 400 )
            .Advance( 230 );

        Assert.Equal( default, Badge( s.App.Build( ) )
            .Offset );

        Assert.Single( s.Scene.Shapes );
    }

    [Theory]
    [MemberData( nameof( CornersAndToolbars ) )]
    public void TheFirstFrameClearsTheToolbarWhereItDodgedIncludingAToolChange( BadgePosition corner, ToolbarLayout layout, float dock, bool pen )
    {
        var config = Scenario.StillToolbar( );
        var s = Scenario
            .Start(
                config with
                {
                    Overlay = config.Overlay with { ShowStatusBar = false, FloatingBadgePosition = corner },
                    Toolbar = config.Toolbar with { Layout = layout, PositionY = dock }
                }, size: new( 800, 600 ) )
            .Command( CommandNames.EnterSelectMode );

        var toolbar = Toolbar( s.App.Build( ) );
        s
            .Press( 400, dock == 1 ? 200 : 500 )
            .Move( toolbar.Center.X, dock == 1 ? toolbar.Bottom : toolbar.Top )
            .Advance( 70 )
            .Release( );

        if ( pen )
        {
            s.Key( TestKeys.F );
        }

        var frame = s.App.Build( );
        Assert.Contains( frame, node => node.Key.Owner.StartsWith( "toolbar:", StringComparison.Ordinal ) && node.Offset != default );
        AssertClear( frame, Badge( frame ) );
        s.Command( CommandNames.ToggleQuickHelp );
        frame = s.App.Build( );
        AssertClear( frame, Assert.Single( frame, node => node.Key.Owner == "help:panel" ) );
    }

    [Fact]
    public void AQuickCardOnTheStackSharesDodgePaintingHitTestingAndCaptureHold( )
    {
        var config = Scenario.StillToolbar( );
        var s = Scenario
            .Start( config with { Toolbar = config.Toolbar with { Visible = false } }, size: new( 800, 800 ) )
            .Key( TestKeys.ShiftF1 );

        var card = s.App.State.Surfaces.Items.Single( surface => surface.Id.Value == TestSurfaceNames.Help );
        var home = s
            .App.Build( )
            .Single( node => node.Key.Owner == "help:panel" ).Bounds;

        s
            .Key( TestKeys.Escape )
            .Press( 400, 700 );

        // Normal opening waits for the press; put the existing card back to exercise the shared floating-surface contract under contact.
        s.App.State.Surfaces.Push( card );
        s
            .Move( home.Center.X, home.Bottom - 4 )
            .Advance( 200 )
            .Release( );

        var frame = s.App.Build( );
        var panel = frame.Single( node => node.Key.Owner == "help:panel" );
        Assert.NotEqual( default, panel.Offset );
        Assert.All( frame.Where( node => node.Key.Owner.StartsWith( "help:", StringComparison.Ordinal ) ), node => Assert.Equal( panel.Offset, node.Offset ) );
        var shown = panel.Bounds.Translate( panel.Offset );
        s
            .Press( shown.Left + 10, shown.Top + 10 )
            .Advance( 1000 );

        Assert.Equal( "help", s.App.Router.Captured?.Value );
        Assert.Equal( panel.Offset, s
            .App.Build( )
            .Single( node => node.Key.Owner == "help:panel" )
            .Offset );

        s
            .Release( )
            .Key( TestKeys.Escape );

        Assert.DoesNotContain( TestSurfaceNames.Help, s.Surfaces );
        Assert.Single( s.Scene.Shapes );
    }

    private static DisplayNode Badge( IEnumerable<DisplayNode> frame ) => Assert.Single( frame, node => node.Key.Owner == "board-badge" );

    private static Rect2 Toolbar( IEnumerable<DisplayNode> frame ) => frame
        .Where( node => node.Key.Owner.StartsWith( "toolbar:", StringComparison.Ordinal ) )
        .Select( node => node.Bounds )
        .Aggregate( ( a, b ) => a.Union( b ) );

    private static void AssertClear( IEnumerable<DisplayNode> frame, DisplayNode placed ) => Assert.All(
        frame.Where( node => node.Key.Owner.StartsWith( "toolbar:", StringComparison.Ordinal ) ), node => Assert.Null( node
            .Bounds.Translate( node.Offset )
            .Intersect( placed.Bounds.Translate( placed.Offset ) ) ) );
}
