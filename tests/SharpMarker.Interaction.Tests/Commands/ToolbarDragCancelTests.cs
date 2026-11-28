using SharpMarker.Config;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// A cancelled drag of the toolbar's grip puts the toolbar back where the drag took it from, and only there: a hide or a new size chosen
/// while the grip was held stays.
/// </summary>
public sealed class ToolbarDragCancelTests
{
    [Fact]
    public void ACancelledDragKeepsAHideMadeDuringIt( )
    {
        var s = Scenario.Start( );
        var position = (s.App.State.Toolbar.PositionX, s.App.State.Toolbar.PositionY);
        Drag( s );

        s
            .Command( CommandNames.ToggleToolbar )
            .Key( "Escape" );

        Assert.False( s.App.State.Toolbar.Visible );
        Assert.Equal( position, (s.App.State.Toolbar.PositionX, s.App.State.Toolbar.PositionY) );
    }

    [Fact]
    public void ACancelledDragKeepsASizeChosenDuringIt( )
    {
        var s = Scenario.Start( );
        var position = (s.App.State.Toolbar.PositionX, s.App.State.Toolbar.PositionY);
        Drag( s );
        var scale = s.App.State.Toolbar.Scale;

        s.Scroll( 1, Modifiers.Ctrl );
        Assert.NotEqual( scale, s.App.State.Toolbar.Scale );
        var resized = s.App.State.Toolbar.Scale;

        s.Key( "Escape" );

        Assert.Equal( resized, s.App.State.Toolbar.Scale );
        Assert.Equal( position, (s.App.State.Toolbar.PositionX, s.App.State.Toolbar.PositionY) );
    }

    /// <summary>Presses the grip and drags it, holding it.</summary>
    private static void Drag( Scenario s )
    {
        var grip = s
            .App.Build( )
            .Single( node => node.Key.Owner == TestNodeNames.ToolbarGrip ).Bounds.Center;

        s
            .Press( grip.X, grip.Y )
            .Move( grip.X + 80, grip.Y + 120 );
    }
}
