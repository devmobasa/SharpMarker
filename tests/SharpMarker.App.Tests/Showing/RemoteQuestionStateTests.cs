using SharpMarker.Services;

namespace SharpMarker.App.Tests;

public sealed class RemoteQuestionStateTests
{
    [Fact]
    public void EachEventLeadsFromEachStateWhereTheTableSays( )
    {
        var request = new RemoteCommandRequest( RemoteRequestKind.Question, Wait: true, Question: new( "Which button?" ) );
        using var lease = new RemoteQuestionLease( request.Question!, default, TimeProvider.System, static ( ) => { } );
        var call = new QuestionCall( request, lease, static _ => { }, null );
        var immediate = call with { Request = request with { Question = request.Question! with { Now = true } } };
        var work = Task.FromResult( new RemoteCommandReply( RemoteReplyCode.Done ) );
        Func<SharpMarker.Interaction.Localization.UiText, string> busy = static text => text.AppNotices.OperationBusy;
        var idle = new RemoteQuestionState.Idle( );
        var pending = new RemoteQuestionState.Pending( call, true );
        var waiting = new RemoteQuestionState.Waiting( call, true );
        var waitingNow = new RemoteQuestionState.Waiting( immediate, true );
        var editing = new RemoteQuestionState.Editing( call, true, null! );
        var editingNow = new RemoteQuestionState.Editing( immediate, true, null! );
        var writing = new RemoteQuestionState.Writing( call, work );

        RemoteQuestionEvent[] changes =
        [
            new RemoteQuestionEvent.Requested( call, true ),
            new RemoteQuestionEvent.Requested( immediate, true ),
            new RemoteQuestionEvent.Marked( LocateOutput: true ),
            new RemoteQuestionEvent.AdmissionRefused( busy ),
            new RemoteQuestionEvent.Opened( null! ),
            new RemoteQuestionEvent.Submitted( work ),
            new RemoteQuestionEvent.ShowClaimed( ),
            new RemoteQuestionEvent.Ended( )
        ];

        (RemoteQuestionState Before, RemoteQuestionState[] After)[] rows =
        [
            (idle, [pending, waitingNow, idle, idle, idle, idle, idle, idle]),
            (pending, [pending, pending, waiting with { LocateOutput = true }, pending, pending, pending, pending with { HideAfter = false }, idle]),
            (waiting, [waiting, waiting, waiting, pending with { Refusal = busy }, editing, waiting, waiting with { HideAfter = false }, idle]),
            (waitingNow, [waitingNow, waitingNow, waitingNow, waitingNow, editingNow, waitingNow, waitingNow with { HideAfter = false }, idle]),
            (editing, [editing, editing, editing, editing, editing, writing, editing with { HideAfter = false }, idle]),
            (writing, [writing, writing, writing, writing, writing, writing, writing, idle])
        ];

        foreach ( var (before, expected) in rows )
        {
            for ( var index = 0; index < changes.Length; index++ )
            {
                Assert.Equal( expected[index], RemoteQuestionState.After( before, changes[index] ) );
            }
        }
    }
}
