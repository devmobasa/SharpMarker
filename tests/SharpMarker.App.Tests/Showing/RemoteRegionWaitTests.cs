using System.Runtime.Versioning;
using SharpMarker.App;
using SharpMarker.Config;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Services;

namespace SharpMarker.App.Tests;

[Collection( "Native overlay" )]
public sealed class RemoteRegionWaitTests
{
    [Theory]
    [InlineData( true, false )]
    [InlineData( false, false )]
    [InlineData( true, true )]
    public async Task AnAlreadyFrozenRegionWaitsForTheCaptureResult( bool succeeds, bool exits )
    {
        using var daemon = Open( standalone: exits );
        var freeze = daemon.Controller.ExecuteShortcut( CommandNames.ToggleFreeze );
        SupplyFreeze( daemon, Assert.Single( freeze.Effects.OfType<CaptureBackground>( ) ).Operation );
        var command = StartRegion( daemon );
        Assert.False( command.Reply.IsCompleted );

        var capture = ChooseRegion( daemon );
        daemon.Showing.AfterStep( );
        Assert.False( command.Reply.IsCompleted );

        var delivered = new OperationMessage( "Saved screenshot", Exit: exits );
        OperationCompletion<OperationMessage> result = succeeds ? delivered : new OperationFailure( "Delivery failed" );
        daemon.Run( daemon.Controller.Handle( new Completed( TimeProvider.System.GetTimestamp( ), capture.Operation, result ) ) );
        daemon.Showing.AfterStep( );

        Assert.True( command.Reply.IsCompletedSuccessfully );
        var reply = await command.Reply;
        Assert.Equal( succeeds ? RemoteReplyCode.Done : RemoteReplyCode.Refused, reply.Code );
        Assert.Equal( succeeds ? null : "Delivery failed", reply.Message );
        Assert.Equal( exits, daemon.Showing.Stopped );
        Assert.Equal( exits, reply.AfterEndpointClosed );
    }

    [Fact( Timeout = 10_000 )]
    [SupportedOSPlatform( "linux" )]
    public async Task AClipboardRegionRepliesAfterClosingTheStandaloneEndpoint( )
    {
        using var cli = new CommandLineTests( );
        using var holder = DaemonInstance.TryAcquire( cli.Paths.StateDirectory, daemon: false );
        using var owner = Open( standalone: true );
        var freeze = owner.Controller.ExecuteShortcut( CommandNames.ToggleFreeze );
        SupplyFreeze( owner, Assert.Single( freeze.Effects.OfType<CaptureBackground>( ) ).Operation );
        var arrived = new TaskCompletionSource<RemoteAsked>( TaskCreationOptions.RunContinuationsAsynchronously );
        holder!.RegisterDispatch( static ( _, _ ) => Task.FromResult( false ), TimeProvider.System, remote: ( request, deadline ) =>
        {
            var received = new RemoteAsked( request, deadline );
            arrived.TrySetResult( received );

            return received.Reply;
        } );

        var command = cli.Run( "--do", "capture_region", "--wait", "--json" );
        Assert.True( SpinWait.SpinUntil( ( ) => arrived.Task.IsCompletedSuccessfully, TimeSpan.FromSeconds( 3 ) ) );
        owner.Handle( await arrived.Task );
        var capture = ChooseRegion( owner );
        Assert.Equal( "clipboard", capture.Sink );
        OperationCompletion<OperationMessage> copied = new OperationMessage( "Copied", Exit: true );
        var completion = new Completed( TimeProvider.System.GetTimestamp( ), capture.Operation, copied );
        owner.Run( owner.Controller.Handle( completion ) );
        owner.Showing.AfterStep( );
        Assert.True( owner.Showing.Stopped );
        Assert.False( SpinWait.SpinUntil( ( ) => command.IsCompleted, TimeSpan.FromMilliseconds( 100 ) ) );

        holder.CloseActivation( );
        // Keep the rendering owner's disposal on its creating thread.
        Assert.True( SpinWait.SpinUntil( ( ) => command.IsCompleted, TimeSpan.FromSeconds( 3 ) ) );
        var result = await command;

        Assert.Equal( 0, result.ExitCode );
        Assert.Contains( "done", result.Output );
    }

    [Fact]
    public async Task EscapeAfterThePreparatoryFreezeRefusesTheWaitingCommand( )
    {
        using var daemon = Open( );
        var command = StartRegion( daemon );
        var freeze = daemon.Controller.State.Operations.LiveIn( OperationSlot.ZoomFreeze );
        Assert.NotNull( freeze );

        SupplyFreeze( daemon, freeze.Value );
        daemon.Showing.AfterStep( );
        Assert.False( command.Reply.IsCompleted );

        var cancelled = daemon.Controller.Handle( Key( KeyCode.Escape ) );
        daemon.Run( cancelled );
        daemon.Showing.AfterStep( );

        Assert.True( command.Reply.IsCompletedSuccessfully );
        Assert.Equal( RemoteReplyCode.Refused, (await command.Reply).Code );
    }

    private static DaemonControlTests.Daemon Open( bool standalone = false )
    {
        var daemon = new DaemonControlTests.Daemon( launch: standalone ? ["--active"] : ["--daemon"], prepare: ( _, store ) =>
            Assert.True( store.Save( new( )
            {
                Capture = new( ) { RegionReview = false, AllowPortalFallback = false, CopyToClipboard = true },
                Daemon = new( ) { Tray = false }
            } ).Success ) );

        // The owner treats the showing as open. The test supplies capture completions without a compositor.
        ShowingInternals.Move( daemon.Showing, new ShowingState.Open( null!, false ) );
        daemon.Controller.DirectCapture = true;

        return daemon;
    }

    private static RemoteAsked StartRegion( DaemonControlTests.Daemon daemon )
    {
        var command = new RemoteAsked( new( RemoteRequestKind.Command, "capture_region", Wait: true ), CancellationToken.None );
        daemon.Handle( command );

        return command;
    }

    private static CaptureScreen ChooseRegion( DaemonControlTests.Daemon daemon )
    {
        var chosen = daemon.Controller.Handle( Key( KeyCode.A, Modifiers.Ctrl ) );

        return Assert.Single( chosen.Effects.OfType<CaptureScreen>( ) );
    }

    private static KeyEvent Key( KeyCode key, Modifiers modifiers = Modifiers.None ) =>
        new( TimeProvider.System.GetTimestamp( ), key, "", true, false, modifiers );

    private static void SupplyFreeze( DaemonControlTests.Daemon daemon, OperationId id )
    {
        var controller = daemon.Controller;
        OperationCompletion<FrozenCaptured> frozen = new FrozenCaptured( controller.State.Scene.Id,
            new( new( new string( 'f', 64 ) ), true ), new byte[] { 1 } );

        controller.Handle( new Completed( TimeProvider.System.GetTimestamp( ), id, frozen ) );
        Assert.NotNull( controller.State.Viewport.Frozen );
    }
}
