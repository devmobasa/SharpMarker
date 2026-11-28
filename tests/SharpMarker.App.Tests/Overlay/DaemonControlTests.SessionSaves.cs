using SharpMarker.App;
namespace SharpMarker.App.Tests;

public sealed partial class DaemonControlTests
{
    /// <summary>
    /// A session file operation under way replaces the session it works on, so it refuses an explicit save as it refuses an autosave and
    /// holds back the hide save: the operation's adoption would otherwise meet a save in flight. The save goes ahead once it ends.
    /// </summary>
    [Fact]
    public void ASessionFileOperationUnderWayRefusesAnExplicitSave( )
    {
        using var daemon = new Daemon( save: true );
        var persistence = ( SessionPersistence ) daemon.Field( "_persistence" )!;
        var operation = new OperationId( 1 );
        daemon.Sessions.FileOperationStarted( operation );

        daemon.Dispatch( new SaveSession( daemon.Controller.PersistenceSnapshot ) );

        Assert.False( persistence.Saving );
        daemon.Sessions.FileOperationEnded( operation );
        daemon.Dispatch( new SaveSession( daemon.Controller.PersistenceSnapshot ) );
        Assert.True( persistence.Saving );
        daemon.DrainUntil( ( ) => !persistence.Saving );
    }
}
