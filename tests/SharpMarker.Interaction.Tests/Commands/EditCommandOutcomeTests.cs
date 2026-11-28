using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>Edit commands change the scene, the selection and history exactly as the inventory describes.</summary>
public sealed class EditCommandOutcomeTests
{
    [Fact]
    public void EClearsEveryEditableDrawingInOneUndoableStepAndKeepsLockedOnes( )
    {
        var s = ThreeRectangles( );
        var drawn = s.Scene.Shapes;
        SelectOnly( s, 0 )
            .RunById( CommandNames.LockSelection )
            .Key( TestKeys.Escape );

        var locked = s.Scene.Shapes[0];
        var undo = s.UndoCount;

        s.PressDefaultKey( CommandNames.ClearCanvas, "E" );

        Assert.Equal( [locked], s.Scene.Shapes );
        Assert.Equal( undo + 1, s.UndoCount );
        Assert.Equal( "Cleared 2 drawings · Ctrl+Z to undo", ResultButtonTests.Message( s ) );

        s.PressDefaultKey( CommandNames.Undo, "Ctrl+Z" );

        Assert.Equal( [locked, drawn[1], drawn[2]], s.Scene.Shapes );
    }

    [Fact]
    public void UndoThatWouldExceedTheImageBudgetKeepsTheSessionAndSaysWhy( )
    {
        var (session, _) = BudgetSessions.ClearedImageThenFullImport( KindCatalog.Create( ) );
        var s = Scenario.Start( session: session );
        var before = s.Session;

        s.PressDefaultKey( CommandNames.Undo, "Ctrl+Z" );

        Assert.Same( before, s.Session );
        Assert.Equal( "Undo would bring back more images than a session can hold; delete unneeded pages first", s.App.State.Notices.Text );
    }

    [Theory]
    [InlineData( "Ctrl+Shift+Z" )]
    [InlineData( "Ctrl+Y" )]
    public void CtrlZRemovesTheLastDrawingAndTheRedoKeyRestoresTheSameObject( string redo )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.EnterRectangleMode )
            .Press( 200, 200 )
            .Move( 300, 250 )
            .Release( );

        var drawn = Assert.Single( s.Scene.Shapes );

        s.PressDefaultKey( CommandNames.Undo, "Ctrl+Z" );

        Assert.Empty( s.Scene.Shapes );

        s.PressDefaultKey( CommandNames.Redo, redo );

        Assert.Equal( drawn, Assert.Single( s.Scene.Shapes ) );
    }

    [Fact]
    public void CtrlZUndoesANudgeAndCtrlYAppliesItAgain( )
    {
        var s = SelectOnly( ThreeRectangles( ), 0 );
        var before = s.Scene.Shapes[0].Placement.Origin;
        s.Key( TestKeys.ShiftArrowRight );
        var after = s.Scene.Shapes[0].Placement.Origin;
        Assert.NotEqual( before, after );

        s.PressDefaultKey( CommandNames.Undo, "Ctrl+Z" );

        Assert.Equal( before, s.Scene.Shapes[0].Placement.Origin );

        s.PressDefaultKey( CommandNames.Redo, "Ctrl+Y" );

        Assert.Equal( after, s.Scene.Shapes[0].Placement.Origin );
    }

    [Fact]
    public void CtrlASelectsEveryObjectIncludingLockedOnesOnlyWithTheSelectTool( )
    {
        var s = ThreeRectangles( );
        SelectOnly( s, 2 )
            .RunById( CommandNames.LockSelection )
            .Key( TestKeys.Escape );

        s.PressDefaultKey( CommandNames.SelectAllObjects, "Ctrl+A" );

        Assert.Equal( Names( s.Scene.Shapes.Select( shape => shape.Id ) ), Names( s.App.State.Selection ) );

        s
            .Key( TestKeys.Escape )
            .Command( CommandNames.EnterPenMode )
            .PressDefaultKey( CommandNames.SelectAllObjects, "Ctrl+A" );

        Assert.Empty( s.App.State.Selection );
    }

    [Theory]
    [InlineData( CommandNames.SelectNextObject, TestKeys.Tab, new[] { 0, 1, 2, 0 } )]
    [InlineData( CommandNames.SelectPreviousObject, TestKeys.ShiftTab, new[] { 2, 1, 0, 2 } )]
    public void SelectionCycleKeySelectsOneObjectAtATimeInDrawOrderAndWraps( string command, string key, int[] expected )
    {
        var s = ThreeRectangles( );
        var ids = s
            .Scene.Shapes.Select( shape => shape.Id )
            .ToArray( );

        foreach ( var index in expected )
        {
            s
                .PressDefaultKey( command, key )
                .Key( key, pressed: false );

            Assert.Equal( [ids[index]], s.App.State.Selection );
            Assert.Equal( ids[index], s.App.State.Primary );
        }
    }

    [Fact]
    public void DeleteRemovesOnlyTheSelectedObjectInOneUndoableStep( )
    {
        var s = SelectOnly( ThreeRectangles( ), 1 );
        var drawn = s.Scene.Shapes;
        var undo = s.UndoCount;

        s.PressDefaultKey( CommandNames.DeleteSelected, "Delete" );

        Assert.Equal( [drawn[0], drawn[2]], s.Scene.Shapes );
        Assert.Equal( undo + 1, s.UndoCount );

        s.Key( TestKeys.CtrlZ );

        Assert.Equal( drawn, s.Scene.Shapes );
    }

    [Fact]
    public void CtrlDCopiesTheSelectionTwelvePixelsDownRightAndSelectsTheCopies( )
    {
        var s = SelectOnly( ThreeRectangles( ), 0 );
        var top = s.Scene.Shapes[0].Placement.Origin;
        s
            .Press( 350, 100, Modifiers.Shift )
            .Release( Modifiers.Shift );

        var drawn = s.Scene.Shapes;

        s.PressDefaultKey( CommandNames.DuplicateSelected, "Ctrl+D" );

        Assert.Equal( 5, s.Scene.Shapes.Length );
        Assert.Equal( drawn, s.Scene.Shapes.Take( 3 ) );
        var copies = s
            .Scene.Shapes.Skip( 3 )
            .ToArray( );

        Assert.Equal( Names( copies.Select( shape => shape.Id ) ), Names( s.App.State.Selection ) );
        Assert.DoesNotContain( copies, copy => drawn.Any( shape => shape.Id == copy.Id ) );
        Assert.Equal( new Point2( top.X + 12, top.Y + 12 ), copies[0].Placement.Origin );
        Assert.Equal( new Point2( drawn[1].Placement.Origin.X + 12, drawn[1].Placement.Origin.Y + 12 ), copies[1].Placement.Origin );
        Assert.Equal( (( RectangleShape ) drawn[0]).Size, (( RectangleShape ) copies[0]).Size );
    }

    [Theory]
    [InlineData( "Menu" )]
    [InlineData( "Shift+F10" )]
    public void ContextKeyOpensPropertiesForASelectionAndTheCanvasMenuWithoutOne( string key )
    {
        var s = SelectOnly( ThreeRectangles( ), 0 );

        s.PressDefaultKey( CommandNames.OpenSelectionProperties, key );

        Assert.Contains( TestSurfaceNames.Properties, s.Surfaces );
        Assert.DoesNotContain( TestSurfaceNames.Menu, s.Surfaces );

        s
            .Key( TestKeys.Escape )
            .Key( TestKeys.Escape );

        Assert.Empty( s.App.State.Selection );

        s.PressDefaultKey( CommandNames.OpenSelectionProperties, key );

        Assert.Contains( TestSurfaceNames.Menu, s.Surfaces );
        Assert.DoesNotContain( TestSurfaceNames.Properties, s.Surfaces );
    }

    [Theory]
    [InlineData( "nudge_selection_up", "ArrowUp", 0, -1 )]
    [InlineData( CommandNames.NudgeSelectionUp, "Shift+ArrowUp", 0, -10 )]
    [InlineData( CommandNames.NudgeSelectionDown, "ArrowDown", 0, 1 )]
    [InlineData( CommandNames.NudgeSelectionDown, "Shift+ArrowDown", 0, 10 )]
    [InlineData( CommandNames.NudgeSelectionLeft, "ArrowLeft", -1, 0 )]
    [InlineData( CommandNames.NudgeSelectionLeft, "Shift+ArrowLeft", -10, 0 )]
    [InlineData( CommandNames.NudgeSelectionRight, "ArrowRight", 1, 0 )]
    [InlineData( CommandNames.NudgeSelectionRight, "Shift+ArrowRight", 10, 0 )]
    public void ArrowKeyMovesOnlyTheSelectionByOnePixelOrTenWithShiftInOneStep( string command, string key, float dx, float dy )
    {
        var s = SelectOnly( ThreeRectangles( ), 1 );
        var drawn = s.Scene.Shapes;
        var undo = s.UndoCount;

        s.PressDefaultKey( command, key );

        var origin = drawn[1].Placement.Origin;
        Assert.Equal( new Point2( origin.X + dx, origin.Y + dy ), s.Scene.Shapes[1].Placement.Origin );
        Assert.Equal( drawn[0], s.Scene.Shapes[0] );
        Assert.Equal( drawn[2], s.Scene.Shapes[2] );
        Assert.Equal( undo + 1, s.UndoCount );
    }

    [Theory]
    [InlineData( CommandNames.BringSelectionForward, null, 0, "B,A,C" )]
    [InlineData( CommandNames.SendSelectionBackward, null, 2, "A,C,B" )]
    [InlineData( CommandNames.BringSelectionToFront, "]", 0, "B,C,A" )]
    [InlineData( CommandNames.SendSelectionToBack, "[", 2, "C,A,B" )]
    public void OrderCommandChangesTheZOrderOfTheSelection( string command, string? key, int selected, string expected )
    {
        var s = ThreeRectangles( );
        var names = new Dictionary<ShapeId, string> { [s.Scene.Shapes[0].Id] = "A", [s.Scene.Shapes[1].Id] = "B", [s.Scene.Shapes[2].Id] = "C" };
        var undo = s.UndoCount;

        SelectOnly( s, selected )
            .PressDefaultKeyOrRun( command, key );

        Assert.Equal( expected, string.Join( ",", s.Scene.Shapes.Select( shape => names[shape.Id] ) ) );
        Assert.Equal( undo + 1, s.UndoCount );
    }

    [Fact]
    public void GroupJoinsTheSelectionSoAClickSelectsBothAndUngroupSeparatesThem( )
    {
        var s = SelectOnly( ThreeRectangles( ), 0 );
        s
            .Press( 350, 100, Modifiers.Shift )
            .Release( Modifiers.Shift );

        s.RunById( CommandNames.GroupSelection );

        var group = s.Scene.Shapes[0].Group;
        Assert.NotNull( group );
        Assert.Equal( group, s.Scene.Shapes[1].Group );
        Assert.Null( s.Scene.Shapes[2].Group );

        SelectOnly( s.Key( TestKeys.Escape ), 0 );

        Assert.Equal( 2, s.App.State.Selection.Length );

        s.RunById( CommandNames.UngroupSelection );

        Assert.All( s.Scene.Shapes, shape => Assert.Null( shape.Group ) );

        SelectOnly( s.Key( TestKeys.Escape ), 0 );

        Assert.Equal( [s.Scene.Shapes[0].Id], s.App.State.Selection );
    }

    [Fact]
    public void LockProtectsTheSelectionFromDeletionAndUnlockMakesItEditableAgain( )
    {
        var s = SelectOnly( ThreeRectangles( ), 0 );
        var target = s.Scene.Shapes[0].Id;

        s.RunById( CommandNames.LockSelection );

        Assert.True( s.Scene.Shapes[0].Locked );

        s.Key( TestKeys.Delete );

        Assert.Equal( 3, s.Scene.Shapes.Length );
        Assert.Equal( "The selection is locked", s.App.State.Notices.Text );

        s.RunById( CommandNames.UnlockSelection );

        Assert.False( s.Scene.Shapes[0].Locked );

        s.Key( TestKeys.Delete );

        Assert.DoesNotContain( s.Scene.Shapes, shape => shape.Id == target );
    }

    [Fact]
    public void CtrlRRepeatsTheLastNudgeWithItsDistanceAsAnotherUndoStep( )
    {
        var s = SelectOnly( ThreeRectangles( ), 0 );
        var origin = s.Scene.Shapes[0].Placement.Origin;

        s.PressDefaultKey( CommandNames.RepeatLastObjectAction, "Ctrl+R" );

        Assert.Equal( origin, s.Scene.Shapes[0].Placement.Origin );
        Assert.Equal( "There is no repeatable object action for this selection.", s.App.State.Notices.Text );

        s.Key( TestKeys.ShiftArrowRight );
        var undo = s.UndoCount;

        s.PressDefaultKey( CommandNames.RepeatLastObjectAction, "Ctrl+R" );

        Assert.Equal( new Point2( origin.X + 20, origin.Y ), s.Scene.Shapes[0].Placement.Origin );
        Assert.Equal( undo + 1, s.UndoCount );
    }

    [Fact]
    public void EditSelectedTextReopensTheTextObjectAndEnterCommitsOneIdentityPreservingEdit( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.EnterTextMode )
            .Press( 200, 300 )
            .Release( )
            .Text( "draft" )
            .Key( TestKeys.Enter );

        var original = Assert.IsType<TextShape>( Assert.Single( s.Scene.Shapes ) );
        s
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects );

        var undo = s.UndoCount;

        s.RunById( CommandNames.EditSelectionText );

        Assert.Contains( TestSurfaceNames.Text, s.Surfaces );

        s
            .Text( " more" )
            .Key( TestKeys.Enter );

        var edited = Assert.IsType<TextShape>( Assert.Single( s.Scene.Shapes ) );
        Assert.Equal( original.Id, edited.Id );
        Assert.Equal( "draft more", edited.Text );
        Assert.Equal( undo + 1, s.UndoCount );
        Assert.DoesNotContain( TestSurfaceNames.Text, s.Surfaces );
    }

    // Three unfilled, non-overlapping rectangles A, B and C, drawn in that order, with the Select tool active.
    internal static Scenario ThreeRectangles( )
    {
        var s = Scenario
            .StartCanvas( )
            .Command( CommandNames.EnterRectangleMode );

        s
            .Press( 100, 100 )
            .Move( 200, 160 )
            .Release( );

        s
            .Press( 300, 100 )
            .Move( 400, 160 )
            .Release( );

        s
            .Press( 500, 100 )
            .Move( 600, 160 )
            .Release( );

        return s.Command( CommandNames.EnterSelectMode );
    }

    // Clicks the top edge of rectangle 0, 1 or 2 with the Select tool.
    internal static Scenario SelectOnly( Scenario s, int index )
    {
        var x = 150 + 200 * index;

        return s
            .Press( x, 100 )
            .Release( );
    }

    private static string[] Names( IEnumerable<ShapeId> ids ) =>
    [
        .. ids
            .Select( id => id.ToString( ) )
            .Order( StringComparer.Ordinal )
    ];
}
