using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// <c>overlay.contextMenu</c>, Wayscriber's <c>context_menu.enabled</c>: on by default; off, a right-click on the canvas does nothing and the
/// context key keeps the canvas menu shut, saying why, while Properties for a selection still opens.
/// </summary>
public sealed class ContextMenuSwitchTests
{
    [Fact]
    public void ARightClickOpensTheCanvasMenuByDefault( )
    {
        var s = Scenario
            .Start( )
            .Press( 300, 300, button: MouseButton.Right )
            .Release( button: MouseButton.Right );

        Assert.Contains( TestSurfaceNames.Menu, s.Surfaces );
    }

    [Fact]
    public void WithTheMenuOffARightClickOnTheCanvasOrADrawingDoesNothing( )
    {
        var s = Scenario
            .Start( Off( ) )
            .Press( 300, 300 )
            .Move( 360, 340 )
            .Release( )
            .Command( CommandNames.EnterPenMode );

        s
            .Press( 600, 500, button: MouseButton.Right )
            .Release( button: MouseButton.Right );

        s
            .Press( 330, 320, button: MouseButton.Right )
            .Release( button: MouseButton.Right );

        Assert.DoesNotContain( TestSurfaceNames.Menu, s.Surfaces );
        Assert.DoesNotContain( TestSurfaceNames.Properties, s.Surfaces );
        Assert.Empty( s.App.State.Selection );
        Assert.Equal( Tool.Pen, s.Session.Tools.CurrentTool );
    }

    [Fact]
    public void WithTheMenuOffTheContextKeySaysWhyAndPropertiesStillOpenForASelection( )
    {
        var s = Scenario
            .StartCanvas( Off( ) )
            .Command( CommandNames.OpenSelectionProperties );

        Assert.DoesNotContain( TestSurfaceNames.Menu, s.Surfaces );
        Assert.Equal( "The context menu is off in Settings", ResultButtonTests.Message( s ) );

        s
            .Command( CommandNames.EnterRectangleMode )
            .Press( 100, 100 )
            .Move( 200, 160 )
            .Release( );

        s
            .Command( CommandNames.EnterSelectMode )
            .Press( 150, 100 )
            .Release( )
            .Command( CommandNames.OpenSelectionProperties );

        Assert.Contains( TestSurfaceNames.Properties, s.Surfaces );
    }

    [Fact]
    public void AReloadTurnsTheMenuOffAndOnAgain( )
    {
        var s = Scenario.Start( );

        s.App.ApplyConfiguration( Off( ) );
        s
            .Press( 300, 300, button: MouseButton.Right )
            .Release( button: MouseButton.Right );

        Assert.DoesNotContain( TestSurfaceNames.Menu, s.Surfaces );

        s.App.ApplyConfiguration( new AppConfig( ) );
        s
            .Press( 300, 300, button: MouseButton.Right )
            .Release( button: MouseButton.Right );

        Assert.Contains( TestSurfaceNames.Menu, s.Surfaces );
    }

    private static AppConfig Off( ) => new( ) { Overlay = new( ) { ContextMenu = false } };
}
