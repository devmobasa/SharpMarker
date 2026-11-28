using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// A press that drags is never a click, even when it comes back to where it began and leaves no edit: a second press that moves, resizes,
/// turns, bends or drags a vertex away and back opens nothing, and the press after it starts afresh. The text editor counts its clicks the
/// same way.
/// </summary>
public sealed class DoubleClickDragTests
{
    [Fact]
    public void MovingAnObjectAwayAndBackOpensNothing( )
    {
        AssertThereAndBackIsNoClick( Rectangle( ), new( 100, 150 ), null, "properties" );
    }

    [Fact]
    public void ResizingAwayAndBackOpensNothing( )
    {
        AssertThereAndBackIsNoClick( Rectangle( ), new( 200, 100 ), "n", "properties" );
    }

    /// <summary>The review's case: a rotation back to the angle it began at leaves no edit, yet the press dragged.</summary>
    [Fact]
    public void TurningAwayAndBackOpensNothing( )
    {
        var s = Scenario
            .StartCanvas( new( ) { Drawing = new( ) { DefaultThickness = 50 } } )
            .Command( CommandNames.EnterRectangleMode )
            .Press( 200, 200 )
            .Move( 300, 300 )
            .Move( 400, 400 )
            .Release( );

        AssertThereAndBackIsNoClick( s, new( 300, 176 ), "rotate", "properties" );
    }

    [Fact]
    public void BendingAwayAndBackOpensNothing( )
    {
        var s = Scenario
            .StartCanvas( new( ) { Drawing = new( ) { ArrowStyle = DefaultArrowStyle.Curved } } )
            .Command( CommandNames.EnterArrowMode )
            .Press( 200, 200 )
            .Move( 300, 250 )
            .Move( 400, 300 )
            .Release( );

        AssertThereAndBackIsNoClick( s, HandleOf( s, "bend" ), "bend", "properties" );
    }

    [Fact]
    public void DraggingAnArrowsEndAwayAndBackOpensNothing( )
    {
        var s = Scenario
            .StartCanvas( )
            .Command( CommandNames.EnterArrowMode )
            .Press( 200, 200 )
            .Move( 300, 250 )
            .Move( 400, 300 )
            .Release( );

        AssertThereAndBackIsNoClick( s, new( 200, 200 ), "start", "properties" );
    }

    [Fact]
    public void DraggingAVertexAwayAndBackOpensNothing( )
    {
        var s = Scenario
            .StartCanvas( )
            .Command( CommandNames.EnterFreeformPolygonMode )
            .Press( 300, 250 )
            .Release( )
            .Advance( 500 )
            .Press( 450, 250 )
            .Release( )
            .Advance( 500 )
            .Press( 450, 350 )
            .Release( )
            .Key( TestKeys.Enter );

        AssertThereAndBackIsNoClick( s, new( 450, 250 ), "vertex:1", "properties" );
    }

    [Theory]
    [InlineData( 255, 190, null )]
    [InlineData( 200, 190, "w" )]
    public void MovingOrResizingATextBoxAwayAndBackOpensNoEditor( float x, float y, string? handle )
    {
        var s = Scenario
            .StartCanvas( )
            .Command( CommandNames.EnterTextMode )
            .Press( 200, 200 )
            .Release( )
            .Text( "hello world" )
            .Key( TestKeys.Escape );

        AssertThereAndBackIsNoClick( s, new( x, y ), handle, "text" );
    }

    /// <summary>The handles on an image's edges are the way to its crop: dragging one away and back crops nothing.</summary>
    [Fact]
    public void ResizingAnImageAwayAndBackOpensNoCrop( )
    {
        AssertThereAndBackIsNoClick( Scenario.StartCanvas( session: ImageEditingTests.ImageSession( ) ), new( 400, 250 ), "n", "image-crop" );
    }

    /// <summary>
    /// A first press moves its object once the pointer is 4 pixels away, inside the click radius. Moved 5 pixels and back it is a drag, not
    /// a first click, so the press after it opens nothing.
    /// </summary>
    [Fact]
    public void AFirstPressThatMovesItsObjectAndComesBackIsNoClick( )
    {
        var s = Rectangle( )
            .Press( 100, 150 )
            .Move( 105, 150 )
            .Move( 100, 150 )
            .Release( )
            .Press( 100, 150 )
            .Release( );

        Assert.DoesNotContain( TestSurfaceNames.Properties, s.Surfaces );
        Assert.Single( s.App.State.Selection );
    }

    /// <summary>
    /// The crop's own grips count no clicks: one dragged away and back, then pressed again, leaves the crop open and as it was, with nothing
    /// else opened.
    /// </summary>
    [Fact]
    public void ACropGripDraggedAwayAndBackLeavesTheCropAsItWas( )
    {
        var s = Scenario
            .StartCanvas( session: ImageEditingTests.ImageSession( ) )
            .Command( CommandNames.EnterSelectMode )
            .Press( 400, 300 )
            .Release( )
            .Press( 400, 300 )
            .Release( );

        Assert.Contains( "image-crop", s.Surfaces );
        var grip = s
            .App.Build( )
            .Single( node => node.Key.Owner == "image-crop:e" ).Bounds.Center;

        s
            .Press( grip.X, grip.Y )
            .Move( grip.X - 40, grip.Y )
            .Move( grip.X, grip.Y )
            .Release( )
            .Press( grip.X, grip.Y )
            .Release( );

        Assert.Contains( "image-crop", s.Surfaces );
        Assert.DoesNotContain( TestSurfaceNames.Properties, s.Surfaces );
        Assert.Equal( grip, s
            .App.Build( )
            .Single( node => node.Key.Owner == "image-crop:e" )
            .Bounds.Center );
    }

    /// <summary>
    /// A Shift+click that takes an object out of the selection leaves its second press nothing to drag; the pointer going away and back still
    /// makes that press a drag.
    /// </summary>
    [Fact]
    public void AShiftPressWithNothingToDragAwayAndBackOpensNothing( )
    {
        var s = Rectangle( )
            .Command( CommandNames.SelectAllObjects )
            .Press( 100, 150, Modifiers.Shift )
            .Release( Modifiers.Shift );

        Assert.Empty( s.App.State.Selection );
        s
            .Press( 100, 150, Modifiers.Shift )
            .Move( 140, 180, Modifiers.Shift )
            .Move( 100, 150, Modifiers.Shift )
            .Release( Modifiers.Shift );

        Assert.DoesNotContain( TestSurfaceNames.Properties, s.Surfaces );
        Assert.Empty( s.App.State.Selection );
    }

    /// <summary>While typing, Alt+drag moves the text box; moved away and back, it is no click, so the next press puts the caret, not a word.</summary>
    [Fact]
    public void ATextBoxMovedAwayAndBackWhileTypingIsNoFirstClick( )
    {
        var s = Scenario
            .StartCanvas( )
            .Command( CommandNames.EnterTextMode )
            .Press( 200, 200 )
            .Release( )
            .Text( "one two" )
            .Press( 260, 185, Modifiers.Alt )
            .Move( 300, 215, Modifiers.Alt )
            .Move( 260, 185, Modifiers.Alt )
            .Release( Modifiers.Alt )
            .Press( 260, 185 )
            .Release( )
            .Text( "X" )
            .Key( TestKeys.Enter );

        var text = Assert.IsType<TextShape>( Assert.Single( s.Scene.Shapes ) ).Text;

        Assert.Equal( 8, text.Length );
        Assert.StartsWith( "one ", text, StringComparison.Ordinal );
    }

    /// <summary>A rectangle from (100, 100) to (300, 300), not selected, with the Select tool chosen.</summary>
    private static Scenario Rectangle( ) => Scenario
        .StartCanvas( )
        .Command( CommandNames.EnterRectangleMode )
        .Press( 100, 100 )
        .Move( 200, 200 )
        .Move( 300, 300 )
        .Release( )
        .Command( CommandNames.EnterSelectMode );

    /// <summary>Where one of the drawing's handles is once it is selected; the selection is cleared again.</summary>
    private static Point2 HandleOf( Scenario s, string handle )
    {
        s
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects );

        var point = s
            .App.Build( )
            .Single( node => node.Key.Owner == "selection:" + handle ).Bounds.Center;

        s.Key( TestKeys.Escape );

        return point;
    }

    /// <summary>
    /// Clicks the object at a point, where its handle shows once the click selects it when a handle is named, then presses again, drags 50
    /// pixels away and back and releases there: nothing may open, and neither may the press after it, which is a first click.
    /// </summary>
    private static void AssertThereAndBackIsNoClick( Scenario s, Point2 point, string? handle, string surface )
    {
        s
            .Command( CommandNames.EnterSelectMode )
            .Press( point.X, point.Y )
            .Release( );

        Assert.NotEmpty( s.App.State.Selection );
        if ( handle is not null )
        {
            DoubleClickPairingTests.AssertHandleUnder( s, handle, point.X, point.Y );
        }

        s
            .Press( point.X, point.Y )
            .Move( point.X + 40, point.Y + 30 )
            .Move( point.X, point.Y )
            .Release( );

        Assert.DoesNotContain( surface, s.Surfaces );
        s
            .Press( point.X, point.Y )
            .Release( );

        Assert.DoesNotContain( surface, s.Surfaces );
    }
}
