using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class ZoomPillClearanceTests
{
    [Theory]
    [InlineData( BadgePosition.TopLeft )]
    [InlineData( BadgePosition.TopRight )]
    [InlineData( BadgePosition.BottomLeft )]
    [InlineData( BadgePosition.BottomRight )]
    public void SharedPillsDodgeStrokesWithoutSlidingOverEachOther( BadgePosition position )
    {
        var config = Scenario.StillToolbar( );
        var s = Scenario.Start( config with
        {
            Overlay = config.Overlay with { ZoomPillPosition = position, StatusBarPosition = position, ZoomPillFontSize = 24 },
            Toolbar = config.Toolbar with { Enabled = false }
        }, size: new( 1280, 800 ) );
        var home = Node( s, TestNodeNames.ZoomPill ).Bounds;
        s
            .Press( 640, 400 )
            .Move( home.Center.X, home.Center.Y );

        foreach ( var delay in new[] { 0, 16, 40, 100, 200 } )
        {
            s.Advance( delay );
            var zoom = Node( s, TestNodeNames.ZoomPill );
            var status = Node( s, TestNodeNames.Status );
            Assert.Null( Drawn( zoom ).Intersect( Drawn( status ) ) );
        }

        Assert.NotEqual( default, Node( s, TestNodeNames.ZoomPill ).Offset );
        s
            .Release( )
            .Advance( 1000 )
            .Advance( 300 );

        Assert.Equal( default, Node( s, TestNodeNames.ZoomPill ).Offset );
    }

    [Theory]
    [InlineData( BadgePosition.TopLeft )]
    [InlineData( BadgePosition.TopRight )]
    public void FindAndHudStayBelowATopPillEvenWithTheStatusBarHidden( BadgePosition position )
    {
        var s = Scenario.Start( new( )
        {
            Overlay = new( ) { ShowStatusBar = false, ZoomPillPosition = position, ZoomPillFontSize = 36 },
            Toolbar = new( ) { Enabled = false },
            InputHud = new( ) { Enabled = true, Position = InputHudPosition.TopCenter }
        }, size: new( 800, 600 ) )
            .Command( CommandNames.ZoomIn )
            .Key( TestKeys.CtrlZ );

        var pill = Node( s, TestNodeNames.ZoomPill ).Bounds;
        var hud = s.App
            .Build( )
            .Where( node => node.Key.Owner.StartsWith( "input-hud:", StringComparison.Ordinal ) );

        Assert.NotEmpty( hud );
        Assert.All( hud, node => Assert.Null( Drawn( node ).Intersect( pill ) ) );

        s.Key( TestKeys.CtrlF );
        var field = Node( s, "find-text:field" ).Bounds;
        Assert.True( field.Top >= pill.Bottom + 8 );
    }

    private static DisplayNode Node( Scenario s, string owner ) => s.App
        .Build( )
        .Single( node => node.Key.Owner == owner );

    private static Rect2 Drawn( DisplayNode node ) => node.Bounds.Translate( node.Offset );
}
