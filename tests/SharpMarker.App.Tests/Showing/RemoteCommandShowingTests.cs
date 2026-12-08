using SharpMarker.App;
using SharpMarker.Config;
using SharpMarker.Services;
using SharpMarker.Services.Diagnostics;

namespace SharpMarker.App.Tests;

[Collection( "Native overlay" )]
public sealed class RemoteCommandShowingTests
{
    [Fact]
    public async Task DisabledRemoteControlRefusesCommandsWithoutShowingAndKeepsReadsAndToggle( )
    {
        using var daemon = new DaemonControlTests.Daemon( prepare: ( _, store ) =>
            Assert.True( store.Save( new( ) { Daemon = new( ) { AllowRemoteControl = false, Tray = false } } ).Success ) );
        var command = new RemoteAsked( new( RemoteRequestKind.Command, CommandNames.ToggleFreeze ), CancellationToken.None );
        var listing = new RemoteAsked( new( RemoteRequestKind.ListCommands ), CancellationToken.None );

        daemon.Handle( command );
        daemon.Handle( listing );

        var reply = await command.Reply;
        Assert.Equal( RemoteReplyCode.Refused, reply.Code );
        Assert.Contains( "Allow scripts and agents to control Wayscriber", reply.Message );
        Assert.Equal( RemoteReplyCode.Done, (await listing.Reply).Code );
        Assert.Empty( daemon.Pending.Commands );
        Assert.Null( daemon.Overlay );

        daemon.Handle( new ToggleRequested( TimeProvider.System.GetTimestamp( ) ) );

        Assert.True( daemon.CurrentShowing.WantsShowing );
    }

    [Fact]
    public async Task AHideFinishesAQueuedRemoteRequestAsRefused( )
    {
        using var daemon = new DaemonControlTests.Daemon( );
        var command = new RemoteAsked( new( RemoteRequestKind.Command, CommandNames.ToggleWhiteboard ), CancellationToken.None );
        daemon.Handle( command );

        daemon.Handle( new ToggleRequested( TimeProvider.System.GetTimestamp( ) ) );

        Assert.Equal( RemoteReplyCode.Refused, (await command.Reply).Code );
        Assert.Empty( daemon.Pending.Commands );
    }

    [Theory]
    [InlineData( true )]
    [InlineData( false )]
    public async Task OnlyAStandaloneExitWaitsForTheEndpointToClose( bool daemonMode )
    {
        using var daemon = new DaemonControlTests.Daemon( launch: daemonMode ? ["--daemon"] : ["--active"] );
        ShowingInternals.Move( daemon.Showing, new ShowingState.Open( null!, false ) );
        var command = new RemoteAsked( new( RemoteRequestKind.Command, CommandNames.Exit ), CancellationToken.None );

        daemon.Handle( command );

        Assert.True( command.Reply.IsCompletedSuccessfully );
        var reply = await command.Reply;
        Assert.Equal( RemoteReplyCode.Done, reply.Code );
        Assert.Equal( !daemonMode, reply.AfterEndpointClosed );
        Assert.Equal( !daemonMode, daemon.Showing.Stopped );
    }

    [Fact]
    public async Task TurningRemoteControlOffRefusesBothQueuedSocketCommandsAndStillRunsLocalCommands( )
    {
        ConfigurationStore? store = null;
        using var daemon = new DaemonControlTests.Daemon( prepare: ( _, config ) => store = config );
        var command = new RemoteAsked( new( RemoteRequestKind.Command, CommandNames.ToggleWhiteboard ), CancellationToken.None );
        daemon.Handle( new ActivationRequested( new( DaemonControl.ExecuteCommand, 0, CommandNames.ToggleWhiteboard ) ) );
        daemon.Handle( command );
        var original = daemon.Controller.State.Session.Document;
        daemon.Showing.RequestCommand( CommandNames.NewScene );
        var config = daemon.Controller.State.Config;
        Assert.True( store!.Save( config with { Daemon = config.Daemon with { AllowRemoteControl = false } } ).Success );

        daemon.Handle( new ConfigChanged( store.Load( ) ) );
        ShowingInternals.Invoke( daemon.Showing, "OpenCommands" );

        Assert.Equal( RemoteReplyCode.Refused, (await command.Reply).Code );
        var history = new CommandHistoryRequest( false );
        daemon.Handle( new CommandHistoryAsked( history ) );
        Assert.Contains( "Allow scripts and agents to control Wayscriber", Assert.Single( (await history.Answer).Entries ).Refusal );
        var document = daemon.Controller.State.Session.Document;
        Assert.Equal( original.ActiveBoard.Id, document.ActiveBoard.Id );
        Assert.Equal( original.Scenes.Length + 1, document.Scenes.Length );
    }
}
