using SharpMarker.App;
using SharpMarker.Config;
using SharpMarker.Platform.Wayland;
using SharpMarker.Services;
using SharpMarker.Services.Diagnostics;

namespace SharpMarker.App.Tests;

/// <summary>
/// A command queued for the showing to come and dropped before it ran is recorded as refused, with the reason, in the command history:
/// a hide, or an opening that ends in one, drops it as the overlay hid, a stop as the daemon stops, a refused show as the operation that
/// holds the overlay. It was once recorded as run.
/// </summary>
[Collection( "Native overlay" )]
public sealed class ShowingDroppedCommandsTests
{
    [Fact]
    public async Task ACommandDroppedByAHideIsRecordedAsRefused( )
    {
        using var daemon = new DaemonControlTests.Daemon( );
        daemon.Handle( new ActivationRequested( new( DaemonControl.ExecuteCommand, 0, CommandNames.ToggleWhiteboard ) ) );
        Assert.Single( daemon.Pending.Commands );

        daemon.Handle( new ToggleRequested( TimeProvider.System.GetTimestamp( ) ) );

        Assert.Equal( "Overlay hid before it ran", await Refusal( daemon ) );
    }

    [Fact]
    public async Task ACommandDroppedByARefusedShowIsRecordedAsRefused( )
    {
        using var daemon = new DaemonControlTests.Daemon( );
        daemon.Controller.State.Operations.Admit( OperationSlot.Export, daemon.Controller.UiText.Operations );
        daemon.Handle( new ActivationRequested( new( DaemonControl.ExecuteCommand, 0, CommandNames.ToggleWhiteboard ) ) );
        Assert.Single( daemon.Pending.Commands );

        daemon.ApplyLifecycleWithoutCompositor( );

        Assert.Equal( "Finish the current operation first: Image export", await Refusal( daemon ) );
    }

    /// <summary>An exit before the first frame: the opening ends in the hide, and the command it had yet to run is refused as hidden.</summary>
    [Fact]
    public async Task ACommandLeftWhenTheOpeningEndsInAHideIsRecordedAsRefused( )
    {
        using var daemon = new DaemonControlTests.Daemon( );
        daemon.Handle( new ActivationRequested( new( DaemonControl.ExecuteCommand, 0, CommandNames.ToggleWhiteboard ) ) );
        daemon.ApplyLifecycle( );
        daemon.Dispatch( new Exit( "test" ) );

        StepUntilTheOpeningRan( daemon );

        Assert.Equal( "Overlay hid before it ran", await Refusal( daemon ) );
    }

    /// <summary>A stop before the first frame: the command the opening had yet to run is refused as the daemon stops.</summary>
    [Fact]
    public async Task ACommandLeftWhenTheOpeningEndsInAStopIsRecordedAsRefused( )
    {
        using var daemon = new DaemonControlTests.Daemon( );
        daemon.Handle( new ActivationRequested( new( DaemonControl.ExecuteCommand, 0, CommandNames.ToggleWhiteboard ) ) );
        daemon.ApplyLifecycle( );
        daemon.Handle( new StopRequested( ) );

        StepUntilTheOpeningRan( daemon );

        Assert.Equal( "Daemon is stopping", await Refusal( daemon ) );
    }

    /// <summary>Steps only the overlay, without the work after each step that would apply the hide, until its first frame's opening ran.</summary>
    private static void StepUntilTheOpeningRan( DaemonControlTests.Daemon daemon )
    {
        var queue = ( OwnerCompletionQueue<OwnerResult> ) daemon.Field( "_completions" )!;
        var deadline = DateTime.UtcNow + TimeSpan.FromSeconds( 10 );
        while ( !daemon.Pending.Commands.IsEmpty && DateTime.UtcNow < deadline )
        {
            daemon.Overlay!.Step( queue, daemon.Handle, TimeSpan.Zero );
        }

        Assert.Empty( daemon.Pending.Commands );
    }

    /// <summary>The refusal the command history records for the one command received.</summary>
    private static async Task<string?> Refusal( DaemonControlTests.Daemon daemon )
    {
        var history = new CommandHistoryRequest( false );
        daemon.Handle( new CommandHistoryAsked( history ) );

        return Assert.Single( (await history.Answer).Entries ).Refusal;
    }
}
