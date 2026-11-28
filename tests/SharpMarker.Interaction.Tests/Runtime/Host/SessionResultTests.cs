using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Sessions;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class SessionResultTests
{
    [Theory]
    [InlineData( true )]
    [InlineData( false )]
    public void ClearOffersToOpenItsSpecificRecoveryCopyAndHistoryKeepsIt( bool success )
    {
        var s = Scenario.StartCanvas( );
        s.App.ConfigureSessions( new( "Lecture", FileOperationsAvailable: true ) );
        var admission = s.App.State.Operations.Admit( OperationSlot.SessionFile, UiText.English.Operations );
        s.Complete( new SessionFileRequest( admission.Id, SessionFileAction.Clear, null, s.Session ),
            new SessionFileResolved( Session.Create( ), true, success, "Cleared session Lecture; a recovery copy keeps the drawing" )
            { RecoveryPath = "/private/Lecture.recovery-original.wayscriber" } );
        var action = ResultButtonTests.Action( s, "Open recovery copy" );
        Assert.Contains( "Open recovery copy", s.DisplayText( ), StringComparison.Ordinal );
        s.Advance( 9000 );
        var result = action.Run( );
        var open = Assert.Single( result.Effects.OfType<SessionFileRequest>( ) );
        Assert.Equal( SessionFileAction.Open, open.Action );
        Assert.Equal( "/private/Lecture.recovery-original.wayscriber", open.Target );
    }

    [Fact]
    public void ForgetOffersUndoAndRetainsTheRestorationReceipt( )
    {
        var s = Scenario.StartCanvas( );
        s.App.ConfigureSessions( new( "Lecture", FileOperationsAvailable: true ) );
        var admission = s.App.State.Operations.Admit( OperationSlot.SessionFile, UiText.English.Operations );
        var forgotten = new RecentSessionRestore( Guid.NewGuid( ), "Lecture", "/private/lecture.wayscriber", DateTimeOffset.UnixEpoch, null, null, 2 );
        s.Complete( new SessionFileRequest( admission.Id, SessionFileAction.ForgetRecent, forgotten.Path, s.Session ),
            new SessionFileResolved( null, false, true, "Removed from recent sessions" ) { Forgotten = forgotten } );
        Assert.Equal( "Removed from recent sessions", ResultButtonTests.Message( s ) );
        var undo = ResultButtonTests.Action( s, "Undo" );
        var result = undo.Run( );
        var request = Assert.Single( result.Effects.OfType<SessionFileRequest>( ) );
        Assert.Equal( SessionFileAction.RestoreRecent, request.Action );
        Assert.Equal( forgotten, request.RestoreRecent );
    }
}
