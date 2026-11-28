using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// Wayscriber's quick select and double click. Alt+click selects the object under the pointer with any tool, which stays chosen, and the
/// tool's next press ends that selection; a double click opens any object: text for typing, an image for cropping, anything else in
/// Properties.
/// </summary>
public sealed class QuickSelectTests
{
    [Fact]
    public void AltClickSelectsTheObjectUnderThePointerAndKeepsTheTool( )
    {
        var s = Drawn( );
        var first = s.Scene.Shapes[0].Id;

        s
            .Press( 120, 130, Modifiers.Alt )
            .Release( Modifiers.Alt );

        Assert.Equal( first, Assert.Single( s.App.State.Selection ) );
        Assert.Equal( Tool.Pen, s.Session.Tools.CurrentTool );
        Assert.Equal( 2, s.Scene.Shapes.Length );
        Assert.Equal( 2, s.UndoCount );
    }

    [Fact]
    public void AltDragMovesTheObjectAndOnEmptyCanvasDrawsASelectionBox( )
    {
        var s = Drawn( );
        var before = s.Scene.Shapes[0];

        s
            .Press( 120, 130, Modifiers.Alt )
            .Move( 150, 190, Modifiers.Alt )
            .Release( Modifiers.Alt );

        Assert.Equal( 2, s.Scene.Shapes.Length );
        Assert.Equal( 3, s.UndoCount );
        Assert.NotEqual( before, s.Scene.Shapes[0] );

        s
            .Press( 80, 80, Modifiers.Alt )
            .Move( 260, 240, Modifiers.Alt )
            .Release( Modifiers.Alt );

        Assert.Equal( 2, s.App.State.Selection.Length );
        Assert.Equal( 2, s.Scene.Shapes.Length );
        Assert.Equal( Tool.Pen, s.Session.Tools.CurrentTool );
    }

    /// <summary>Alt wins over the Shift drag's Line, as in Wayscriber, and Shift adds to the selection as it does for Select.</summary>
    [Fact]
    public void AltWinsOverAModifierDragAndShiftAddsToTheSelection( )
    {
        var s = Drawn( )
            .Press( 120, 130, Modifiers.Alt )
            .Release( Modifiers.Alt )
            .Press( 180, 130, Modifiers.Alt | Modifiers.Shift )
            .Release( Modifiers.Alt | Modifiers.Shift );

        Assert.Equal( 2, s.App.State.Selection.Length );
        Assert.Equal( 2, s.Scene.Shapes.Length );
    }

    [Fact]
    public void TheToolsNextPressDrawsAndEndsTheQuickSelection( )
    {
        var s = Drawn( )
            .Press( 120, 130, Modifiers.Alt )
            .Release( Modifiers.Alt );

        Assert.Single( s.App.State.Selection );
        s
            .Press( 300, 300 )
            .Move( 340, 360 )
            .Release( );

        Assert.Empty( s.App.State.Selection );
        Assert.Equal( 3, s.Scene.Shapes.Length );
    }

    /// <summary>A quick selection takes the commands that act on a selection; choosing objects from the keyboard stays the Select tool's.</summary>
    [Fact]
    public void SelectionCommandsActOnAQuickSelection( )
    {
        var s = Drawn( )
            .Press( 120, 130, Modifiers.Alt )
            .Release( Modifiers.Alt );

        var before = s.Scene.Shapes[0];

        Assert.True( s.App.Availability( CommandNames.CopyShapes )
            .Available );

        Assert.Equal( "Choose the Select tool first", s.App.Availability( CommandNames.SelectAllObjects )
            .Text );

        s.Key( TestKeys.ArrowRight );
        Assert.NotEqual( before, s.Scene.Shapes[0] );
        Assert.Equal( 3, s.UndoCount );
        s.Key( TestKeys.Delete );
        Assert.Single( s.Scene.Shapes );
    }

    /// <summary>An unfinished freeform polygon keeps its clicks, Alt or not, so a point placed with Alt held is still a point.</summary>
    [Fact]
    public void AnUnfinishedPolygonKeepsItsClicksWithAltHeld( )
    {
        var s = Scenario
            .StartCanvas( )
            .Command( CommandNames.EnterFreeformPolygonMode )
            .Press( 300, 250 )
            .Release( )
            .Advance( 500 )
            .Press( 450, 250, Modifiers.Alt )
            .Release( Modifiers.Alt )
            .Advance( 500 )
            .Press( 450, 350 )
            .Release( )
            .Key( TestKeys.Enter );

        var polygon = Assert.IsType<PolygonShape>( Assert.Single( s.Scene.Shapes ) );
        Assert.Equal( 3, polygon.Vertices.Length );
        Assert.Empty( s.App.State.Selection );
    }

    [Fact]
    public void ADoubleClickOpensPropertiesForAnyObject( )
    {
        var s = Drawn( )
            .Command( CommandNames.EnterSelectMode )
            .Press( 120, 130 )
            .Release( )
            .Press( 120, 130 )
            .Release( );

        Assert.Contains( TestSurfaceNames.Properties, s.Surfaces );
        Assert.Equal( s.Scene.Shapes[0].Id, Assert.Single( s.App.State.Selection ) );
        Assert.Equal( 2, s.UndoCount );
    }

    [Fact]
    public void AnAltDoubleClickOpensPropertiesAndKeepsTheTool( )
    {
        var s = Drawn( )
            .Press( 180, 130, Modifiers.Alt )
            .Release( Modifiers.Alt )
            .Press( 180, 130, Modifiers.Alt )
            .Release( Modifiers.Alt );

        Assert.Contains( TestSurfaceNames.Properties, s.Surfaces );
        Assert.Equal( s.Scene.Shapes[1].Id, Assert.Single( s.App.State.Selection ) );
        Assert.Equal( Tool.Pen, s.Session.Tools.CurrentTool );
    }

    /// <summary>Shift keeps the rest of the selection, so their shared properties open together, as in Wayscriber.</summary>
    [Fact]
    public void AShiftDoubleClickOpensPropertiesForTheWholeSelection( )
    {
        var s = Drawn( )
            .Command( CommandNames.EnterSelectMode )
            .Press( 120, 130 )
            .Release( )
            .Press( 180, 130, Modifiers.Shift )
            .Release( Modifiers.Shift )
            .Press( 180, 130, Modifiers.Shift )
            .Release( Modifiers.Shift );

        Assert.Contains( TestSurfaceNames.Properties, s.Surfaces );
        Assert.Equal( 2, s.App.State.Selection.Length );

        s
            .Key( TestKeys.Escape )
            .Press( 120, 130, Modifiers.Shift )
            .Release( Modifiers.Shift )
            .Press( 120, 130, Modifiers.Shift )
            .Release( Modifiers.Shift );

        Assert.Equal( 2, s.App.State.Selection.Length );
    }

    [Fact]
    public void ClicksTooSlowOrTooFarApartAreNoDoubleClick( )
    {
        var s = Scenario
            .StartCanvas( )
            .Press( 100, 300 )
            .Move( 300, 300 )
            .Release( )
            .Command( CommandNames.EnterSelectMode );

        s
            .Press( 150, 300 )
            .Release( )
            .Wait( 401 )
            .Press( 150, 300 )
            .Release( )
            .Press( 157, 300 )
            .Release( );

        Assert.DoesNotContain( TestSurfaceNames.Properties, s.Surfaces );
        Assert.Single( s.App.State.Selection );
    }

    /// <summary>
    /// The second click opens its object at the release, as Wayscriber's, so a click and then a quick drag moves the whole selection; a drag
    /// is no click either, and the press after it starts afresh.
    /// </summary>
    [Fact]
    public void AClickAndThenAQuickDragMovesTheSelectionInsteadOfOpeningIt( )
    {
        var s = Drawn( )
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects )
            .Press( 120, 130 )
            .Release( )
            .Press( 120, 130 )
            .Move( 160, 190 )
            .Release( );

        Assert.DoesNotContain( TestSurfaceNames.Properties, s.Surfaces );
        Assert.Equal( 2, s.App.State.Selection.Length );
        Assert.Equal( 3, s.UndoCount );

        s
            .Press( 160, 190 )
            .Release( );

        Assert.DoesNotContain( TestSurfaceNames.Properties, s.Surfaces );
    }

    /// <summary>A locked image opens in Properties, where it can be unlocked; an editable one still crops.</summary>
    [Fact]
    public void ALockedImageOpensPropertiesWhereItCanBeUnlocked( )
    {
        var s = Scenario
            .StartCanvas( session: ImageEditingTests.ImageSession( ) )
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects )
            .Command( CommandNames.LockSelection )
            .Press( 400, 300 )
            .Release( )
            .Press( 400, 300 )
            .Release( );

        Assert.Contains( TestSurfaceNames.Properties, s.Surfaces );
        Assert.DoesNotContain( "image-crop", s.Surfaces );
    }

    /// <summary>Two strokes: the first from (100, 100) to (140, 160), the second 60 pixels to its right, drawn with the Pen.</summary>
    private static Scenario Drawn( )
    {
        var s = Scenario.StartCanvas( );
        for ( var index = 0; index < 2; index++ )
        {
            s
                .Press( 100 + index * 60, 100 )
                .Move( 140 + index * 60, 160 )
                .Release( );
        }

        Assert.Equal( 2, s.Scene.Shapes.Length );

        return s;
    }
}
