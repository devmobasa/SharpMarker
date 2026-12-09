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

        var question = Ask( TestContext.Current.CancellationToken );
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

    private static RemoteAsked Ask( CancellationToken stop ) =>
        new( new( RemoteRequestKind.Question, Wait: true, Question: new( "Which button?", QuestionTarget.Screen, 1 ) ), stop );
}
