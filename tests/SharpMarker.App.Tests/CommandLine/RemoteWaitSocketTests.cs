using System.Runtime.Versioning;
using SharpMarker.App;
using SharpMarker.Services;

namespace SharpMarker.App.Tests;

[SupportedOSPlatform( "linux" )]
public sealed class RemoteWaitSocketTests : IDisposable
{
    private readonly CommandLineTests _cli = new( );

    public void Dispose( ) => _cli.Dispose( );

    [Fact( Timeout = 10_000 )]
    public async Task ADaemonControlStillAnswersWhileAnExternalCommandWaits( )
    {
        var stop = TestContext.Current.CancellationToken;
        using var holder = DaemonInstance.TryAcquire( _cli.Paths.StateDirectory, daemon: true );
        var sent = new TaskCompletionSource<RemoteCommandRequest>( TaskCreationOptions.RunContinuationsAsynchronously );
        var finish = new TaskCompletionSource<RemoteCommandReply>( TaskCreationOptions.RunContinuationsAsynchronously );
        holder!.RegisterDispatch( static ( _, _ ) => Task.FromResult( true ), TimeProvider.System, remote: ( request, _ ) =>
        {
            sent.TrySetResult( request );

            return finish.Task;
        } );

        var command = _cli.Run( "--do", "toggle_freeze", "--wait", "--json" );
        var request = await sent.Task.WaitAsync( stop );
        var toggle = await _cli.Run( "--toggle" );

        Assert.True( request.Wait );
        Assert.False( command.IsCompleted );
        Assert.Equal( 0, toggle.ExitCode );
        finish.TrySetResult( new( RemoteReplyCode.Refused, "Capture unavailable" ) );
        var result = await command;

        Assert.Equal( 1, result.ExitCode );
        Assert.Contains( "Capture unavailable", result.Output );
    }

    [Fact( Timeout = 10_000 )]
    public async Task StandaloneExitReturnsItsReplyAfterClosingTheEndpoint( )
    {
        var stop = TestContext.Current.CancellationToken;
        using var holder = DaemonInstance.TryAcquire( _cli.Paths.StateDirectory, daemon: false );
        using var owner = new DaemonControlTests.Daemon( launch: ["--active"] );
        ShowingInternals.Move( owner.Showing, new ShowingState.Open( null!, false ) );
        var arrived = new TaskCompletionSource<RemoteAsked>( TaskCreationOptions.RunContinuationsAsynchronously );
        holder!.RegisterDispatch( static ( _, _ ) => Task.FromResult( false ), TimeProvider.System, remote: ( request, deadline ) =>
        {
            var received = new RemoteAsked( request, deadline );
            arrived.TrySetResult( received );

            return received.Reply;
        } );

        var command = _cli.Run( "--do", "app.exit", "--json" );
        Assert.True( SpinWait.SpinUntil( ( ) => arrived.Task.IsCompletedSuccessfully, TimeSpan.FromSeconds( 3 ) ) );
        var received = await arrived.Task;
        owner.Handle( received );
        Assert.True( owner.Showing.Stopped );
        Assert.False( SpinWait.SpinUntil( ( ) => command.IsCompleted, TimeSpan.FromMilliseconds( 100 ) ) );

        holder.CloseActivation( );
        // Keep the rendering owner's disposal on its creating thread.
        Assert.True( SpinWait.SpinUntil( ( ) => command.IsCompleted, TimeSpan.FromSeconds( 3 ) ) );
        var result = await command.WaitAsync( stop );

        Assert.Equal( 0, result.ExitCode );
        Assert.Contains( "done", result.Output );
    }
}
