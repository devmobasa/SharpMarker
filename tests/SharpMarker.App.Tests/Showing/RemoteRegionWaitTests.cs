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
    [InlineData( true )]
    [InlineData( false )]
    public async Task AnAlreadyFrozenRegionWaitsForTheCaptureResult( bool succeeds )
    {
        using var daemon = Open( );
        var freeze = daemon.Controller.ExecuteShortcut( CommandNames.ToggleFreeze );
        SupplyFreeze( daemon, Assert.Single( freeze.Effects.OfType<CaptureBackground>( ) ).Operation );
        var command = StartRegion( daemon );
        Assert.False( command.Reply.IsCompleted );

        var chosen = daemon.Controller.Handle( Key( KeyCode.A, Modifiers.Ctrl ) );
        var capture = Assert.Single( chosen.Effects.OfType<CaptureScreen>( ) );
        daemon.Showing.AfterStep( );
        Assert.False( command.Reply.IsCompleted );

        OperationCompletion<OperationMessage> result = succeeds ? new OperationMessage( "Saved screenshot" ) : new OperationFailure( "Delivery failed" );
        daemon.Controller.Handle( new Completed( TimeProvider.System.GetTimestamp( ), capture.Operation, result ) );
        daemon.Showing.AfterStep( );

        Assert.True( command.Reply.IsCompletedSuccessfully );
        var reply = await command.Reply;
        Assert.Equal( succeeds ? RemoteReplyCode.Done : RemoteReplyCode.Refused, reply.Code );
        Assert.Equal( succeeds ? null : "Delivery failed", reply.Message );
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

    private static DaemonControlTests.Daemon Open( )
    {
        var daemon = new DaemonControlTests.Daemon( prepare: ( _, store ) =>
            Assert.True( store.Save( new( ) { Capture = new( ) { RegionReview = false, AllowPortalFallback = false }, Daemon = new( ) { Tray = false } } )
                .Success ) );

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
