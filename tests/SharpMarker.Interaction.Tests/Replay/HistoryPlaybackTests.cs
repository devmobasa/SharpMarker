using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// History playback at the configured pace. Replay drawing shows the drawing as it was made, as a view that never changes the session;
/// Undo all and Redo all step by step take the steps back or bring them back, and a fresh key, a click or a wheel turn stops them and is
/// taken by doing so. <see cref="ReplayPlayerTests"/> covers the player a replay opens in.
/// </summary>
public sealed class HistoryPlaybackTests
{
    /// <summary>Without strokes that grow, a step shows whole at its deadline, which is what these count.</summary>
    private static readonly AppConfig Unanimated = new( ) { Drawing = new( ) { ReplayAnimateStrokes = false } };

    [Fact]
    public void AReplayShowsTheDrawingFromItsFirstStepAtThePaceAndChangesNothing( )
    {
        var s = Drawn( 3 );
        var drawn = s.Session;

        s.Command( CommandNames.ReplayDrawing );

        Assert.Equal( 0, Shown( s ) );
        s.Advance( 599 );
        Assert.Equal( 0, Shown( s ) );
        s.Advance( 1 );
        Assert.Equal( 1, Shown( s ) );
        s
            .Advance( 600 )
            .Advance( 600 );

        Assert.Equal( 3, Shown( s ) );
        Assert.Same( drawn, s.Session );
    }

    /// <summary>The owner loop waits for each step's own deadline, as the overlay does, and the replay ends on time.</summary>
    [Fact]
    public void FollowingItsDeadlinesAReplayTakesOneWaitPerStep( )
    {
        var s = Drawn( 4, new( ) { Drawing = new( ) { ReplayStepMs = 250, ReplayAnimateStrokes = false } } )
            .Command( CommandNames.ReplayDrawing );

        var waited = 0;
        while ( s.App.NextDelay( ) is { } delay && waited < 5000 )
        {
            var wait = Math.Max( 1, ( int ) Math.Ceiling( delay.TotalMilliseconds ) );
            s.Advance( wait );
            waited += wait;
        }

        Assert.Equal( 4, Shown( s ) );
        Assert.InRange( waited, 4 * 250, 4 * 250 + 8 );
    }

    /// <summary>A real held command's repeats do not run during playback; its release still retires that held press.</summary>
    [Theory]
    [InlineData( CommandNames.ReplayDrawing, "edit.replay-drawing", 0, 1 )]
    [InlineData( CommandNames.UndoAllDelayed, "edit.undo-all-delayed", 3, 2 )]
    [InlineData( CommandNames.RedoAllDelayed, "edit.redo-all-delayed", 0, 1 )]
    public void HeldRepeatableKeysDoNotRunDuringPlaybackAndTheirReleasesStillReachTheRouter( string command, string id, int before, int after )
    {
        var config = Unanimated with { Keybindings = Unanimated.Keybindings.SetItem( new( id ), ["F12"] ) };
        var s = Drawn( 3, config );
        if ( command == CommandNames.RedoAllDelayed )
        {
            s.Command( CommandNames.UndoAll );
        }

        s.Key( "=" );
        var width = s.Session.Tools.Styles[Tool.Pen].Width;
        s
            .Key( TestKeys.F12 )
            .Key( TestKeys.F12, pressed: false );

        Assert.Equal( before, Shown( s ) );

        s.Key( "=", repeat: true );

        Assert.Equal( width, s.Session.Tools.Styles[Tool.Pen].Width );
        s.Advance( 600 );
        Assert.Equal( after, Shown( s ) );

        s
            .Key( "=", pressed: false )
            .Key( TestKeys.Escape )
            .Key( TestKeys.Escape, pressed: false )
            .Key( "=", repeat: true );

        Assert.Equal( width, s.Session.Tools.Styles[Tool.Pen].Width );
    }

    /// <summary>An autosave or a shutdown during a replay keeps the whole drawing: the replay never touched the session.</summary>
    [Fact]
    public void ASaveOrAShutdownDuringAReplayKeepsTheWholeDrawing( )
    {
        var s = Drawn( 3 )
            .Command( CommandNames.ReplayDrawing )
            .Advance( 600 );

        var scene = s.Scene.Id;

        s.Command( CommandNames.SaveSession );
        var saved = s
            .Effects.OfType<SaveSession>( )
            .Last( ).Snapshot;

        s.App.PrepareShutdown( );

        Assert.Equal( 3, saved.Document.Scenes.Single( candidate => candidate.Id == scene )
            .Shapes.Length );

        Assert.Equal( 3, s.Scene.Shapes.Length );
        Assert.Equal( 3, s.Session.Histories[scene].Undo.Length );
    }

    /// <summary>A paste that lands during a replay goes into the drawing as it is; the replay ends and shows it, and no step is lost.</summary>
    [Theory]
    [InlineData( 600 )]
    [InlineData( 5000 )]
    public void AnEditLandingDuringAReplayKeepsEveryStepAndEndsTheReplay( int stepMs )
    {
        var config = new AppConfig( ) { Drawing = new( ) { ReplayStepMs = stepMs, ReplayAnimateStrokes = false } };
        var s = Drawn( 3, config )
            .Command( CommandNames.PasteShapes );

        var paste = Assert.Single( s.Effects.OfType<ReadPaste>( ) );
        s
            .Command( CommandNames.ReplayDrawing )
            .Advance( stepMs );

        Assert.Equal( 1, Shown( s ) );

        s.Complete( paste, new PastedShapes( s.Scene.Id, [s.Scene.Shapes[0] with { Id = ShapeId.New( ) }], [], "shapes" ) );

        Assert.Equal( 4, Shown( s ) );
        Assert.Equal( 4, s.Session.Histories[s.Scene.Id].Undo.Length );
        s
            .Key( TestKeys.CtrlZ )
            .Key( TestKeys.CtrlZ, pressed: false );

        Assert.Equal( 3, Shown( s ) );
        Assert.Equal( 3, s.Session.Histories[s.Scene.Id].Undo.Length );
        Assert.Single( s.Session.Histories[s.Scene.Id].Redo );
        s.Advance( stepMs );
        Assert.Equal( 3, Shown( s ) );
    }

    /// <summary>An unfinished polygon is dropped when a playback starts, rather than taking its first step's place.</summary>
    [Fact]
    public void AnUnfinishedPolygonDoesNotStopAPlaybackFromRunning( )
    {
        var replay = Drawn( 2 )
            .Command( CommandNames.EnterFreeformPolygonMode )
            .Press( 500, 300 )
            .Release( )
            .Press( 600, 300 )
            .Release( );

        replay
            .Command( CommandNames.ReplayDrawing )
            .Advance( 600 )
            .Advance( 600 );

        Assert.Equal( 2, Shown( replay ) );

        var undo = Drawn( 2 )
            .Command( CommandNames.EnterFreeformPolygonMode )
            .Press( 500, 300 )
            .Release( )
            .Press( 600, 300 )
            .Release( );

        undo
            .Command( CommandNames.UndoAllDelayed )
            .Advance( 600 )
            .Advance( 600 );

        Assert.Equal( "Undo all finished", undo.App.State.Notices.Text );
        Assert.Empty( undo.Scene.Shapes );
    }

    /// <summary>
    /// A replay plays the drawing on the scene's background as it is now and leaves out the steps that only changed the background, so no
    /// frame flashes another board or uncovers the desktop.
    /// </summary>
    [Fact]
    public void AReplayKeepsTheScenesBackgroundAndLeavesOutStepsThatOnlyChangedIt( )
    {
        var s = Scenario.StartCanvas( Unanimated, session: BackgroundSteps( ) );

        s.Command( CommandNames.ReplayDrawing );

        Assert.True( s.App.IsOpaque );
        Assert.Contains( "Blackboard", Status( s ) );
        s.Advance( 600 );
        Assert.Equal( 1, Shown( s ) );
        Assert.Contains( "Blackboard", Status( s ) );
        s.Advance( 600 );
        Assert.Equal( 2, Shown( s ) );
    }

    /// <summary>A session reopened from its file has new copies of every shape; its background steps are still left out.</summary>
    [Fact]
    public void AReopenedSessionStillLeavesOutStepsThatOnlyChangedTheBackground( )
    {
        var drawn = BackgroundSteps( );
        var id = drawn.Document.ActiveScene;
        var history = drawn.Histories[id];

        static Scene Copied( Scene scene ) => scene with { Shapes = [.. scene.Shapes] };

        var reopened = drawn with
        {
            Histories = drawn.Histories.SetItem( id,
                history with { Undo = [.. history.Undo.Select( step => step with { Before = Copied( step.Before ), After = Copied( step.After ) } )] } )
        };

        var s = Scenario
            .StartCanvas( Unanimated, session: reopened )
            .Command( CommandNames.ReplayDrawing )
            .Advance( 600 )
            .Advance( 600 )
            .Advance( 600 );

        Assert.Equal( 2, Shown( s ) );
    }

    [Fact]
    public void StepsThatOnlyChangedTheBackgroundHaveNothingToReplay( )
    {
        var s = Scenario.StartCanvas( session: BackgroundSteps( drawn: false ) );

        s
            .Command( CommandNames.ReplayDrawing )
            .Advance( 2000 );

        Assert.Equal( "Nothing to replay: the steps only changed the background", s.App.State.Notices.Text );
    }

    [Fact]
    public void UndoAllAndRedoAllStepByStepGoOneWayEach( )
    {
        var s = Drawn( 2 )
            .Command( CommandNames.UndoAllDelayed );

        Assert.Equal( 2, s.Scene.Shapes.Length );
        s.Advance( 600 );
        Assert.Single( s.Scene.Shapes );
        s.Advance( 600 );
        Assert.Empty( s.Scene.Shapes );
        Assert.Equal( "Undo all finished", s.App.State.Notices.Text );

        s
            .Command( CommandNames.RedoAllDelayed )
            .Advance( 600 );

        Assert.Single( s.Scene.Shapes );
        s.Advance( 600 );
        Assert.Equal( 2, s.Scene.Shapes.Length );
        Assert.Equal( "Redo all finished", s.App.State.Notices.Text );
    }

    [Fact]
    public void UndoAllStepByStepStopsWhereItIs( )
    {
        var s = Drawn( 3 )
            .Command( CommandNames.UndoAllDelayed )
            .Advance( 600 );

        s
            .Key( TestKeys.Escape )
            .Advance( 2000 );

        Assert.Equal( "Playback stopped", s.App.State.Notices.Text );
        Assert.Equal( 2, s.Scene.Shapes.Length );
    }

    /// <summary>Undo all or Redo all step by step waits for an edit on its way, which would otherwise land between its steps.</summary>
    [Fact]
    public void UndoAllStepByStepWaitsForAPasteOnItsWay( )
    {
        var s = Drawn( 2 )
            .Command( CommandNames.PasteShapes );

        Assert.Equal( "Finish the current operation first", s.App.Availability( CommandNames.UndoAllDelayed )
            .Text );

        Assert.True( s.App.Availability( CommandNames.ReplayDrawing )
            .Available );
    }

    [Fact]
    public void LeavingTheSceneOrHidingEndsAReplay( )
    {
        var s = Drawn( 2 )
            .Command( CommandNames.ReplayDrawing );

        var scene = s.Scene.Id;
        s
            .Command( CommandNames.NewScene )
            .Advance( 2000 );

        Assert.Equal( 2, s.Session.Document.Scenes.Single( candidate => candidate.Id == scene )
            .Shapes.Length );

        Assert.Equal( 0, Shown( s ) );

        var hidden = Drawn( 2 )
            .Command( CommandNames.ReplayDrawing );

        hidden.App.Suspend( );
        hidden.Advance( 2000 );
        Assert.Equal( 2, Shown( hidden ) );
    }

    /// <summary>A replay plays what is drawn; steps undone before it stay to redo, and are not shown.</summary>
    [Fact]
    public void AReplayLeavesStepsUndoneBeforeItToRedo( )
    {
        var s = Drawn( 3 )
            .Command( CommandNames.Undo );

        s.Command( CommandNames.ReplayDrawing );
        s
            .Advance( 600 )
            .Advance( 600 )
            .Advance( 2000 );

        Assert.Equal( 2, Shown( s ) );
        Assert.Single( s.Session.Histories[s.Scene.Id].Redo );
    }

    /// <summary>Replay again while one plays starts over.</summary>
    [Fact]
    public void ReplayingDuringAReplayStartsOver( )
    {
        var s = Drawn( 3 )
            .Command( CommandNames.ReplayDrawing )
            .Advance( 600 );

        s.Command( CommandNames.ReplayDrawing );

        Assert.Equal( 0, Shown( s ) );
        s
            .Advance( 600 )
            .Advance( 600 )
            .Advance( 600 );

        Assert.Equal( 3, Shown( s ) );
    }

    [Fact]
    public void ThereIsNothingToReplayOnAnEmptyHistoryOrWhenEverythingIsUndone( )
    {
        var s = Scenario.StartCanvas( );

        Assert.False( s.App.Availability( CommandNames.ReplayDrawing )
            .Available );

        Assert.False( s.App.Availability( CommandNames.UndoAllDelayed )
            .Available );

        Assert.False( s.App.Availability( CommandNames.RedoAllDelayed )
            .Available );

        var undone = Drawn( 2 )
            .Command( CommandNames.UndoAll );

        Assert.Equal( "Nothing to replay", undone.App.Availability( CommandNames.ReplayDrawing )
            .Text );

        Assert.True( undone.App.Availability( CommandNames.RedoAllDelayed )
            .Available );
    }

    /// <summary>How many shapes the canvas draws, which a replay sets apart from the session's.</summary>
    private static int Shown( Scenario s ) => s
                                                  .App.Build( )
                                                  .Select( node => node.Payload )
                                                  .OfType<DocumentVisual>( )
                                                  .SingleOrDefault( )
                                                  ?.Nodes.Length ??
                                              0;

    private static string Status( Scenario s ) => Assert.Single( s
            .App.Build( )
            .Select( node => node.Payload )
            .OfType<StatusVisual>( ) ).Text;

    /// <summary>
    /// A Blackboard page given a picture after its first drawing that lost it again after the second: its history holds steps that only
    /// changed the background. Without drawings, it holds only those.
    /// </summary>
    private static Session BackgroundSteps( bool drawn = true )
    {
        var kinds = SharpMarker.Domain.Kinds.KindCatalog.Create( );
        var (session, picture) = Session
            .Create( start: BoardId.Blackboard )
            .WithPicture( );

        var s = Scenario.StartCanvas( session: session );
        if ( drawn )
        {
            s
                .Press( 100, 100 )
                .Move( 140, 160 )
                .Release( );
        }

        var pictured = DocumentEdits.SetBackground( s.Session, s.Scene.Id, picture, kinds ).Value;

        var t = Scenario.StartCanvas( session: pictured );
        if ( drawn )
        {
            t
                .Press( 200, 100 )
                .Move( 240, 160 )
                .Release( );
        }

        return DocumentEdits.SetBackground( t.Session, t.Scene.Id, new InheritBackground( ), kinds ).Value;
    }

    private static Scenario Drawn( int strokes, AppConfig? config = null )
    {
        var s = Scenario.StartCanvas( config ?? Unanimated );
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
