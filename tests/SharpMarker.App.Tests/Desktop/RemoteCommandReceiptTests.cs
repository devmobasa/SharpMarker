using System.Collections.Immutable;
using SharpMarker.App;
using SharpMarker.Config;
using SharpMarker.Services;

namespace SharpMarker.App.Tests;

/// <summary>What "Commands received" says about a command sent with <c>--do</c>: its name and its result, never its value.</summary>
[Collection( "Native overlay" )]
public sealed class RemoteCommandReceiptTests
{
    [Theory]
    [InlineData( "toggle_freez", "toggle_freez" )]
    [InlineData( "open /home/someone/notes", "unknown" )]
    public async Task ARemoteCommandWithAnUnknownNameIsRecordedAsRefusedWithoutOtherText( string sent, string recorded )
    {
        using var daemon = new DaemonControlTests.Daemon( );

        daemon.Handle( new RemoteAsked( new( RemoteRequestKind.Command, sent ), CancellationToken.None ) );

        var entry = Assert.Single( await Receipts( daemon ) );
        Assert.Equal( ReceivedCommandSource.ActivationSocket, entry.Source );
        Assert.Equal( recorded, entry.Command );
        Assert.Equal( "Unknown or unavailable command", entry.Refusal );
    }

    [Theory]
    [InlineData( CommandNames.ToggleFreeze )]
    [InlineData( "toggle_light_mode" )]
    public async Task ARemoteCommandRefusedByTheSettingIsRecordedWithTheWordsOfItsReply( string name )
    {
        using var daemon = new DaemonControlTests.Daemon( prepare: ( _, store ) =>
            Assert.True( store.Save( new( ) { Daemon = new( ) { AllowRemoteControl = false, Tray = false } } ).Success ) );
        var command = new RemoteAsked( new( RemoteRequestKind.Command, name ), CancellationToken.None );

        daemon.Handle( command );

        var entry = Assert.Single( await Receipts( daemon ) );
        Assert.Equal( name, entry.Command );
        Assert.NotNull( entry.Refusal );
        Assert.Equal( (await command.Reply).Message, entry.Refusal );
    }

    /// <summary>A value can be text or a path, and a refusal can repeat it. The receipt holds neither.</summary>
    [Theory]
    [InlineData( CommandNames.ToggleFreeze )]
    [InlineData( CommandNames.ChooseStylePreset )]
    [InlineData( "toggle_light_mode" )]
    public async Task ARefusedRemoteCommandIsRecordedWithoutItsValue( string name )
    {
        const string value = "/home/someone/notes";
        using var daemon = new DaemonControlTests.Daemon( );
        ShowingInternals.Move( daemon.Showing, new ShowingState.Open( null!, false ) );
        var command = new RemoteAsked( new( RemoteRequestKind.Command, name, value ), CancellationToken.None );

        daemon.Handle( command );

        Assert.NotEqual( RemoteReplyCode.Done, (await command.Reply).Code );
        var entry = Assert.Single( await Receipts( daemon ) );
        Assert.Equal( name, entry.Command );
        Assert.NotNull( entry.Refusal );
        Assert.DoesNotContain( value, entry.Refusal, StringComparison.Ordinal );
    }

    [Fact]
    public async Task AQueuedRemoteCommandIsRecordedOnceAndRefusedWhenItsCallerLeft( )
    {
        using var stop = new CancellationTokenSource( );
        using var daemon = new DaemonControlTests.Daemon( );
        daemon.Handle( new RemoteAsked( new( RemoteRequestKind.Command, CommandNames.ToggleWhiteboard ), stop.Token ) );
        Assert.Null( Assert.Single( await Receipts( daemon ) ).Refusal );

        await stop.CancelAsync( );
        ShowingInternals.Invoke( daemon.Showing, "OpenCommands" );

        Assert.Equal( "The caller stopped waiting before it ran", Assert.Single( await Receipts( daemon ) ).Refusal );
    }

    private static async Task<ImmutableArray<ReceivedCommand>> Receipts( DaemonControlTests.Daemon daemon )
    {
        var history = new CommandHistoryRequest( false );
        daemon.Handle( new CommandHistoryAsked( history ) );

        return (await history.Answer).Entries;
    }
}
