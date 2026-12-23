using SharpMarker.Domain;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Runtime.Host;
using SharpMarker.Services;
using SharpMarker.TestSupport;

namespace SharpMarker.App.Tests;

public sealed class QuestionRequestsTests
{
    [Theory]
    [InlineData( false, "Circle the button.", "Mark now", "Cancel", "2s left", "1s left" )]
    [InlineData( true, "请圈出按钮。", "开始标注", "取消", "剩余 2 秒", "剩余 1 秒" )]
    public void AHiddenQuestionShowsOnlyItsLocalizedChipAndPassesThroughOutsideIt( bool chinese, string prompt, string mark, string cancel,
        string first, string next )
    {
        var s = Scenario.Start( uiText: chinese ? UiText.SimplifiedChinese : UiText.English );
        s.App.DirectCapture = true;
        var time = new ManualTimeProvider( timers: ManualTimeProvider.TimerScheduling.Manual );
        var replies = new List<RemoteCommandReply>( );
        var before = s.App.PersistenceSnapshot;
        var requests = new QuestionRequests( s.App, time, static ( ) => { }, outcome => s.Effects.AddRange( outcome.Effects ),
            static _ => { }, null );
        var question = new RemoteCommandRequest( RemoteRequestKind.Question, Wait: true, Question: new( prompt, TimeoutSeconds: 2 ) );

        requests.Request( question, TestContext.Current.CancellationToken, replies.Add, remoteEnabled: true, wantsShowing: false, requestedText: null );
        requests.Advance( QuestionShowing.Ready, remoteEnabled: true );
        var nodes = s.App.Build( );

        var button = Assert.Single( nodes, node => node.Payload is WidgetVisual visual && visual.Label == mark );
        Assert.Contains( nodes, node => node.Payload is WidgetVisual visual && visual.Label == cancel );
        Assert.Contains( nodes, node => node.Payload is WidgetVisual visual && visual.Label == prompt );
        Assert.Contains( nodes, node => node.Payload is WidgetVisual visual && visual.Label == first );
        Assert.All( nodes, node => Assert.True( s.App.InputArea!.Value.Encloses( node.Bounds ) ) );
        Assert.True( s.App.PassingThrough );

        s.Press( 500, 400 ).Move( 550, 440 ).Release( ).Key( TestKeys.Enter ).Advance( 1000 );

        Assert.Same( before, s.App.PersistenceSnapshot );
        Assert.Contains( s.App.Build( ), node => node.Payload is WidgetVisual visual && visual.Label == next );
        Assert.Empty( s.Effects.OfType<CaptureBackground>( ) );
        Assert.Empty( replies );

        var point = button.Bounds.Center;
        s.Press( point.X, point.Y ).Release( );
        requests.Advance( QuestionShowing.Ready, remoteEnabled: true );

        Assert.True( Assert.Single( s.Effects.OfType<CaptureBackground>( ) ).RequireVerified );
        Assert.False( s.App.PassingThrough );
    }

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

    [Fact]
    public void TheToggleWaitsForItsSelectedOutputAndLeavesTheChipIfItCannotFindOne( )
    {
        var s = Scenario.Start( );
        s.App.DirectCapture = true;
        var requests = new QuestionRequests( s.App, new ManualTimeProvider( ), static ( ) => { }, outcome => s.Effects.AddRange( outcome.Effects ),
            static _ => { }, null );
        var question = new RemoteCommandRequest( RemoteRequestKind.Question, Wait: true, Question: new( "Which button?" ) );
        requests.Request( question, TestContext.Current.CancellationToken, _ => Assert.Fail( "The question must still be pending." ), remoteEnabled: true,
            wantsShowing: false, requestedText: null );

        Assert.True( requests.Mark( ) );
        requests.Advance( QuestionShowing.Ready, remoteEnabled: true, static _ => null );

        Assert.Empty( s.Effects.OfType<CaptureBackground>( ) );
        Assert.True( s.App.QuestionChipOnly );

        requests.Advance( QuestionShowing.Ready, remoteEnabled: true, static _ => false );

        Assert.Empty( s.Effects.OfType<CaptureBackground>( ) );
        Assert.Equal( s.App.UiText.Capture.QuestionChooseDisplay, requests.Pending!.Value.Refusal!( s.App.UiText ) );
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
