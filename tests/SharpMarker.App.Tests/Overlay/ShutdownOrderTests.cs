using System.Diagnostics;
using SharpMarker.App;
using SharpMarker.Platform.Wayland;
using SharpMarker.TestSupport;

namespace SharpMarker.App.Tests;

[Collection( "Native overlay" )]
public sealed class ShutdownOrderTests
{
    private static readonly ShutdownStep[] ExpectedWithoutInstance =
    [
        ShutdownStep.StopShowing,
        ShutdownStep.UnmapOverlay,
        ShutdownStep.EndDesktop,
        ShutdownStep.ReleaseActivationSignal,
        ShutdownStep.CancelBackgroundWork,
        ShutdownStep.StopStyleWatcher,
        ShutdownStep.WaitForRecoveries,
        ShutdownStep.StopConfigurationWatcher,
        ShutdownStep.WaitForConfigurationWatcher,
        ShutdownStep.FinishWorkers,
        ShutdownStep.BackgroundJobs,
        ShutdownStep.FinishQuestions,
        ShutdownStep.EndRecording,
        ShutdownStep.FinishFrozenPngs,
        ShutdownStep.DrainBeforeSave,
        ShutdownStep.PrepareControllerShutdown,
        ShutdownStep.SaveSession,
        ShutdownStep.WaitForSettings,
        ShutdownStep.DrainAfterSave,
        ShutdownStep.FinishRemainingJobs,
        ShutdownStep.WaitForOpenFolder,
        ShutdownStep.WaitForActivationReply
    ];

    [Fact]
    public void NormalShutdownRunsEveryStepInOrder( )
    {
        using var daemon = new Daemon( );
        daemon.Completions.Post( new StopRequested( ) );

        var status = daemon.RunLoop( );

        Assert.Equal( 0, status );
        Assert.Equal( ExpectedWithoutInstance, daemon.Shutdown.Ran );
    }

    [Fact]
    public void ExceptionalLoopExitRunsEveryStepInOrder( )
    {
        using var daemon = new Daemon( );
        ShowingInternals.Field( daemon.Showing, "_createOverlay", new Func<WaylandRuntimeOptions, string?, string?, WaylandOverlayRuntime>( ( _, _, _ ) =>
        {
            throw new InvalidOperationException( "No overlay is made in this test." );
        } ) );

        using var lookup = new CancellationTokenSource( );
        ShowingInternals.Move( daemon.Showing, new ShowingState.FindingOutput( 1, lookup ) );
        daemon.Participants = [.. daemon.Participants, new FailingAfterStep( ( ) => daemon.Completions.Post( new FocusedOutputFound( 1, "TEST" ) ) )];

        var status = daemon.RunLoop( );

        Assert.Equal( 1, status );
        Assert.Equal( ExpectedWithoutInstance, daemon.Shutdown.Ran );
    }

    [Fact]
    public void FailingStepLeavesTheListCompleteAndIsNamedInTheLog( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-shutdown-order-" );
        var log = Path.Combine( root.FullName, "overlay.log" );
        try
        {
            int status;
            IReadOnlyList<ShutdownStep> ran;
            using ( var daemon = new Daemon( launch: ["--daemon", "--log-file", log] ) )
            {
                daemon.Workers.JoinAtShutdown( Task.FromException( new IOException( "The worker wait failed." ) ) );
                daemon.Completions.Post( new StopRequested( ) );

                status = daemon.RunLoop( );
                ran = [.. daemon.Shutdown.Ran];
            }

            var text = File.ReadAllText( log );

            Assert.Equal( 4, status );
            Assert.Equal( ExpectedWithoutInstance, ran );
            Assert.Contains( "Shutdown operation failed; remaining cleanup and final save will still be attempted. (FinishWorkers)",
                text, StringComparison.Ordinal );
        }
        finally
        {
            root.Delete( true );
        }
    }

    [Fact]
    public void HungUpdateFeedIsCancelledAtShutdownWithoutPostingAResult( )
    {
        var entered = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );
        var sawUpdateChecked = false;
        var tools = TestDesktopTools.Create( ) with
        {
            UpdateBundle = Path.GetTempPath( ),
            UpdateHttp = ( ) => new HttpClient( new HangingFeed( entered ) )
        };

        using var daemon = new Daemon( tools: tools );
        daemon.Participants = [new ResultSpy( result => sawUpdateChecked |= result is UpdateChecked ), .. daemon.Participants];
        daemon.CheckUpdates( manual: true );

        Assert.True( SpinWait.SpinUntil( ( ) => entered.Task.IsCompleted, TimeSpan.FromSeconds( 5 ) ) );

        daemon.Completions.Post( new StopRequested( ) );
        var started = Stopwatch.GetTimestamp( );
        var status = daemon.RunLoop( );
        var elapsed = Stopwatch.GetElapsedTime( started );

        Assert.Equal( 0, status );
        Assert.True( elapsed < TimeSpan.FromSeconds( 5 ), $"Shutdown took {elapsed}." );
        Assert.False( sawUpdateChecked );
        Assert.True( daemon.Desktop.CheckingUpdates );
    }

    private sealed class HangingFeed( TaskCompletionSource entered ) : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync( HttpRequestMessage request, CancellationToken cancellationToken )
        {
            entered.TrySetResult( );
            await Task.Delay( Timeout.InfiniteTimeSpan, cancellationToken );

            throw new UnreachableException( );
        }
    }

    private sealed class ResultSpy( Action<OwnerResult> seen ) : IOwnerParticipant
    {
        public bool TryAnswer( OwnerResult result )
        {
            seen( result );

            return false;
        }
    }

    private sealed class FailingAfterStep( Action action ) : IOwnerParticipant
    {
        public TimeSpan? NextDelay( ) => TimeSpan.Zero;

        public void AfterStep( )
        {
            action( );

            throw new InvalidOperationException( "The work after a step failed." );
        }
    }
}
