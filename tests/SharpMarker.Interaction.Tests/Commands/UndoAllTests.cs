using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>Wayscriber's Undo all and Redo all: every step of the scene at once, each moving to the other stack.</summary>
public sealed class UndoAllTests
{
    private static Scenario ThreeStrokes( ) => Scenario
        .StartCanvas( )
        .Press( 100, 100 )
        .Move( 200, 120 )
        .Release( )
        .Press( 100, 200 )
        .Move( 200, 220 )
        .Release( )
        .Press( 100, 300 )
        .Move( 200, 320 )
        .Release( );

    [Fact]
    public void UndoAllTakesBackEveryStepAndRedoBringsThemBackOneOrAll( )
    {
        var s = ThreeStrokes( );
        var drawn = s.Scene.Shapes;

        s.Command( CommandNames.UndoAll );
        Assert.Empty( s.Scene.Shapes );
        Assert.Equal( 0, s.UndoCount );
        Assert.Equal( 3, s.Session.Histories[s.Scene.Id].Redo.Length );

        s.Command( CommandNames.Redo );
        Assert.Equal( [drawn[0]], s.Scene.Shapes );

        s.Command( CommandNames.RedoAll );
        Assert.Equal( drawn, s.Scene.Shapes );
        Assert.Empty( s.Session.Histories[s.Scene.Id].Redo );
        Assert.Equal( 3, s.UndoCount );
    }

    [Fact]
    public void WithNothingToTakeBackTheyAreRefused( )
    {
        var s = Scenario
            .StartCanvas( )
            .Command( CommandNames.UndoAll );

        Assert.Equal( "Nothing to undo", s.App.State.Notices.Text );

        s.Command( CommandNames.RedoAll );
        Assert.Equal( "Nothing to redo", s.App.State.Notices.Text );
    }

    [Fact]
    public void ANewDrawingAfterUndoAllDropsTheStepsToRedo( )
    {
        var s = ThreeStrokes( )
            .Command( CommandNames.UndoAll )
            .Press( 300, 300 )
            .Move( 350, 350 )
            .Release( );

        Assert.Single( s.Scene.Shapes );
        Assert.Empty( s.Session.Histories[s.Scene.Id].Redo );
    }

    /// <summary>Switching to a board is not a page edit: Undo all takes back the drawing on the board's page and stays on the board.</summary>
    [Fact]
    public void UndoAllTakesBackTheDrawingButNotTheBoard( )
    {
        var s = Scenario
            .StartCanvas( )
            .Command( CommandNames.ToggleWhiteboard )
            .Press( 100, 100 )
            .Move( 200, 120 )
            .Release( )
            .Command( CommandNames.UndoAll );

        Assert.Equal( BoardId.Whiteboard, s.Scene.Board );
        Assert.Empty( s.Scene.Shapes );
        s.Command( CommandNames.RedoAll );
        Assert.Equal( BoardId.Whiteboard, s.Scene.Board );
        Assert.Single( s.Scene.Shapes );
    }

    [Fact]
    public void DuringAStrokeUndoAllCancelsTheStrokeFirst( )
    {
        var s = ThreeStrokes( )
            .Press( 300, 400 )
            .Move( 360, 420 )
            .Command( CommandNames.UndoAll )
            .Release( );

        Assert.Equal( 3, s.Scene.Shapes.Length );
        Assert.Equal( 3, s.UndoCount );
    }

    [Fact]
    public void EachSceneKeepsItsOwnHistory( )
    {
        var s = ThreeStrokes( )
            .Command( CommandNames.NewScene )
            .Press( 100, 100 )
            .Move( 200, 120 )
            .Release( )
            .Command( CommandNames.UndoAll )
            .Command( CommandNames.PreviousScene );

        Assert.Equal( 3, s.Scene.Shapes.Length );
    }

    [Fact]
    public void ThePaletteFindsThem( )
    {
        var s = ThreeStrokes( )
            .Command( CommandNames.OpenCommandPalette )
            .Text( "undo all" );

        var row = s
            .App.Build( )
            .First( node => node.Key.Owner == TestNodeNames.PaletteRow && node.Payload is WidgetVisual { Kind: WidgetKinds.Command } );

        s
            .Press( row.Bounds.Center.X, row.Bounds.Center.Y )
            .Release( );

        Assert.Empty( s.Scene.Shapes );
    }

    [Fact]
    public void TheDomainStepsThroughEveryStepAndKeepsThemInOrder( )
    {
        var s = ThreeStrokes( );
        var history = s.Session.Histories[s.Scene.Id];

        var undone = HistoryEdits.UndoAll( s.Session, s.Scene.Id, s.App.State.Kinds );
        Assert.True( undone.Success );
        var back = undone.Value.Histories[s.Scene.Id];
        Assert.Equal( history.Undo.Reverse( ), back.Redo );
        var redone = HistoryEdits.RedoAll( undone.Value, s.Scene.Id, s.App.State.Kinds );
        Assert.Equal( history.Undo, redone.Value.Histories[s.Scene.Id].Undo );
        Assert.Equal( EditRefusal.NoHistory, HistoryEdits.RedoAll( redone.Value, s.Scene.Id, s.App.State.Kinds )
            .Refusal );
    }
}
