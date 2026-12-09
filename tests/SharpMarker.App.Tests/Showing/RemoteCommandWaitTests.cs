using System.Text.Json;
using SharpMarker.App;
using SharpMarker.Config;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Localization;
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


        Assert.Null( wait.Result( UiText.English ) );
        history[1] = Entry( id, ActivityState.Failed ) with { Reason = "Permission refused" };
        var reply = wait.Result( UiText.English );

        Assert.Equal( RemoteReplyCode.Refused, reply!.Code );
        Assert.Equal( "Permission refused", reply.Message );
    }

    private static ActivityEntry Entry( OperationId id, ActivityState state ) => new( id, null, "", DateTimeOffset.UnixEpoch, 0 ) { State = state };

    [Fact]
    public void WaitFormatsWorkerFeedbackInTheReplyLanguage( )
    {
        var operation = new OperationId( 7 );
        var received = new RemoteAsked( new( RemoteRequestKind.Command, Wait: true, Language: "zh-CN" ), CancellationToken.None );
        var feedback = new FixedWorkerNotice( WorkerNoticeId.FrozenScreenMissing );
        var entry = Entry( operation, ActivityState.Failed ) with { Reason = feedback.Format( UiText.English ), Feedback = feedback };
        var wait = new RemoteCommandWait( received, [operation], _ => entry );

        var reply = wait.Result( received.ReplyText( UiText.English ) );

        Assert.Equal( feedback.Format( UiText.SimplifiedChinese ), reply!.Message );
    }

    [Fact]
    public void ACompletedProblemReportRepliesWithStatusAndMessage( )
    {
        var operation = new OperationId( 7 );
        var received = new RemoteAsked( new( RemoteRequestKind.Command, CommandNames.ReportProblem, Wait: true ), CancellationToken.None );
        var entry = Entry( operation, ActivityState.Done ) with { Reason = "Saved the report in /profile/problem-reports/sample" };
        var wait = new RemoteCommandWait( received, [operation], _ => entry );
        using var output = new StringWriter( );
        var text = CliText.For( "en" );

        var reply = Assert.IsType<RemoteCommandReply>( wait.Result( UiText.English ) );
        RemoteCommands.WriteReply( true, output, TextWriter.Null, reply, reply.Message ?? text.Captions[CliCaption.RemoteDone] );

        using var json = JsonDocument.Parse( output.ToString( ) );
        Assert.Equal( 1, json.RootElement.GetProperty( "version" ).GetInt32( ) );
        Assert.Equal( "done", json.RootElement.GetProperty( "code" ).GetString( ) );
        Assert.Equal( "Done.", json.RootElement.GetProperty( "message" ).GetString( ) );
        Assert.False( json.RootElement.TryGetProperty( "image", out _ ) );
        Assert.False( json.RootElement.TryGetProperty( "path", out _ ) );
        Assert.False( json.RootElement.TryGetProperty( "bundle", out _ ) );
    }
}
