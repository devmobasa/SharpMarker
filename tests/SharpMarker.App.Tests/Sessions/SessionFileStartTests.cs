using SharpMarker.App;

namespace SharpMarker.App.Tests;

/// <summary>
/// A session file operation whose start throws before its worker runs ends there: saves go on, rather than staying refused until exit.
/// Clear reads the tools of the request's snapshot before its worker starts, so a request without one throws there.
/// </summary>
[Collection( "Native overlay" )]
public sealed class SessionFileStartTests
{
    [Fact]
    public void ASessionFileOperationThatCannotStartLeavesSavesRunning( )
    {
        using var daemon = new DaemonControlTests.Daemon( save: true );
        var persistence = ( SessionPersistence ) daemon.Field( "_persistence" )!;
        var request = new SessionFileRequest( new( 1 ), SessionFileAction.Clear, null, null! );

        var thrown = Record.Exception( ( ) => daemon.Dispatch( request ) );
        daemon.Dispatch( new SaveSession( daemon.Controller.PersistenceSnapshot ) );

        Assert.True( persistence.Saving );
        Assert.Null( thrown );
        daemon.DrainUntil( ( ) => !persistence.Saving );
    }
}
