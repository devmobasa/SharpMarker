using SharpMarker.App;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Operations;
using SharpMarker.Services;

namespace SharpMarker.App.Tests;

public sealed class RemoteCommandWaitTests
{
    [Fact]
    public void WaitReturnsTheResultOfTheOriginalOperation( )
    {
        var id = new OperationId( 7 );
        var recent = new OperationId( 8 );
        var received = new RemoteAsked( new( RemoteRequestKind.Command, Wait: true ), CancellationToken.None );
        ActivityEntry[] history = [Entry( recent, ActivityState.Done ), Entry( id, ActivityState.Running )];
        ActivityEntry? Find( OperationId operation ) => history.FirstOrDefault( entry => entry.Id == operation );
        var wait = new RemoteCommandWait( received, [id], Find );


        Assert.Null( wait.Result( "Cancelled" ) );
        history[1] = Entry( id, ActivityState.Failed ) with { Reason = "Permission refused" };
        var reply = wait.Result( "Cancelled" );

        Assert.Equal( RemoteReplyCode.Refused, reply!.Code );
        Assert.Equal( "Permission refused", reply.Message );
    }

    private static ActivityEntry Entry( OperationId id, ActivityState state ) => new( id, null, "", DateTimeOffset.UnixEpoch, 0 ) { State = state };
}
