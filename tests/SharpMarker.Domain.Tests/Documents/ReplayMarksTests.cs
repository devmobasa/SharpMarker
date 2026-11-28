using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;

namespace SharpMarker.Domain.Tests;

/// <summary>A page's replay marks ride on its history steps: one of each, and never an end before its start.</summary>
public sealed class ReplayMarksTests
{
    private static readonly ShapeKindRegistry Kinds = KindCatalog.Create( );

    private static Session Add( Session session, int cap = HistoryEdits.DefaultSteps, string? squash = null )
    {
        var page = session.Document.Scenes[0];
        var shape = new RectangleShape
        {
            Id = ShapeId.New( ),
            Placement = new( new( page.Shapes.Length, 0 ), 0 ),
            Style = session.Tools.StyleFor( Tool.Pen ),
            Size = new( 10, 10 )
        };

        return HistoryEdits.Commit( session, page.Id, page with { Shapes = page.Shapes.Add( shape ) }, "Draw", Kinds, squash, cap ).Value;
    }

    private static Session Drawn( int steps )
    {
        var session = Session.Create( );
        for ( var index = 0; index < steps; index++ )
        {
            session = Add( session );
        }

        return session;
    }

    private static SceneHistory History( Session session ) => session.Histories[session.Document.ActiveScene];

    private static int[] Starts( Session session ) => Marked( History( session ), step => step.MarksStart );

    private static int[] Ends( Session session ) => Marked( History( session ), step => step.MarksEnd );

    private static int[] Marked( SceneHistory history, Func<HistoryStep, bool> mark ) => history
        .Undo.Select( ( step, index ) => (step, index) )
        .Where( item => mark( item.step ) )
        .Select( item => item.index )
        .ToArray( );

    [Fact]
    public void MarkingChangesNoDrawingAndAddsNoStep( )
    {
        var session = Drawn( 2 );

        var marked = ReplayMarks.SetStart( session, session.Document.ActiveScene );

        Assert.Same( session.Document, marked.Document );
        Assert.Equal( 2, History( marked ).Undo.Length );
        Assert.Equal( [1], Starts( marked ) );
    }

    [Fact]
    public void AMarkStaysOnItsStepThroughUndoAndRedo( )
    {
        var session = Drawn( 2 );
        var id = session.Document.ActiveScene;
        session = ReplayMarks.SetStart( session, id );

        session = HistoryEdits.Undo( session, id, Kinds ).Value;

        Assert.Empty( Starts( session ) );
        Assert.True( ReplayMarks.HasAny( History( session ) ) );

        session = HistoryEdits.Redo( session, id, Kinds ).Value;

        Assert.Equal( [1], Starts( session ) );
    }

    [Fact]
    public void ThereIsOneOfEachAndANewStartDropsAnEndAtOrBeforeIt( )
    {
        var session = Drawn( 1 );
        var id = session.Document.ActiveScene;
        session = ReplayMarks.SetStart( session, id );
        session = ReplayMarks.SetEnd( Add( session ), id );

        Assert.Equal( [0], Starts( session ) );
        Assert.Equal( [1], Ends( session ) );

        session = ReplayMarks.SetStart( Add( session ), id );

        Assert.Equal( [2], Starts( session ) );
        Assert.Empty( Ends( session ) );
    }

    [Fact]
    public void AnEndOnTheStepOfTheStartDropsTheStart( )
    {
        var session = Drawn( 1 );
        var id = session.Document.ActiveScene;

        session = ReplayMarks.SetEnd( ReplayMarks.SetStart( session, id ), id );

        Assert.Empty( Starts( session ) );
        Assert.Equal( [0], Ends( session ) );
    }

    [Fact]
    public void AMarkGoesWithItsStepOffTheUndoLimit( )
    {
        var session = Drawn( 2 );
        var id = session.Document.ActiveScene;
        session = ReplayMarks.SetEnd( session, id );

        var kept = Add( Add( session, cap: 3 ), cap: 2 );

        Assert.Equal( [0], Ends( Add( session, cap: 2 ) ) );
        Assert.False( ReplayMarks.HasAny( History( kept ) ) );
    }

    [Fact]
    public void AStepSquashedIntoAMarkedStepKeepsTheMark( )
    {
        var session = Add( Drawn( 1 ), squash: "nudge" );
        session = ReplayMarks.SetEnd( session, session.Document.ActiveScene );

        var squashed = Add( session, squash: "nudge" );

        Assert.Equal( 2, History( squashed ).Undo.Length );
        Assert.Equal( [1], Ends( squashed ) );
    }

    [Fact]
    public void ClearingRemovesBothAlsoFromUndoneSteps( )
    {
        var session = Drawn( 2 );
        var id = session.Document.ActiveScene;
        session = ReplayMarks.SetEnd( ReplayMarks.SetStart( Add( session ), id ), id );
        session = HistoryEdits.Undo( session, id, Kinds ).Value;

        var cleared = ReplayMarks.Clear( session, id );

        Assert.False( ReplayMarks.HasAny( History( cleared ) ) );
    }

    [Fact]
    public void WithNoStepsAStartHasNothingToStandOn( )
    {
        var session = Session.Create( );

        var marked = ReplayMarks.SetStart( session, session.Document.ActiveScene );

        Assert.False( ReplayMarks.HasAny( History( marked ) ) );
    }

    [Fact]
    public void ACommitKeepsTheTimeItIsGiven( )
    {
        var session = Session.Create( );
        var page = session.Document.Scenes[0];
        var shape = new RectangleShape
        {
            Id = ShapeId.New( ),
            Placement = default,
            Style = session.Tools.StyleFor( Tool.Pen ),
            Size = new( 10, 10 )
        };

        var made = HistoryEdits.Commit( session, page.Id, page with { Shapes = [shape] }, "Draw", Kinds, at: DateTimeOffset.UnixEpoch );

        Assert.Equal( DateTimeOffset.UnixEpoch, History( made.Value ).Undo[0].At );
    }
}
