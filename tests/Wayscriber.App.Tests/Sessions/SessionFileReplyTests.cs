using Wayscriber.App;
using Wayscriber.Config;
using Wayscriber.Domain;
using Wayscriber.Interaction.Operations;
using Wayscriber.Services;
using Wayscriber.Services.Persistence;
using Wayscriber.TestSupport;

namespace Wayscriber.App.Tests;

[Collection( "Native overlay" )]
public sealed class SessionFileReplyTests
{
    [Fact]
    public async Task OpeningALockedRecentSessionReportsTheFailureInBothLanguages( )
    {
        const string name = "Locked session";
        string path = "";
        using var owner = new Daemon( launch: ["--daemon", "--language=en"], prepare: ( paths, _ ) =>
        {
            Directory.CreateDirectory( paths.SessionsDirectory );
            path = Path.Combine( paths.SessionsDirectory, $"{name}.wayscriber" );
        }, files: FastLocks.Operations );
        using var store = new SessionStore( path );
        Assert.True( store.Save( Session.Create( ), 0 ).Success );
        using var held = store.TryAcquireOwnership( );
        Assert.NotNull( held );
        owner.Sessions.ConfigureSessionPanel( [new( name, path )] );
        ShowingInternals.Move( owner.Showing, new ShowingState.Open( null!, false ) );
        var request = new RemoteCommandRequest( RemoteRequestKind.Command, PaletteCommandNames.Session, name, Wait: true, Language: "zh-CN" );
        var command = new RemoteAsked( request, CancellationToken.None );

        owner.Handle( command );
        Assert.False( command.Reply.IsCompleted );
        var operation = owner.Controller.State.Operations.LiveIn( OperationSlot.SessionFile );
        Assert.NotNull( operation );
        owner.DrainUntil<ServiceCompleted>( completed => completed.Operation == operation.Value );
        owner.Showing.AfterStep( );

        Assert.True( command.Reply.IsCompletedSuccessfully );
        var reply = await command.Reply;
        Assert.Equal( RemoteReplyCode.Refused, reply.Code );
        Assert.Equal( "Session operation failed: the session is open in another instance", owner.Controller.State.Notices.Text );
        Assert.Equal( "会话操作失败：此会话已在另一个实例中打开", reply.Message );
    }
}
