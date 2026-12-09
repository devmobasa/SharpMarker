using System.Runtime.Versioning;
using System.Text.Json;
using SharpMarker.Config;
using SharpMarker.Config.Storage;
using SharpMarker.Domain;
using SharpMarker.Foundation;
using SharpMarker.Interaction.Runtime.Host;
using SharpMarker.Services;
using SharpMarker.Services.Capture;
using SharpMarker.TestSupport;

namespace SharpMarker.App.Tests;

[SupportedOSPlatform( "linux" )]
public sealed class RemoteQuestionSocketTests : IDisposable
{
    private static readonly TimeSpan OwnerWaitBudget = TimeSpan.FromSeconds( 10 );

    private readonly CommandLineTests _cli = new( );

    [Theory( Timeout = 10_000 )]
    [InlineData( true, RemoteReplyCode.Cancelled )]
    [InlineData( false, RemoteReplyCode.RemoteControlDisabled )]
    public async Task AnAcceptedQuestionReportsPendingOnceBeforeTheTerminalReply( bool enabled, RemoteReplyCode expected )
    {
        var stop = TestContext.Current.CancellationToken;
        var time = TimeProvider.System;
        var directory = _cli.Paths.StateDirectory;
        using var holder = DaemonInstance.TryAcquire( directory, daemon: true );
        var received = new TaskCompletionSource<(RemoteCommandRequest Request, CancellationToken Abandoned)>(
            TaskCreationOptions.RunContinuationsAsynchronously );
        var terminal = new TaskCompletionSource<RemoteCommandReply>( TaskCreationOptions.RunContinuationsAsynchronously );
        holder!.RegisterDispatch( static ( _, _ ) => Task.FromResult( true ), time, remote: ( request, abandoned ) =>
        {
            received.SetResult( (request, abandoned) );

            return terminal.Task;
        } );

        var waiting = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );
        var notices = 0;
        var spec = new RemoteQuestionSpec( "Which button?" ) { ReportPending = true };
        var request = new RemoteCommandRequest( RemoteRequestKind.Question, Wait: true, Question: spec );
        var reply = DaemonInstance.RequestRemoteAsync( directory, request, time, stop, ( ) =>
        {
            Interlocked.Increment( ref notices );
            waiting.TrySetResult( );
        } );
        var call = await received.Task.WaitAsync( stop );
        var requests = new QuestionRequests( Scenario.Start( ).App, time, static ( ) => { }, static _ => { }, static _ => { }, null );

        requests.Request( call.Request, call.Abandoned, terminal.SetResult, enabled, wantsShowing: true, requestedText: null );
        if ( enabled )
        {
            await waiting.Task.WaitAsync( stop );
            Assert.False( reply.IsCompleted );
            requests.CancelPending( );
        }

        Assert.Equal( expected, (await reply).Code );
        Assert.Equal( enabled ? 1 : 0, notices );
    }

    [Fact( Timeout = 10_000 )]
    public async Task AskWaitsOnTheExistingSocketAndDisconnectCancelsTheOwnersToken( )
    {
        var stop = TestContext.Current.CancellationToken;
        using var disconnected = CancellationTokenSource.CreateLinkedTokenSource( stop );
        using var holder = DaemonInstance.TryAcquire( _cli.Paths.StateDirectory, daemon: true );
        var started = new TaskCompletionSource<RemoteCommandRequest>( TaskCreationOptions.RunContinuationsAsynchronously );
        var released = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );
        holder!.RegisterDispatch( static ( _, _ ) => Task.FromResult( true ), TimeProvider.System, remote: async ( request, abandoned ) =>
        {
            using var registration = abandoned.Register( ( ) => released.TrySetResult( ) );
            started.TrySetResult( request );
            await released.Task.WaitAsync( stop );

            return new( RemoteReplyCode.Cancelled );
        } );

        var spec = new RemoteQuestionSpec( "Which button?", QuestionTarget.Window, 10 );
        var pending = DaemonInstance.RequestRemoteAsync( _cli.Paths.StateDirectory, new( RemoteRequestKind.Question, Wait: true, Question: spec ),
            TimeProvider.System, disconnected.Token );
        var request = await started.Task.WaitAsync( stop );

        Assert.Equal( spec, request.Question );
        Assert.False( pending.IsCompleted );
        await disconnected.CancelAsync( );
        await Assert.ThrowsAnyAsync<OperationCanceledException>( ( ) => pending );
        await released.Task.WaitAsync( stop );
    }

    [Fact( Timeout = 10_000 )]
    public async Task AQuestionCanReturnABundleDuringTheReplyGracePeriod( )
    {
        var stop = TestContext.Current.CancellationToken;
        var time = new ManualTimeProvider( timers: ManualTimeProvider.TimerScheduling.Manual );
        using var holder = DaemonInstance.TryAcquire( _cli.Paths.StateDirectory, daemon: true );
        var started = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );
        var published = new TaskCompletionSource<RemoteCommandReply>( TaskCreationOptions.RunContinuationsAsynchronously );
        holder!.RegisterDispatch( static ( _, _ ) => Task.FromResult( true ), TimeProvider.System, remote: ( _, abandoned ) =>
        {
            started.TrySetResult( );

            return published.Task.WaitAsync( abandoned );
        } );

        var spec = new RemoteQuestionSpec( "Which button?", TimeoutSeconds: 5 );
        var pending = DaemonInstance.RequestRemoteAsync( _cli.Paths.StateDirectory, new( RemoteRequestKind.Question, Wait: true, Question: spec ), time, stop );
        await started.Task.WaitAsync( stop );

        time.Advance( TimeSpan.FromSeconds( 5 ) );
        published.SetResult( new( RemoteReplyCode.Done ) );

        Assert.Equal( RemoteReplyCode.Done, (await pending).Code );
    }

    [Fact( Timeout = 10_000 )]
    public async Task AQuestionWithNoOwnerReplyEventuallyReturnsUnavailable( )
    {
        var stop = TestContext.Current.CancellationToken;
        var time = new ManualTimeProvider( timers: ManualTimeProvider.TimerScheduling.Manual );
        using var holder = DaemonInstance.TryAcquire( _cli.Paths.StateDirectory, daemon: true );
        var started = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );
        holder!.RegisterDispatch( static ( _, _ ) => Task.FromResult( true ), TimeProvider.System, remote: async ( _, abandoned ) =>
        {
            started.TrySetResult( );
            await Task.Delay( Timeout.InfiniteTimeSpan, abandoned );

            return new( RemoteReplyCode.Unavailable );
        } );

        var spec = new RemoteQuestionSpec( "Which button?", TimeoutSeconds: 5 );
        var pending = DaemonInstance.RequestRemoteAsync( _cli.Paths.StateDirectory, new( RemoteRequestKind.Question, Wait: true, Question: spec ), time, stop );
        await started.Task.WaitAsync( stop );
        time.Advance( TimeSpan.FromSeconds( 10 ) );

        Assert.Equal( RemoteReplyCode.Unavailable, (await pending).Code );
    }

    [Theory( Timeout = 10_000 )]
    [InlineData( false, RemoteReplyCode.Unavailable )]
    [InlineData( true, RemoteReplyCode.Done )]
    public async Task ShutdownAnswersTheLiveCallerFromTheBundleWriter( bool published, RemoteReplyCode expected )
    {
        var stop = TestContext.Current.CancellationToken;
        var time = TimeProvider.System;
        var directory = _cli.Paths.StateDirectory;
        using var holder = DaemonInstance.TryAcquire( directory, daemon: true );
        var received = new TaskCompletionSource<RemoteAsked>( TaskCreationOptions.RunContinuationsAsynchronously );
        holder!.RegisterDispatch( static ( _, _ ) => Task.FromResult( true ), time, remote: ( request, abandoned ) =>
        {
            var call = new RemoteAsked( request, abandoned );
            received.TrySetResult( call );

            return call.Reply;
        } );

        var spec = new RemoteQuestionSpec( "Which button?", Now: true );
        var pending = DaemonInstance.RequestRemoteAsync( directory, new( RemoteRequestKind.Question, Wait: true, Question: spec ), time, stop );
        var call = await received.Task.WaitAsync( stop );

        var closed = ShutdownDuringBundleWrite( holder, call, directory, published, stop );
        var reply = await pending.WaitAsync( stop );
        await closed.WaitAsync( stop );

        Assert.Equal( expected, reply.Code );
        AssertBundleAfterShutdown( directory, reply, published );
    }

    private static Task ShutdownDuringBundleWrite( DaemonInstance holder, RemoteAsked call, string directory, bool published, CancellationToken stop )
    {
        // Keep the native render context on its creating thread through shutdown and disposal, as RunOwned does.
        using var daemon = new DaemonControlTests.Daemon( );
        using var resume = new ManualResetEventSlim( );
        var time = TimeProvider.System;
        var positioned = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );
        var captures = Path.Combine( directory, "screenshots" );
        Task<RemoteCommandReply>? writing = null;
        var requests = new QuestionRequests( daemon.Controller, time, static ( ) => { }, daemon.Run, static _ => { },
            ( answer, prompt, text, lease ) =>
            {
                writing = Task.Run(
                    ( ) => PublishDuringShutdown( captures, answer, prompt, text.Capture, published, positioned, resume, lease, stop ), stop );

                return writing;
            } );
        ShowingInternals.Field( daemon.Showing, "_questions", requests );
        ShowingInternals.Move( daemon.Showing, new ShowingState.Open( null!, Finished: true ) );
        Freeze( daemon.Controller, time );

        daemon.Showing.RequestRemoteCommand( call );
        daemon.Showing.AfterStep( );
        daemon.Controller.Handle( new KeyEvent( time.GetTimestamp( ), KeyCode.Enter, "", true, false, Modifiers.None ) );
        daemon.Showing.AfterStep( );
        var writer = Assert.IsAssignableFrom<Task<RemoteCommandReply>>( writing );

        try
        {
            ShutdownWait.For( positioned.Task.WaitAsync( stop ), OwnerWaitBudget );
            daemon.Showing.Stop( );
            var closed = Assert.IsAssignableFrom<Task>( holder.StopActivation( ) );
            daemon.Showing.UnmapForShutdown( );

            Assert.False( call.Reply.IsCompleted );

            resume.Set( );
            ShutdownWait.For( writer.WaitAsync( stop ), OwnerWaitBudget );
            daemon.Showing.FinishQuestionsForShutdown( );

            return closed;
        }
        finally
        {
            resume.Set( );
        }
    }

    private static void Freeze( InteractionController controller, TimeProvider time )
    {
        controller.DirectCapture = true;
        var freeze = controller.Execute( CommandNames.ToggleFreeze );
        var capture = Assert.Single( freeze.Effects.OfType<CaptureBackground>( ) );
        var frozen = new FrozenCaptured( capture.Scene, new( new AssetId( new string( 'e', 64 ) ), true ), new byte[] { 1 } );
        controller.Handle( new Completed( time.GetTimestamp( ), capture.Operation, OperationCompletion.Of( frozen ) ) );
    }

    private static RemoteCommandReply PublishDuringShutdown( string captures, QuestionResult.Send answer, string prompt,
        SharpMarker.Interaction.Localization.CaptureText text, bool published, TaskCompletionSource positioned, ManualResetEventSlim resume,
        CancellationToken lease, CancellationToken stop )
    {
        var files = FileOperations.PrivateExports;
        var writer = new CaptureBundleWriter( TimeProvider.System.GetUtcNow( ), files with { WriteNewFile = WriteAndWaitBeforeMove } );
        var pixels = new RasterPixels( 1, 1, new byte[] { 0, 0, 0, 255 } );
        try
        {
            var bundle = writer.Save( captures, prompt, pixels, answer.Snapshot, answer.View, answer.Region, _ => null, text, lease );
            if ( published )
            {
                PauseWriter( );
            }

            return new( RemoteReplyCode.Done, Data: JsonSerializer.SerializeToElement( bundle, CliJson.Default.CaptureBundle ) );
        }
        catch ( OperationCanceledException ) when ( lease.IsCancellationRequested )
        {
            return new( RemoteReplyCode.Unavailable );
        }

        void WriteAndWaitBeforeMove( string path, Action<Stream> write )
        {
            files.WriteNewFile( path, write );
            if ( !published && Path.GetFileName( path ) == "ready" )
            {
                PauseWriter( );
            }
        }

        void PauseWriter( )
        {
            positioned.TrySetResult( );
            resume.Wait( stop );
        }
    }

    private static void AssertBundleAfterShutdown( string directory, RemoteCommandReply reply, bool published )
    {
        var entries = Directory
            .EnumerateFileSystemEntries( Path.Combine( directory, "capture-bundles" ) )
            .Where( path => Path.GetFileName( path ) != PathNames.Lock );
        if ( !published )
        {
            Assert.Empty( entries );

            return;
        }

        var bundle = Assert.IsType<CaptureBundle>( reply.Data!.Value.Deserialize( CliJson.Default.CaptureBundle ) );

        Assert.Equal( Assert.Single( entries ), bundle.Bundle );
        Assert.True( File.Exists( Path.Combine( bundle.Bundle, "ready" ) ) );
    }

    public void Dispose( ) => _cli.Dispose( );
}
