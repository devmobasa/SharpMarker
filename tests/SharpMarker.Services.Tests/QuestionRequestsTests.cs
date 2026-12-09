using SharpMarker.Domain;
using SharpMarker.Interaction.Runtime.Host;
using SharpMarker.TestSupport;

namespace SharpMarker.Services.Tests;

public sealed class QuestionRequestsTests
{
    [Theory]
    [InlineData( RemoteReplyCode.Done, RemoteReplyCode.Done )]
    [InlineData( RemoteReplyCode.Unavailable, RemoteReplyCode.TimedOut )]
    public void TheHostRestoresTheCanvasAndResolvesPublicationAfterTheDeadline( RemoteReplyCode written, RemoteReplyCode expected )
    {
        var s = Scenario.Start( );
        s.App.DirectCapture = true;
        var before = s.App.PersistenceSnapshot;
        var time = new ManualTimeProvider( timers: ManualTimeProvider.TimerScheduling.Manual );
        var showing = new List<bool>( );
        var replies = new List<RemoteCommandReply>( );
        var work = new TaskCompletionSource<RemoteCommandReply>( TaskCreationOptions.RunContinuationsAsynchronously );
        var requests = new QuestionRequests( s.App, time, static ( ) => { }, outcome => s.Effects.AddRange( outcome.Effects ), showing.Add,
            ( _, _, _, _ ) => work.Task );

        var question = new RemoteCommandRequest( RemoteRequestKind.Question, Wait: true, Question: new( "Which button?", TimeoutSeconds: 1 ) );
        var stop = TestContext.Current.CancellationToken;

        requests.Request( question, stop, replies.Add, remoteEnabled: true, wantsShowing: false, requestedText: null );
        requests.Advance( QuestionShowing.Ready, remoteEnabled: true );

        var capture = Assert.Single( s.Effects.OfType<CaptureBackground>( ) );
        s.Complete( capture, new FrozenCaptured( capture.Scene, new( new AssetId( new string( 'e', 64 ) ), true ), new byte[] { 1 } ) );
        s.Key( TestKeys.Enter );
        requests.Advance( QuestionShowing.Ready, remoteEnabled: true );

        Assert.Equal( [true, false], showing );
        Assert.Same( before, s.App.PersistenceSnapshot );
        Assert.Null( s.App.State.Viewport.Frozen );

        time.Advance( TimeSpan.FromSeconds( 1 ) );
        requests.Advance( QuestionShowing.Hidden, remoteEnabled: true );

        Assert.Empty( replies );

        work.SetResult( new( written ) );
        requests.Advance( QuestionShowing.Hidden, remoteEnabled: true );

        Assert.Equal( expected, Assert.Single( replies ).Code );
    }
}
