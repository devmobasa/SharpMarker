using SharpMarker.App;
using SharpMarker.Config;
using SharpMarker.Services;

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
}
