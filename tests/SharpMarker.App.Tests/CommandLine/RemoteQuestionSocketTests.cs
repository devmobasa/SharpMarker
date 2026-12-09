using System.Runtime.Versioning;
using SharpMarker.Interaction.Runtime.Host;
using SharpMarker.Services;
using SharpMarker.TestSupport;

namespace SharpMarker.App.Tests;

[SupportedOSPlatform( "linux" )]
public sealed class RemoteQuestionSocketTests : IDisposable
{
    private readonly CommandLineTests _cli = new( );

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

    public void Dispose( ) => _cli.Dispose( );
}
