using System.Runtime.Versioning;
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
}
