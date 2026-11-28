using SharpMarker.App;
using SharpMarker.Services;
using SharpMarker.Services.Diagnostics;

namespace SharpMarker.App.Tests;

public sealed partial class DaemonControlTests
{
    [Fact]
    public async Task ShortcutQueryOnlyReturnsTheObservedToggleAndPreservesReceiptsAndOverlayState( )
    {
        using var daemon = new Daemon( );
        daemon.Handle( new ActivationRequested( new( Services.DaemonControl.ExecuteCommand, 0, "not_a_command" ), Rejected: true ) );
        var request = new CommandHistoryRequest( false, shortcutOnly: true );
        daemon.Handle( new CommandHistoryAsked( request ) );
        var answer = await request.Answer;

        Assert.NotNull( answer.ToggleShortcut );
        Assert.False( answer.ToggleShortcut.Bound );
        Assert.Empty( answer.Entries );
        Assert.Null( answer.Performance );
        Assert.Null( daemon.Overlay );

        var history = new CommandHistoryRequest( false );
        daemon.Handle( new CommandHistoryAsked( history ) );
        Assert.Single( (await history.Answer).Entries );
    }

    [Theory]
    [InlineData( true )]
    [InlineData( false )]
    public void PortalToggleUsesTheCommandLinesLifecycleAndPassesTheShowingToken( bool wanted )
    {
        using var daemon = new Daemon( );
        ShowingInternals.Move( daemon.Showing, wanted ? new ShowingState.FindingOutput( 1, new( ) ) : new ShowingState.Hidden( ) );
        using var shortcuts = Shortcuts( daemon, 7 );
        daemon.Handle( new ShortcutReceived( new( "toggle-overlay", false, 7, "release" ) ) );
        daemon.Handle( new ShortcutReceived( new( "toggle-overlay", true, 6, "stale" ) ) );
        Assert.Equal( DaemonAction.None, daemon.QueuedAction );

        daemon.Handle( new ShortcutReceived( new( "toggle-overlay", true, 7, "portal-token" ) ) );

        Assert.Equal( wanted ? DaemonAction.Hide : DaemonAction.Show, daemon.QueuedAction );
        Assert.Equal( wanted ? null : "portal-token", daemon.Pending.ActivationToken );
    }
}
