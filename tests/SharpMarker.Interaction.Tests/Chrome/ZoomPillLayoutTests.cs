using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class ZoomPillLayoutTests
{
    public static TheoryData<BadgePosition, BadgePosition, float, float> Corners
    {
        get
        {
            var cases = new TheoryData<BadgePosition, BadgePosition, float, float>( );
            foreach ( var zoom in Enum.GetValues<BadgePosition>( ) )
            {
                foreach ( var status in Enum.GetValues<BadgePosition>( ) )
                {
                    foreach ( var scale in new[] { 1f, 5f / 3 } )
                    {
                        cases.Add( zoom, status, scale, 13 );
                        cases.Add( zoom, status, scale, 36 );
                    }
                }
            }

            return cases;
        }
    }

    [Theory]
    [MemberData( nameof( Corners ) )]
    public void EveryCornerKeepsChromeSeparateAndZoomButtonsUsable( BadgePosition zoom, BadgePosition status, float scale, float fontSize )
    {
        var config = new AppConfig
        {
            Overlay = new( )
            {
                ZoomPillPosition = zoom,
                StatusBarPosition = status,
                ZoomPillFontSize = fontSize,
                ZoomPillPadding = 12,
                StatusBarFontSize = fontSize,
                StatusBarPadding = 12
            }
        };
        var s = Scenario
            .Start( config, size: new( 1600 / scale, 1000 / scale ) )
            .Command( CommandNames.EnterPenMode )
            .Advance( 6000 );

        var nodes = s.App.Build( );
        var pill = Node( nodes, TestNodeNames.ZoomPill ).Bounds;
        var bar = Node( nodes, TestNodeNames.Status ).Bounds;
        Assert.Null( pill.Intersect( bar ) );
        AssertInside( pill, s.App.State.Viewport.Size );
        AssertInside( bar, s.App.State.Viewport.Size );
        if ( zoom == status )
        {
            Assert.True( MathF.Abs( bar.Top - pill.Bottom ) >= 8 || MathF.Abs( pill.Top - bar.Bottom ) >= 8 );
            Assert.True( zoom is BadgePosition.TopLeft or BadgePosition.TopRight ? bar.Top > pill.Top : bar.Bottom < pill.Bottom );
        }

        foreach ( var owner in new[] { "zoom-pill:out", "zoom-pill:in", "zoom-pill:reset" } )
        {
            var button = Node( nodes, owner ).Bounds;
            Assert.True( button.Width >= 32 );
            Assert.True( button.Height >= 20 );
        }

        var hit = Node( nodes, "zoom-pill:in" ).Bounds.Center;
        s
            .Press( hit.X, hit.Y )
            .Release( );

        Assert.Equal( 1.2f, s.App.State.Viewport.Zoom, 0.01f );
    }

    [Fact]
    public void ConfigReloadRefreshesPillStyleAndTheStatusFont( )
    {
        var s = Scenario.Start( size: new( 1280, 800 ) );
        var before = Node( s.App.Build( ), TestNodeNames.ZoomPill ).Bounds;
        s.App.ApplyConfiguration( s.App.State.Config with
        {
            Overlay = new( )
            {
                ZoomPillFontSize = 26,
                ZoomPillPadding = 10,
                ZoomPillFontFamily = "Serif",
                ZoomPillBackground = "#123456",
                ZoomPillText = "#fedcba",
                StatusBarFontFamily = "Monospace"
            }
        } );
        var nodes = s.App.Build( );
        var pill = Node( nodes, TestNodeNames.ZoomPill );
        Assert.True( pill.Bounds.Width > before.Width );
        Assert.True( pill.Bounds.Height > before.Height );
        var style = Assert.IsType<WidgetVisual>( pill.Payload ).HelpStyle!;
        Assert.Equal( "Serif", style.FontFamily );
        Assert.Equal( new Rgba( 18, 52, 86 ), style.Background );
        Assert.Equal( new Rgba( 254, 220, 186 ), style.TextColor );
        Assert.Equal( "Monospace", Assert.IsType<StatusVisual>( Node( nodes, TestNodeNames.Status ).Payload ).TextStyle.Family );
    }

    private static DisplayNode Node( IEnumerable<DisplayNode> nodes, string owner ) => nodes.Single( node => node.Key.Owner == owner );

    private static void AssertInside( Rect2 bounds, Size2 size )
    {
        Assert.True( bounds.Left >= 8 && bounds.Top >= 8 );
        Assert.True( bounds.Right <= size.Width - 8 && bounds.Bottom <= size.Height - 8 );
    }
}
