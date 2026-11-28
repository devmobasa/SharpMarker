using SharpMarker.Config;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// Step undo and Step redo, Wayscriber's custom step undo and redo. They take back or bring back <c>drawing.customUndoSteps</c> or
/// <c>drawing.customRedoSteps</c> steps one at a time at the replay pace, take only the steps the history holds, and stop on a fresh key
/// as every playback does.
/// </summary>
public sealed class StepUndoTests
{
    [Fact]
    public void StepUndoAndStepRedoTakeTheirCountOneStepAtAPace( )
    {
        var s = Drawn( 4, new( ) { Drawing = new( ) { CustomUndoSteps = 2, CustomRedoSteps = 1 } } )
            .Command( CommandNames.CustomUndo );

        Assert.Equal( 4, s.Scene.Shapes.Length );
        Assert.Equal( "Undoing 0 of 2 · any key stops", s.App.State.Notices.Text );
        s.Advance( 600 );
        Assert.Equal( 3, s.Scene.Shapes.Length );
        Assert.Equal( "Undoing 1 of 2 · any key stops", s.App.State.Notices.Text );
        s.Advance( 600 );
        Assert.Equal( 2, s.Scene.Shapes.Length );
        Assert.Equal( "Step undo finished", s.App.State.Notices.Text );
        s.Advance( 2000 );
        Assert.Equal( 2, s.Scene.Shapes.Length );

        s
            .Command( CommandNames.CustomRedo )
            .Advance( 600 );

        Assert.Equal( 3, s.Scene.Shapes.Length );
        Assert.Equal( "Step redo finished", s.App.State.Notices.Text );
        Assert.Single( s.Session.Histories[s.Scene.Id].Redo );
    }

    /// <summary>At either end of the history they take only the steps there are, as Wayscriber's do, and with none they are refused as Undo is.</summary>
    [Fact]
    public void AtTheEndsOfTheHistoryTheyTakeOnlyTheStepsThereAre( )
    {
        var s = Drawn( 2 )
            .Command( CommandNames.CustomUndo );

        Assert.Equal( "Undoing 0 of 2 · any key stops", s.App.State.Notices.Text );
        s
            .Advance( 600 )
            .Advance( 600 );

        Assert.Empty( s.Scene.Shapes );
        Assert.Equal( "Step undo finished", s.App.State.Notices.Text );
        Assert.Equal( "Nothing to undo", s.App.Availability( CommandNames.CustomUndo )
            .Text );

        s.Command( CommandNames.CustomRedo );
        Assert.Equal( "Redoing 0 of 2 · any key stops", s.App.State.Notices.Text );
        s
            .Advance( 600 )
            .Advance( 600 );

        Assert.Equal( 2, s.Scene.Shapes.Length );
        Assert.Equal( "Nothing to redo", s.App.Availability( CommandNames.CustomRedo )
            .Text );

        var empty = Scenario.StartCanvas( );
        Assert.False( empty.App.Availability( CommandNames.CustomUndo )
            .Available );

        Assert.False( empty.App.Availability( CommandNames.CustomRedo )
            .Available );
    }

    [Fact]
    public void AFreshKeyStopsStepUndoWhereItIsAndAnEditOnItsWayHoldsItBack( )
    {
        var s = Drawn( 3 )
            .Command( CommandNames.CustomUndo )
            .Advance( 600 );

        s
            .Key( TestKeys.Escape )
            .Advance( 2000 );

        Assert.Equal( "Playback stopped", s.App.State.Notices.Text );
        Assert.Equal( 2, s.Scene.Shapes.Length );

        var pasting = Drawn( 2 )
            .Command( CommandNames.PasteShapes );

        Assert.Equal( "Finish the current operation first", pasting.App.Availability( CommandNames.CustomUndo )
            .Text );
    }

    /// <summary>A reloaded step count applies to the next Step undo.</summary>
    [Fact]
    public void AReloadedStepCountAppliesToTheNextStepUndo( )
    {
        var config = new AppConfig( );
        var s = Drawn( 4, config );

        s.App.ApplyConfiguration( config with { Drawing = config.Drawing with { CustomUndoSteps = 1 } } );
        s
            .Command( CommandNames.CustomUndo )
            .Advance( 600 )
            .Advance( 2000 );

        Assert.Equal( 3, s.Scene.Shapes.Length );
        Assert.Equal( "Step undo finished", s.App.State.Notices.Text );
    }

    [Fact]
    public void TheCommandsHaveWayscribersNamesNoDefaultKeysAndAreFoundInThePalette( )
    {
        var commands = Scenario
            .StartCanvas( ).App.Commands;

        Assert.Equal( "Step undo", commands.Get( CommandNames.CustomUndo )
            .Label );

        Assert.Equal( "Step redo", commands.Get( CommandNames.CustomRedo )
            .Label );

        Assert.Empty( commands.Get( CommandNames.CustomUndo )
            .Specification.DefaultBindings );

        Assert.Empty( commands.Get( CommandNames.CustomRedo )
            .Specification.DefaultBindings );

        Assert.Contains( commands.Get( CommandNames.CustomUndo ), commands.Search( "several steps" ) );
        Assert.Contains( commands.Get( CommandNames.CustomRedo ), commands.Search( "step redo" ) );
    }

    private static Scenario Drawn( int strokes, AppConfig? config = null )
    {
        var s = Scenario.StartCanvas( config );
        for ( var index = 0; index < strokes; index++ )
        {
            s
                .Press( 100 + index * 60, 100 )
                .Move( 140 + index * 60, 160 )
                .Release( );
        }

        Assert.Equal( strokes, s.Scene.Shapes.Length );

        return s;
    }
}
