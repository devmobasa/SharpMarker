using SharpMarker.Services;

namespace SharpMarker.App.Tests;

public sealed class RemoteQuestionStateTests
{
    [Fact]
    public void EachEventLeadsFromEachStateWhereTheTableSays( )
    {
        var request = new RemoteCommandRequest( RemoteRequestKind.Question, Wait: true, Question: new( "Which button?" ) );
        using var lease = new RemoteQuestionLease( request.Question!, default, TimeProvider.System, static ( ) => { } );
        var call = new QuestionCall( new( request, default ), lease );
        var work = Task.FromResult( new RemoteCommandReply( RemoteReplyCode.Done ) );
        var idle = new RemoteQuestionState.Idle( );
        var waiting = new RemoteQuestionState.Waiting( call, true );
        var editing = new RemoteQuestionState.Editing( call, true, null! );
        var writing = new RemoteQuestionState.Writing( call, work );

        RemoteQuestionEvent[] changes =
        [
            new RemoteQuestionEvent.Requested( call, true ),
            new RemoteQuestionEvent.Opened( null! ),
            new RemoteQuestionEvent.Submitted( work ),
            new RemoteQuestionEvent.ShowClaimed( ),
            new RemoteQuestionEvent.Ended( )
        ];

        (RemoteQuestionState Before, RemoteQuestionState[] After)[] rows =
        [
            (idle, [waiting, idle, idle, idle, idle]),
            (waiting, [waiting, editing, waiting, waiting with { HideAfter = false }, idle]),
            (editing, [editing, editing, writing, editing with { HideAfter = false }, idle]),
            (writing, [writing, writing, writing, writing, idle])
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
