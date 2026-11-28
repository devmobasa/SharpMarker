using SharpMarker.Config;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>Whether the toolbar is there when the overlay opens is its own choice, apart from the pin, which only locks where it stands.</summary>
public sealed class ToolbarShowAtStartTests
{
    [Fact]
    public void TheToolbarIsShownAtStartUnlessAskedNotTo( )
    {
        var s = Start( new( ) );

        s.App.ApplyShowAtStart( );

        Assert.True( IsToolbarShown( s ) );
    }

    [Fact]
    public void OffEveryShowingOpensWithTheToolbarHidden( )
    {
        var s = Start( new( ) { ShowAtStart = false } );

        s.App.ApplyShowAtStart( );

        Assert.False( IsToolbarShown( s ) );
    }

    [Fact]
    public void TheToolbarsKeyShowsItForThatShowingOnly( )
    {
        var s = Start( new( ) { ShowAtStart = false } );

        s.App.ApplyShowAtStart( );
        s.Command( CommandNames.ToggleToolbar );

        Assert.True( IsToolbarShown( s ) );

        s.App.ApplyShowAtStart( );

        Assert.False( IsToolbarShown( s ) );
    }

    [Fact]
    public void TheToolbarsMenuTurnsItOffAndSavesIt( )
    {
        var s = Start( new( ) );
        var grip = s
            .App.Build( )
            .First( node => node.Key.Owner.StartsWith( "toolbar:grip", StringComparison.Ordinal ) )
            .Bounds.Center;

        s.Press( grip.X, grip.Y, button: MouseButton.Right ).Release( button: MouseButton.Right );

        var row = s
            .App.Build( )
            .Single( node => node.Key.Owner == "toolbar-popup:show-at-start" );

        Assert.Equal( "Show at start", Assert.IsType<WidgetVisual>( row.Payload ).Label );

        s.Press( row.Bounds.Center.X, row.Bounds.Center.Y ).Release( );

        Assert.False( s.App.State.Toolbar.ShowAtStart );
        Assert.False( s.Effects.OfType<SaveToolbar>( ).Last( ).Config.ShowAtStart );
    }

    [Fact]
    public void ThePinsTooltipSaysItLocksThePosition( )
    {
        var s = Start( new( ) );
        var pin = s
            .App.Build( )
            .Single( node => node.Key.Owner == "toolbar:pin" )
            .Bounds.Center;

        s.Move( pin.X, pin.Y ).Advance( 1_000 );

        Assert.Contains( s.App.Build( ), node => node.Payload is WidgetVisual { Label: "Lock position" } );
    }

    private static Scenario Start( ToolbarConfig toolbar ) => Scenario.Start( new AppConfig { Toolbar = toolbar }, size: new( 1600, 900 ) );

    private static bool IsToolbarShown( Scenario s ) => s
        .App.Build( )
        .Any( node => node.Key.Owner == "toolbar:tool.pen" );
}
