using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// Which two clicks make a double click. A first click that reveals a handle under the pointer, a resize, rotation, vertex or arrow end
/// handle of the object or of its group, still pairs with its second click, which holds still until it drags; anything the user does
/// between the two clicks parts them.
/// </summary>
public sealed class DoubleClickPairingTests
{
    /// <summary>The first click on a rectangle's top edge selects it and puts its top handle under the pointer.</summary>
    [Fact]
    public void AnEdgeTheFirstClickTurnsIntoAResizeHandleStillOpensProperties( )
    {
        var s = Rectangle( );
        var drawn = s.Scene.Shapes[0];

        s
            .Press( 200, 100 )
            .Release( );

        AssertHandleUnder( s, "n", 200, 100 );
        s
            .Press( 200, 100 )
            .Release( );

        Assert.Contains( TestSurfaceNames.Properties, s.Surfaces );
        Assert.Equal( drawn, s.Scene.Shapes[0] );
        Assert.Equal( 1, s.UndoCount );
    }

    [Fact]
    public void ADragFromTheHandleTheFirstClickRevealedStillResizes( )
    {
        var s = Rectangle( )
            .Press( 200, 100 )
            .Release( )
            .Press( 200, 100 )
            .Move( 200, 80 )
            .Move( 200, 60 )
            .Release( );

        Assert.DoesNotContain( TestSurfaceNames.Properties, s.Surfaces );
        Assert.Equal( 2, s.UndoCount );
    }

    /// <summary>Ink 50 pixels wide reaches the rotation handle, 24 pixels above the rectangle's frame.</summary>
    [Fact]
    public void ThickInkUnderTheRotationHandleStillOpensProperties( )
    {
        var s = Scenario
            .StartCanvas( new( ) { Drawing = new( ) { DefaultThickness = 50 } } )
            .Command( CommandNames.EnterRectangleMode )
            .Press( 200, 200 )
            .Move( 300, 300 )
            .Move( 400, 400 )
            .Release( )
            .Command( CommandNames.EnterSelectMode );

        var drawn = s.Scene.Shapes[0];

        s
            .Press( 300, 176 )
            .Release( );

        AssertHandleUnder( s, "rotate", 300, 176 );
        s
            .Press( 300, 176 )
            .Release( );

        Assert.Contains( TestSurfaceNames.Properties, s.Surfaces );
        Assert.Equal( drawn, s.Scene.Shapes[0] );
    }

    /// <summary>A click on a grouped rectangle selects the group, whose left handle lies on that rectangle's left edge.</summary>
    [Fact]
    public void AGroupsOutlineStillOpensPropertiesForTheGroup( )
    {
        var s = Scenario
            .StartCanvas( )
            .Command( CommandNames.EnterRectangleMode )
            .Press( 100, 200 )
            .Move( 200, 300 )
            .Release( )
            .Press( 300, 200 )
            .Move( 400, 300 )
            .Release( )
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects )
            .Command( CommandNames.GroupSelection )
            .Key( TestKeys.Escape );

        Assert.Empty( s.App.State.Selection );
        s
            .Press( 100, 250 )
            .Release( );

        AssertHandleUnder( s, "w", 100, 250 );
        s
            .Press( 100, 250 )
            .Release( );

        Assert.Contains( TestSurfaceNames.Properties, s.Surfaces );
        Assert.Equal( 2, s.App.State.Selection.Length );
    }

    [Fact]
    public void ATextBoxsEdgeStillOpensTheEditor( )
    {
        var s = Scenario
            .StartCanvas( )
            .Command( CommandNames.EnterTextMode )
            .Press( 200, 200 )
            .Release( )
            .Text( "hello world" )
            .Key( TestKeys.Escape );

        AssertOpensAtRevealedHandle( s, "w", 200, 190, "text" );
    }

    [Fact]
    public void AStickyNotesEdgeStillOpensTheEditor( )
    {
        var s = Scenario
            .StartCanvas( )
            .Command( CommandNames.EnterStickyNoteMode )
            .Press( 200, 200 )
            .Release( )
            .Text( "note" )
            .Key( TestKeys.Escape );

        AssertOpensAtRevealedHandle( s, "w", 200, 240, "text" );
    }

    [Fact]
    public void AnImagesEdgeStillOpensTheCrop( )
    {
        var s = Scenario.StartCanvas( session: ImageEditingTests.ImageSession( ) );

        AssertOpensAtRevealedHandle( s, "n", 400, 250, "image-crop" );
    }

    [Fact]
    public void AnArrowsEndStillOpensPropertiesAndLeavesTheArrowAsItWas( )
    {
        var s = Scenario
            .StartCanvas( )
            .Command( CommandNames.EnterArrowMode )
            .Press( 200, 200 )
            .Move( 300, 250 )
            .Move( 400, 300 )
            .Release( );

        var drawn = s.Scene.Shapes[0];

        AssertOpensAtRevealedHandle( s, "start", 200, 200, "properties" );
        Assert.Equal( drawn, s.Scene.Shapes[0] );
    }

    /// <summary>
    /// A freeform polygon's vertex becomes a vertex handle once it is selected. An Alt+double-click there opens Properties too: the second
    /// click of a double click does not take Alt on a vertex as removing it.
    /// </summary>
    [Theory]
    [InlineData( Modifiers.None )]
    [InlineData( Modifiers.Alt )]
    public void APolygonsVertexStillOpensPropertiesAndKeepsTheVertex( Modifiers mods )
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

        if ( mods == Modifiers.None )
        {
            s.Command( CommandNames.EnterSelectMode );
        }

        s
            .Press( 450, 250, mods )
            .Release( mods );

        AssertHandleUnder( s, "vertex:1", 450, 250 );
        s
            .Press( 450, 250, mods )
            .Release( mods );

        Assert.Contains( TestSurfaceNames.Properties, s.Surfaces );
        Assert.Equal( 3, Assert.IsType<PolygonShape>( s.Scene.Shapes[0] )
            .Vertices.Length );

        Assert.Equal( 1, s.UndoCount );
    }

    /// <summary>
    /// Two Alt+clicks on one object with anything else between them are two first clicks: the second only selects. The stroke is the review's
    /// case: an Alt+click, a stroke elsewhere that ends the quick selection, and an Alt+click on the object again, all within 400 ms. The
    /// canvas menu is closed again before the second click, so that click reaches the canvas.
    /// </summary>
    [Theory]
    [InlineData( "key" )]
    [InlineData( "command" )]
    [InlineData( "tool" )]
    [InlineData( "stroke" )]
    [InlineData( "wheel" )]
    [InlineData( "menu" )]
    [InlineData( "pointer left" )]
    [InlineData( "focus" )]
    public void AnythingBetweenTwoClicksPartsThem( string between )
    {
        var s = Scenario
            .StartCanvas( )
            .Command( CommandNames.EnterRectangleMode )
            .Press( 100, 100 )
            .Move( 300, 300 )
            .Release( )
            .Command( CommandNames.EnterPenMode )
            .Press( 100, 150, Modifiers.Alt )
            .Release( Modifiers.Alt );

        Assert.Single( s.App.State.Selection );
        _ = between switch
        {
            "key" => s
                .Send( new KeyEvent( 0, ( KeyCode ) 0xffe1, "", true, false, Modifiers.Shift ) )
                .Send( new KeyEvent( 0, ( KeyCode ) 0xffe1, "", false, false, Modifiers.None ) ),
            "command" => s.Command( CommandNames.ToggleStatusBar ),
            "tool" => s.Command( CommandNames.EnterHighlighterMode ),
            "stroke" => s
                .Press( 500, 400 )
                .Move( 560, 450 )
                .Release( ),
            "wheel" => s.Scroll( 1 ),
            "menu" => s
                .Press( 600, 450, button: MouseButton.Right )
                .Release( button: MouseButton.Right )
                .Key( TestKeys.Escape ),
            "pointer left" => s.Send( new PointerLeft( 0 ) ),
            _ => s.Send( new FocusChanged( 0, true, true, false ) )
        };

        s
            .Press( 100, 150, Modifiers.Alt )
            .Release( Modifiers.Alt );

        Assert.DoesNotContain( TestSurfaceNames.Properties, s.Surfaces );
        Assert.Single( s.App.State.Selection );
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

    /// <summary>
    /// Double-clicks an object at a point on it that becomes a handle once the first click selects it, and checks what opens: the handle must
    /// be under the pointer for the case to mean anything.
    /// </summary>
    private static void AssertOpensAtRevealedHandle( Scenario s, string handle, float x, float y, string surface )
    {
        s
            .Command( CommandNames.EnterSelectMode )
            .Press( x, y )
            .Release( );

        AssertHandleUnder( s, handle, x, y );
        s
            .Press( x, y )
            .Release( );

        Assert.Contains( surface, s.Surfaces );
    }

    internal static void AssertHandleUnder( Scenario s, string handle, float x, float y )
    {
        var center = s
            .App.Build( )
            .Single( node => node.Key.Owner == "selection:" + handle ).Bounds.Center;

        Assert.InRange( (center - new Point2( x, y )).Length, 0, 1 );
    }
}
