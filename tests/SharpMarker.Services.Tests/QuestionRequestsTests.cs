using SharpMarker.Domain;
using SharpMarker.Interaction.Runtime.Host;
using SharpMarker.TestSupport;

namespace SharpMarker.Services.Tests;

public sealed class QuestionRequestsTests
{
    [Fact]
    public void AQuestionWaitsWithoutCapturingAndCanRetryAfterAdmissionRefuses( )
    {
        var s = Scenario.Start( );
        s.App.DirectCapture = true;
        var time = new ManualTimeProvider( );
        var replies = new List<RemoteCommandReply>( );
        var before = s.App.PersistenceSnapshot;
        var requests = new QuestionRequests( s.App, time, static ( ) => { }, outcome => s.Effects.AddRange( outcome.Effects ),
            static _ => { }, null );
        var question = new RemoteCommandRequest( RemoteRequestKind.Question, Wait: true, Question: new( "Which button?" ) );

        requests.Request( question, TestContext.Current.CancellationToken, replies.Add, remoteEnabled: true, wantsShowing: true, requestedText: null );
        requests.Advance( QuestionShowing.Ready, remoteEnabled: true );

        Assert.Equal( "Which button?", requests.Pending!.Value.Text );
        Assert.Empty( s.Effects.OfType<CaptureBackground>( ) );
        Assert.Same( before, s.App.PersistenceSnapshot );

        s.Press( 500, 400 );
        Assert.True( requests.Mark( ) );
        requests.Advance( QuestionShowing.Ready, remoteEnabled: true );

        Assert.Equal( s.App.UiText.AppNotices.OperationBusy, requests.Pending!.Value.Refusal!( s.App.UiText ) );
        Assert.Empty( s.Effects.OfType<CaptureBackground>( ) );
        Assert.Empty( replies );

        s.Move( 530, 420 ).Release( );
        var drew = s.App.PersistenceSnapshot;
        Assert.True( requests.Mark( ) );
        requests.Advance( QuestionShowing.Ready, remoteEnabled: true );

        Assert.Null( requests.Pending );
        Assert.True( Assert.Single( s.Effects.OfType<CaptureBackground>( ) ).RequireVerified );
        Assert.Same( drew, s.App.PersistenceSnapshot );
    }

    [Theory]
    [InlineData( RemoteReplyCode.Cancelled )]
    [InlineData( RemoteReplyCode.TimedOut )]
    [InlineData( RemoteReplyCode.Unavailable )]
    public void AWaitingQuestionEndsWithoutCapturing( RemoteReplyCode expected )
    {
        var s = Scenario.Start( );
        s.App.DirectCapture = true;
        var time = new ManualTimeProvider( timers: ManualTimeProvider.TimerScheduling.Manual );
        using var caller = CancellationTokenSource.CreateLinkedTokenSource( TestContext.Current.CancellationToken );
        var replies = new List<RemoteCommandReply>( );
        var showing = new List<bool>( );
        var requests = new QuestionRequests( s.App, time, static ( ) => { }, outcome => s.Effects.AddRange( outcome.Effects ), showing.Add, null );
        var question = new RemoteCommandRequest( RemoteRequestKind.Question, Wait: true, Question: new( "Which button?", TimeoutSeconds: 1 ) );
        requests.Request( question, caller.Token, replies.Add, remoteEnabled: true, wantsShowing: false, requestedText: null );
        requests.Advance( QuestionShowing.Ready, remoteEnabled: true );

        switch ( expected )
        {
            case RemoteReplyCode.Cancelled:
                requests.CancelPending( );

                break;
            case RemoteReplyCode.TimedOut:
                time.Advance( TimeSpan.FromSeconds( 1 ) );

                break;
            case RemoteReplyCode.Unavailable:
                caller.Cancel( );

                break;
        }

        requests.Advance( QuestionShowing.Ready, remoteEnabled: true );

        Assert.Equal( expected, Assert.Single( replies ).Code );
        Assert.Equal( [true, false], showing );
        Assert.Null( requests.Pending );
        Assert.False( requests.Mark( ) );
        Assert.Empty( s.Effects.OfType<CaptureBackground>( ) );
    }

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

        var question = new RemoteCommandRequest( RemoteRequestKind.Question, Wait: true, Question: new( "Which button?", TimeoutSeconds: 1, Now: true ) );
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