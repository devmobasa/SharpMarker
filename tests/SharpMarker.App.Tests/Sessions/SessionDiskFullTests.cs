using SharpMarker.App;
using SharpMarker.Config.Storage;
using SharpMarker.Domain;
using SharpMarker.Platform.Wayland;
using SharpMarker.Services.Persistence;
using static SharpMarker.App.Tests.SessionPersistenceTests;

namespace SharpMarker.App.Tests;

public sealed class SessionDiskFullTests
{
    /// <summary>
    /// A full disk is named in the notice, and the exception comes with the result for the log. The same failure again, with another
    /// exception, gives no new notice.
    /// </summary>
    [Fact]
    public void AFullDiskIsNamedOnceAndCarriesItsException( )
    {
        using var directory = new TestDirectory( );
        using var queue = new OwnerCompletionQueue<OwnerResult>( result => result.Dispose( ) );
        var full = false;
        var files = FileOperations.Durable with { WriteNewFile = ( path, write ) => WriteUnlessFull( full, path, write ) };
        using var owner = new SessionPersistence( directory.Path, TimeProvider.System, queue ) { Files = files };
        var session = Session.Create( );
        owner.Start( session );
        session = Edit( owner, session );
        owner.Save( session );
        AcceptSave( owner, queue, failed: false );
        session = Edit( owner, session );
        full = true;
        var notices = new List<string?>( );
        for ( var attempt = 0; attempt < 2; attempt++ )
        {
            owner.Save( session );
            owner.Wait( );
            queue.Drain( result =>
            {
                using var saved = Assert.IsType<SaveCompleted>( result );
                Assert.Equal( 28, saved.Result.Failure?.Exception.HResult );
                Assert.Equal( directory.Path, saved.Result.Failure?.Path );
                notices.Add( owner.Accept( saved )?.Format( UiText.English ) );
            } );
        }

        Assert.Equal( ["Session save failed: DiskFull", null], notices );
    }

    private static void WriteUnlessFull( bool full, string path, Action<Stream> write )
    {
        if ( full )
        {
            throw new IOException( "No space left on device", 28 );
        }

        FileOperations.Durable.WriteNewFile( path, write );
    }
}
