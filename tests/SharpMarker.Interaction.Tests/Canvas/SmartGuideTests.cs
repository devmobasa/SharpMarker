using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>Moving and resizing snap to other shapes and the page, one axis at a time, with a guide line that is chrome and one undo step.</summary>
public sealed class SmartGuideTests
{
    private static Scenario TwoBoxes( AppConfig? config = null )
    {
        var s = Scenario.Start( config, size: new( 1200, 800 ) ).Command( CommandNames.ToggleWhiteboard ).Command( CommandNames.EnterRectangleMode );

        s.Press( 100, 100 ).Move( 200, 200 ).Release( );
        s.Press( 400, 300 ).Move( 500, 400 ).Release( );

        return s.Command( CommandNames.EnterSelectMode );
    }

    private static Rect2 Bounds( Scenario s, int index ) => s.App.State.Kinds.WorldBounds( s.Scene.Shapes[index], s.App.State.ShapeContext );

    private static int Guides( Scenario s ) => s
        .App.Build( )
        .Count( node => node.Payload is GuideVisual );

    [Fact]
    public void AnEdgeNearAnotherShapesEdgeLandsOnItWithOneGuideAndOneUndoStep( )
    {
        var s = TwoBoxes( );
        var undo = s.UndoCount;

        // The second box's left edge ends 4 pixels past the first box's right edge; its top stays clear of every line.
        s.Press( 450, 350 ).Move( 450, 340 ).Move( 254, 330 );
        Assert.Equal( 1, Guides( s ) );
        s.Release( );

        Assert.Equal( Bounds( s, 0 ).Right, Bounds( s, 1 ).Left, 1 );
        Assert.Equal( undo + 1, s.UndoCount );
        Assert.Equal( 0, Guides( s ) );
    }

    [Fact]
    public void AltMovesFreely( )
    {
        var s = TwoBoxes( );

        s.Press( 450, 350 ).Move( 450, 340 ).Move( 254, 330, Modifiers.Alt );
        Assert.Equal( 0, Guides( s ) );
        s.Release( Modifiers.Alt );

        Assert.Equal( 204, Bounds( s, 1 ).Left, 1 );
    }

    [Fact]
    public void TheSettingTurnsSnappingOff( )
    {
        var config = new AppConfig { Drawing = new( ) { SmartGuides = false } };
        var s = TwoBoxes( config );

        s.Press( 450, 350 ).Move( 450, 340 ).Move( 254, 330 ).Release( );

        Assert.Equal( 204, Bounds( s, 1 ).Left, 1 );
    }

    [Fact]
    public void TheCommandTurnsThemOffAndSaysSo( )
    {
        var s = TwoBoxes( ).Command( CommandNames.ToggleSmartGuides );

        Assert.False( s.App.State.Config.Drawing.SmartGuides );
        Assert.Contains( s.Effects, effect => effect is SaveConfiguration );

        s.Press( 450, 350 ).Move( 450, 340 ).Move( 254, 330 ).Release( );
        Assert.Equal( 204, Bounds( s, 1 ).Left, 1 );
    }

    [Fact]
    public void TheCentreOfThePageIsALineToo( )
    {
        var s = TwoBoxes( );
        var page = s.App.State.Viewport.Size.Width / 2;
        var box = Bounds( s, 1 );

        s.Press( 450, 350 ).Move( 450, 340 ).Move( page + 3, 355 ).Release( );

        Assert.Equal( page, Bounds( s, 1 ).Center.X, 1 );
        Assert.Equal( box.Width, Bounds( s, 1 ).Width, 1 );
    }

    [Fact]
    public void AResizedEdgeSnapsToo( )
    {
        var s = TwoBoxes( );
        s.Press( 450, 350 ).Release( );

        // The top-left corner ends 3 pixels from the first box's bottom-right corner.
        s.Press( 400, 300 ).Move( 390, 290 ).Move( 203, 203 ).Release( );

        Assert.Equal( 200, Bounds( s, 1 ).Left, 1 );
        Assert.Equal( 200, Bounds( s, 1 ).Top, 1 );
    }
}
