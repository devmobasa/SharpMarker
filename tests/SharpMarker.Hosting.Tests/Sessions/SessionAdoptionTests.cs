using SharpMarker.Config.Storage;
using SharpMarker.Domain;
using SharpMarker.Services.Persistence;

namespace SharpMarker.Hosting.Tests;

public sealed class SessionAdoptionTests
{
    [Fact]
    public void PublishedSaveCompletionDoesNotWaitForTheWorkersRemainingCleanup( )
    {
        var root = Directory.CreateTempSubdirectory( "sharp-session-completion-" );
        try
        {
            using var queue = new CompletionQueue<OwnerResult>( result => result.Dispose( ) );
            var currentPath = Path.Combine( root.FullName, "Current.wayscriber" );
            using var persistence = new SessionPersistence( currentPath, TimeProvider.System, result => queue.Post( result ) );
            var session = Session.Create( );
            persistence.Start( session );
            persistence.Save( session, force: true );
            persistence.Wait( );
            var remainingCleanup = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );
            persistence.ReplaceRunning( remainingCleanup.Task );

            var release = new Thread( ( ) =>
            {
                Thread.Sleep( 750 );
                remainingCleanup.SetResult( );
            } )
            { IsBackground = true };

            release.Start( );
            var elapsed = System.Diagnostics.Stopwatch.StartNew( );
            try
            {
                var accepted = false;
                queue.Drain( result =>
                {
                    using ( result )
                    {
                        Assert.Null( persistence.Accept( Assert.IsType<SaveCompleted>( result ) ) );
                        accepted = true;
                    }
                } );

                Assert.True( accepted );
                Assert.True( elapsed.Elapsed < TimeSpan.FromMilliseconds( 250 ), "Completion waited for worker cleanup: " + elapsed.Elapsed );
            }
            finally
            {
                Assert.True( release.Join( TimeSpan.FromSeconds( 3 ) ) );
            }

            Assert.False( persistence.Saving );
            Assert.False( persistence.Dirty );
        }
        finally
        {
            root.Delete( true );
        }
    }

    [Fact]
    public void AdoptionUsesTheWorkersReservedPathWithoutResolvingItAgain( )
    {
        Assert.SkipWhen( OperatingSystem.IsWindows( ), "Creating a symbolic link needs a privilege the Windows runner lacks." );
        var root = Directory.CreateTempSubdirectory( "sharp-session-adoption-" );
        try
        {
            var rootPath = NativeFiles.ResolvePath( root.FullName );
            var directory = Directory.CreateDirectory( Path.Combine( rootPath, "destination" ) ).FullName;

            var path = Path.Combine( directory, "Copy.wayscriber" );
            using var store = new SessionStore( path );
            using var saved = store.Save( Session.Create( ), 0 ).Value!;

            using var reservations = new SessionReservations( null );
            Assert.True( reservations.Reserve( path ) );
            var moved = directory + "-moved";
            Directory.Move( directory, moved );
            Directory.CreateSymbolicLink( directory, Path.Combine( rootPath, "missing" ) );
            using var queue = new CompletionQueue<OwnerResult>( result => result.Dispose( ) );
            var currentPath = Path.Combine( rootPath, "Current.wayscriber" );
            using var persistence = new SessionPersistence( currentPath, TimeProvider.System, result => queue.Post( result ) );

            persistence.PrepareAdoption( path, reservations.Take( path ) );
            persistence.Adopt( new( path, saved ) );

            Assert.Equal( path, persistence.ActivePath );
            using var held = SessionStore.TryAcquireOwnership( Path.Combine( moved, "Copy.wayscriber" ) );
            Assert.Null( held );
            persistence.Dispose( );
            using var released = SessionStore.TryAcquireOwnership( Path.Combine( moved, "Copy.wayscriber" ) );
            Assert.NotNull( released );
        }
        finally
        {
            root.Delete( true );
        }
    }
}
