using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Runtime.Host;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed partial class ScreenQuestionTests
{
    [Theory]
    [InlineData( QuestionTarget.Screen )]
    [InlineData( QuestionTarget.Region )]
    [InlineData( QuestionTarget.Window )]
    public void AClickOnAnotherMonitorLeavesAnOpenQuestionWhereItIs( QuestionTarget target )
    {
        var f = new MonitorPolicyFixture( size: QuestionMonitor );
        var question = Open( f.S, target );

        ClickOn( f, f.B );

        Assert.Null( question.Result );
        Assert.Same( f.A, f.Policy.Toolbar );
    }

    [Fact]
    public void AClickOnAnotherMonitorKeepsTheMarksOfAnOpenQuestion( )
    {
        var f = new MonitorPolicyFixture( size: QuestionMonitor );
        var question = Open( f.S, QuestionTarget.Screen );
        f.S.Press( 240, 220 ).Move( 290, 240 ).Release( );
        var mark = Assert.Single( f.S.Scene.Shapes );

        ClickOn( f, f.B );

        Assert.Null( question.Result );
        Assert.Same( f.A, f.Policy.Toolbar );
        Assert.Same( mark, Assert.Single( f.S.Scene.Shapes ) );

        f.S.Key( TestKeys.Enter );

        var sent = Assert.IsType<QuestionResult.Send>( question.Result );
        Assert.Equal( [mark.Id], sent.DrawingOrder );
    }

    /// <summary>The refused click is forgotten. A pointer that rests there starts its usual wait, and a new click moves the toolbar.</summary>
    [Fact]
    public void AfterAQuestionTheRefusedClickIsForgottenAndANewOneMovesTheToolbar( )
    {
        var f = new MonitorPolicyFixture( size: QuestionMonitor );
        var question = Open( f.S, QuestionTarget.Screen );
        ClickOn( f, f.B );

        f.S.Key( TestKeys.Escape );
        f.S.App.EndScreenQuestion( question );

        Turn( f, f.A );

        Assert.Same( f.A, f.Policy.Toolbar );
        Assert.Null( f.Policy.FollowDelay );

        Turn( f, f.B );

        Assert.Same( f.A, f.Policy.Toolbar );
        Assert.Equal( TimeSpan.FromMilliseconds( 500 ), f.Policy.FollowDelay );

        ClickOn( f, f.B );

        Assert.Same( f.B, f.Policy.Toolbar );
    }

    /// <summary>A paste on its way, which already kept the toolbar on its monitor, forgets a refused click in the same way.</summary>
    [Fact]
    public void AClickRefusedDuringAPasteDoesNotMoveTheToolbarLaterEither( )
    {
        var f = new MonitorPolicyFixture( size: QuestionMonitor );
        var paste = f.S.App.State.Operations.Admit( OperationSlot.ShapeClipboard, UiText.English.Operations );
        Assert.True( paste.Accepted );

        ClickOn( f, f.B );

        Assert.Same( f.A, f.Policy.Toolbar );

        f.S.App.State.Operations.Cancel( OperationSlot.ShapeClipboard );
        Assert.False( f.S.App.HoldsItsMonitor );

        Turn( f, f.A );

        Assert.Same( f.A, f.Policy.Toolbar );
        Assert.Null( f.Policy.FollowDelay );
    }

    /// <summary>Next and Previous monitor were refused during a question before a click was, and keep saying why.</summary>
    [Theory]
    [InlineData( true )]
    [InlineData( false )]
    public void NextAndPreviousMonitorStillSayToFinishTheQuestionFirst( bool next )
    {
        var f = new MonitorPolicyFixture( size: QuestionMonitor );
        var question = Open( f.S, QuestionTarget.Screen );

        var availability = f.S.App.OutputMoveAvailability( next );
        var moved = f.S.App.ExecuteOutputMove( next );

        Assert.Equal( f.S.App.UiText.Capture.QuestionFinishFirst, availability.Text );
        Assert.NotNull( moved.Refusal );
        Assert.Empty( moved.Effects );
        Assert.Null( question.Result );
    }

    private static readonly Size2 QuestionMonitor = new( 800, 600 );

    /// <summary>A click on another monitor that may not act there, and the turn after it with the pointer still on that monitor.</summary>
    private static void ClickOn( MonitorPolicyFixture f, StandInHost host )
    {
        Turn( f, host, clicked: true );
        Turn( f, host );
    }

    /// <summary>One turn of the display owner: it asks the policy where the toolbar goes, and moves it there as the overlay does.</summary>
    private static void Turn( MonitorPolicyFixture f, StandInHost pointed, bool clicked = false )
    {
        f.IsOutputBusy = f.S.App.HoldsItsMonitor;
        (StandInHost Host, bool Touched)? pressed = clicked ? (pointed, true) : null;
        if ( f.Policy.Follow( pointed, held: false, motions: 1, pressed ) is { } next )
        {
            f.S.App.PrepareToolbarMove( );
            f.Policy.MoveToolbarTo( next );
        }
    }
}
