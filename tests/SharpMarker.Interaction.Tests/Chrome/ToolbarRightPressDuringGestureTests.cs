using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// While a value is typed or a slider or the grip is dragged, a right press on the toolbar belongs to that gesture: no menu opens over
/// it, neither the toolbar's own on its background nor a widget's on the grip.
/// </summary>
public sealed class ToolbarRightPressDuringGestureTests
{
    [Theory]
    [InlineData( "entry", "background" )]
    [InlineData( "slider", "background" )]
    [InlineData( "grip", "background" )]
    [InlineData( "entry", "grip" )]
    [InlineData( "slider", "grip" )]
    [InlineData( "grip", "grip" )]
    public void ARightPressDuringAToolbarGestureOpensNoMenu( string gesture, string target )
    {
        var s = Scenario.Start( size: new( 1920, 1080 ) );
        var grip = Node( s, TestNodeNames.ToolbarGrip ).Center;
        var at = target == "grip" ? grip : Background( s );

        // The positive control: with nothing held, the same right press opens a menu.
        RightClick( s, at );
        Assert.Contains( TestSurfaceNames.ToolbarPopup, s.Surfaces );
        s.Key( TestKeys.Escape );
        Assert.DoesNotContain( TestSurfaceNames.ToolbarPopup, s.Surfaces );

        var width = Node( s, "toolbar:width" );
        switch ( gesture )
        {
            case "entry":
                var entry = Slider.Entry( width );
                s.Press( entry.Left + 2, entry.Top + 2 )
                    .Release( );

                Assert.True( s.App.Router.AcceptsText );
                break;
            case "slider":
                var track = Slider.CompactTrack( width );
                s.Press( track.Left + track.Width * 0.75f, track.Center.Y );
                break;
            default:
                s.Press( grip.X, grip.Y )
                    .Move( grip.X, grip.Y + 1 );

                break;
        }

        RightClick( s, at );
        Assert.DoesNotContain( TestSurfaceNames.ToolbarPopup, s.Surfaces );
    }

    private static void RightClick( Scenario s, Point2 at ) => s.Press( at.X, at.Y, button: MouseButton.Right ).Release( button: MouseButton.Right );

    private static Rect2 Node( Scenario s, string owner ) => s.App.Build( ).Single( node => node.Key.Owner == owner ).Bounds;

    /// <summary>The gap between the grip's panel and the tools' panel, where a press hits the toolbar's background and no widget.</summary>
    private static Point2 Background( Scenario s )
    {
        var grip = Node( s, "toolbar:grip-island:panel" );
        var tools = Node( s, "toolbar:tools:panel" );

        return new( (grip.Right + tools.Left) / 2, grip.Center.Y );
    }
}
