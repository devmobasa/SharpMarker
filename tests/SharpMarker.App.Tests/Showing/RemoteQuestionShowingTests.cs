using System.Reflection;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Runtime.Host;
using SharpMarker.Services;
using SharpMarker.TestSupport;

namespace SharpMarker.App.Tests;

[Collection( "Native overlay" )]
public sealed class RemoteQuestionShowingTests
{
    [Fact]
    public async Task RemoteControlOffDoesNotQueueAnOverlayForAQuestion( )
    {
        using var daemon = new DaemonControlTests.Daemon( prepare: ( _, store ) =>
            Assert.True( store.Save( new( ) { Daemon = new( ) { AllowRemoteControl = false, Tray = false } } ).Success ) );
        var question = Ask( TestContext.Current.CancellationToken );

        daemon.Handle( question );

        Assert.Equal( RemoteReplyCode.RemoteControlDisabled, (await question.Reply).Code );
        Assert.False( daemon.CurrentShowing.WantsShowing );
    }

    [Fact]
    public async Task ASecondQuestionIsRefusedWhileTheFirstWaitsForTheOverlay( )
    {
        using var daemon = new DaemonControlTests.Daemon( );
        var first = Ask( TestContext.Current.CancellationToken );
        var second = Ask( TestContext.Current.CancellationToken );

        daemon.Handle( first );
        daemon.Handle( second );

        Assert.False( first.Reply.IsCompleted );
        Assert.Equal( RemoteReplyCode.QuestionBusy, (await second.Reply).Code );
    }

    [Theory]
    [InlineData( "light_draw_toggle" )]
    [InlineData( "light_draw_on" )]
    [InlineData( "light_draw_off" )]
    [InlineData( "toggle_light_mode" )]
    public async Task DaemonControlAliasesReplyWithTheQuestionRefusal( string alias )
    {
        using var daemon = new DaemonControlTests.Daemon( );
        ShowingInternals.Move( daemon.Showing, new ShowingState.Open( null!, Finished: true ) );
        OpenQuestionOnFrozenDesktop( daemon );
        var received = new RemoteAsked( new( RemoteRequestKind.Command, alias, Wait: true ), TestContext.Current.CancellationToken );

        daemon.Handle( received );

        var reply = await received.Reply;
        Assert.Equal( RemoteReplyCode.Refused, reply.Code );
        Assert.Equal( daemon.Controller.UiText.Capture.QuestionFinishFirst, reply.Message );
    }

    [Fact]
    public void GlobalPassthroughKeepsTheOtherMonitorPassingThroughDuringAQuestion( )
    {
        using var daemon = new DaemonControlTests.Daemon( outputs: 2, prepare: ( _, store ) =>
        {
            var config = store.Load( ).Config;
            Assert.True( store.Save( config with { Overlay = config.Overlay with { UseSeveralMonitors = true } } ).Success );
        } );

        daemon.ShowThroughApplication( );
        daemon.PumpUntilShown( );
        var overlay = daemon.Overlay!;
        daemon.Handle( new PassthroughRequested( ) );
        Assert.True( daemon.Controller.Passthrough );
        overlay.FocusOutput( true );
        daemon.PumpUntil( ( ) => overlay.PassesThroughElsewhere );
        Assert.False( daemon.Controller.Passthrough );
        OpenQuestionOnFrozenDesktop( daemon );

        daemon.Handle( new PassthroughRequested( ) );

        Assert.True( overlay.PassesThroughElsewhere );
        Assert.False( daemon.Controller.Passthrough );
        Assert.Equal( daemon.Controller.UiText.Capture.QuestionFinishFirst, daemon.Controller.State.Notices.Text );
    }

    [Theory]
    [InlineData( true, RemoteReplyCode.TimedOut )]
    [InlineData( false, RemoteReplyCode.Unavailable )]
    public async Task TimeoutAndDisconnectDropAQuestionBeforeItsOverlayStarts( bool timedOut, RemoteReplyCode code )
    {
        var time = new ManualTimeProvider( timers: ManualTimeProvider.TimerScheduling.Manual );
        using var daemon = new DaemonControlTests.Daemon( time: time );
        using var stop = CancellationTokenSource.CreateLinkedTokenSource( TestContext.Current.CancellationToken );
        var question = Ask( stop.Token );
        daemon.Handle( question );

        if ( timedOut )
        {
            time.Advance( TimeSpan.FromSeconds( 1 ) );
        }
        else
        {
            stop.Cancel( );
        }

        using var socket = NativeEnvironmentVariable.Unset( "WAYLAND_SOCKET" );
        using var display = NativeEnvironmentVariable.Set( "WAYLAND_DISPLAY", Path.Combine( Path.GetTempPath( ), Guid.NewGuid( ).ToString( ) ) );
        daemon.Showing.AfterStep( );

        Assert.Equal( code, (await question.Reply).Code );
        Assert.False( daemon.CurrentShowing.WantsShowing );
        Assert.Null( daemon.Overlay );
    }

    [Fact]
    public async Task AnExplicitShowKeepsTheOverlayOpenAfterTheQuestionIsCanceled( )
    {
        var time = new ManualTimeProvider( timers: ManualTimeProvider.TimerScheduling.Manual );
        using var daemon = new DaemonControlTests.Daemon( time: time );
        daemon.Controller.DirectCapture = true;
        var freeze = daemon.Controller.Execute( CommandNames.ToggleFreeze );
        var capture = Assert.Single( freeze.Effects.OfType<CaptureBackground>( ) );
        var frozen = new FrozenCaptured( capture.Scene, new( new AssetId( new string( 'e', 64 ) ), true ), new byte[] { 1 } );
        daemon.Controller.Handle( new Completed( time.GetTimestamp( ), capture.Operation, OperationCompletion.Of( frozen ) ) );

        var question = Ask( TestContext.Current.CancellationToken, now: true );
        daemon.Handle( question );
        Assert.IsType<ShowingState.ShowQueued>( daemon.CurrentShowing );
        ShowingInternals.Move( daemon.Showing, new ShowingState.Open( null!, Finished: true ) );
        daemon.Showing.AfterStep( );

        daemon.Handle( new ShowRequested( ) );
        daemon.Controller.Handle( new KeyEvent( time.GetTimestamp( ), KeyCode.Escape, "", true, false, Modifiers.None ) );
        daemon.Showing.AfterStep( );

        Assert.Equal( RemoteReplyCode.Cancelled, (await question.Reply).Code );
        Assert.True( daemon.CurrentShowing.WantsShowing );
    }

    [Fact]
    public void AutomaticallyHidingForAQuestionKeepsTheToursHideStepPending( )
    {
        using var daemon = new DaemonControlTests.Daemon( language: "en" );
        daemon.Controller.ConfigureOnboarding( new( ) { Step = 4 } );
        ShowingInternals.Move( daemon.Showing, new ShowingState.Open( null!, Finished: true ) );

        daemon.Showing.SetQuestionShowing( show: false );
        daemon.Showing.AfterStep( );
        daemon.Controller.BeginOnboardingShowing( );

        Assert.False( daemon.CurrentShowing.WantsShowing );
        Assert.Contains( daemon.Controller.Build( ), node => node.Payload is TourCardVisual { Title: "Hide and come back" } );
    }

    [Fact]
    public async Task UnmappingForShutdownLetsTheWritingQuestionReturnItsResult( )
    {
        var stop = TestContext.Current.CancellationToken;
        var time = TimeProvider.System;
        using var daemon = new DaemonControlTests.Daemon( );
        var written = new TaskCompletionSource<RemoteCommandReply>( TaskCreationOptions.RunContinuationsAsynchronously );
        var workerStop = CancellationToken.None;
        var requests = new QuestionRequests( daemon.Controller, time, static ( ) => { }, daemon.Run, static _ => { }, ( _, _, _, lease ) =>
        {
            workerStop = lease;

            return written.Task;
        } );
        ShowingInternals.Field( daemon.Showing, "_questions", requests );
        ShowingInternals.Move( daemon.Showing, new ShowingState.Open( null!, Finished: true ) );
        daemon.Controller.DirectCapture = true;
        var freeze = daemon.Controller.Execute( CommandNames.ToggleFreeze );
        var capture = Assert.Single( freeze.Effects.OfType<CaptureBackground>( ) );
        var frozen = new FrozenCaptured( capture.Scene, new( new AssetId( new string( 'e', 64 ) ), true ), new byte[] { 1 } );
        daemon.Controller.Handle( new Completed( time.GetTimestamp( ), capture.Operation, OperationCompletion.Of( frozen ) ) );
        var question = new RemoteAsked( new( RemoteRequestKind.Question, Wait: true, Question: new( "Which button?", Now: true ) ), stop );
        daemon.Showing.RequestRemoteCommand( question );
        daemon.Showing.AfterStep( );
        daemon.Controller.Handle( new KeyEvent( time.GetTimestamp( ), KeyCode.Enter, "", true, false, Modifiers.None ) );
        daemon.Showing.AfterStep( );
        Assert.True( workerStop.CanBeCanceled );

        daemon.Showing.Stop( );
        daemon.Showing.UnmapForShutdown( );

        Assert.False( question.Reply.IsCompleted );
        Assert.True( workerStop.IsCancellationRequested );

        written.SetResult( new( RemoteReplyCode.Done ) );
        daemon.Showing.AfterStep( );

        Assert.Equal( RemoteReplyCode.Done, (await question.Reply.WaitAsync( stop )).Code );
    }

    [Fact]
    public async Task ShowRequestedAfterAFinishedQuestionShowsTheOverlayAndStaysIdle( )
    {
        var time = new ManualTimeProvider( timers: ManualTimeProvider.TimerScheduling.Manual );
        using var daemon = new DaemonControlTests.Daemon( time: time );
        daemon.Controller.DirectCapture = true;
        var freeze = daemon.Controller.Execute( CommandNames.ToggleFreeze );
        var capture = Assert.Single( freeze.Effects.OfType<CaptureBackground>( ) );
        var frozen = new FrozenCaptured( capture.Scene, new( new AssetId( new string( 'e', 64 ) ), true ), new byte[] { 1 } );
        daemon.Controller.Handle( new Completed( time.GetTimestamp( ), capture.Operation, OperationCompletion.Of( frozen ) ) );

        var question = Ask( TestContext.Current.CancellationToken, now: true );
        daemon.Handle( question );
        ShowingInternals.Move( daemon.Showing, new ShowingState.Open( null!, Finished: true ) );
        daemon.Showing.AfterStep( );

        daemon.Controller.Handle( new KeyEvent( time.GetTimestamp( ), KeyCode.Escape, "", true, false, Modifiers.None ) );
        daemon.Showing.AfterStep( );
        Assert.Equal( RemoteReplyCode.Cancelled, (await question.Reply).Code );

        ShowingInternals.Move( daemon.Showing, new ShowingState.Hidden( ) );
        var requests = QuestionRequestsOf( daemon );
        Assert.Equal( "Idle", QuestionStateName( requests ) );

        daemon.Handle( new ShowRequested( ) );

        Assert.True( daemon.CurrentShowing.WantsShowing );
        Assert.Equal( "Idle", QuestionStateName( requests ) );
    }

    [Fact]
    public async Task ShowRequestedDuringQuestionWritingShowsTheOverlayAndStaysWriting( )
    {
        var stop = TestContext.Current.CancellationToken;
        var time = TimeProvider.System;
        using var daemon = new DaemonControlTests.Daemon( );
        var written = new TaskCompletionSource<RemoteCommandReply>( TaskCreationOptions.RunContinuationsAsynchronously );
        var requests = new QuestionRequests( daemon.Controller, time, static ( ) => { }, daemon.Run, static _ => { }, ( _, _, _, _ ) => written.Task );
        ShowingInternals.Field( daemon.Showing, "_questions", requests );
        ShowingInternals.Move( daemon.Showing, new ShowingState.Open( null!, Finished: true ) );
        daemon.Controller.DirectCapture = true;
        var freeze = daemon.Controller.Execute( CommandNames.ToggleFreeze );
        var capture = Assert.Single( freeze.Effects.OfType<CaptureBackground>( ) );
        var frozen = new FrozenCaptured( capture.Scene, new( new AssetId( new string( 'e', 64 ) ), true ), new byte[] { 1 } );
        daemon.Controller.Handle( new Completed( time.GetTimestamp( ), capture.Operation, OperationCompletion.Of( frozen ) ) );

        var question = new RemoteAsked( new( RemoteRequestKind.Question, Wait: true, Question: new( "Which button?", Now: true ) ), stop );
        daemon.Showing.RequestRemoteCommand( question );
        daemon.Showing.AfterStep( );
        daemon.Controller.Handle( new KeyEvent( time.GetTimestamp( ), KeyCode.Enter, "", true, false, Modifiers.None ) );
        daemon.Showing.AfterStep( );
        Assert.Equal( "Writing", QuestionStateName( requests ) );

        ShowingInternals.Move( daemon.Showing, new ShowingState.Hidden( ) );
        daemon.Handle( new ShowRequested( ) );

        Assert.True( daemon.CurrentShowing.WantsShowing );
        Assert.Equal( "Writing", QuestionStateName( requests ) );

        written.SetResult( new( RemoteReplyCode.Done ) );
        daemon.Showing.AfterStep( );

        Assert.Equal( RemoteReplyCode.Done, (await question.Reply.WaitAsync( stop )).Code );
    }

    private static QuestionRequests QuestionRequestsOf( DaemonControlTests.Daemon daemon ) =>
        ( QuestionRequests ) typeof( ShowingLifecycle ).GetField( "_questions", BindingFlags.Instance | BindingFlags.NonPublic )!.GetValue( daemon.Showing )!;

    private static string QuestionStateName( QuestionRequests requests ) =>
        typeof( QuestionRequests ).GetField( "_question", BindingFlags.Instance | BindingFlags.NonPublic )!.GetValue( requests )!.GetType( ).Name;

    private static void OpenQuestionOnFrozenDesktop( DaemonControlTests.Daemon daemon )
    {
        var time = TimeProvider.System;
        daemon.Controller.DirectCapture = true;
        var freeze = daemon.Controller.Execute( CommandNames.ToggleFreeze );
        var capture = Assert.Single( freeze.Effects.OfType<CaptureBackground>( ) );
        var frozen = new FrozenCaptured( capture.Scene, new( new AssetId( new string( 'e', 64 ) ), true ), new byte[] { 1 } );
        daemon.Controller.Handle( new Completed( time.GetTimestamp( ), capture.Operation, OperationCompletion.Of( frozen ) ) );

        var question = Ask( TestContext.Current.CancellationToken, now: true );
        daemon.Handle( question );
        daemon.Showing.AfterStep( );

        Assert.False( question.Reply.IsCompleted );
        Assert.Equal( daemon.Controller.UiText.Capture.QuestionFinishFirst,
            daemon.Controller.Availability( CommandNames.TogglePassthrough ).Text );
    }

    private static RemoteAsked Ask( CancellationToken stop, bool now = false ) =>
        new( new( RemoteRequestKind.Question, Wait: true, Question: new( "Which button?", QuestionTarget.Screen, 1, now ) ), stop );
}
