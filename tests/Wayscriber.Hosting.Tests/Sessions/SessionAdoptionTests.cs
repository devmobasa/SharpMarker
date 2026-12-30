using Wayscriber.Config.Storage;
using Wayscriber.Domain;
using Wayscriber.Services.Persistence;
using Wayscriber.TestSupport;

namespace Wayscriber.Hosting.Tests;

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
            using var watchdog = new Timer( static state => (( TaskCompletionSource ) state!).TrySetResult( ), remainingCleanup,
                TimeSpan.FromSeconds( 5 ), Timeout.InfiniteTimeSpan );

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
                Assert.False( remainingCleanup.Task.IsCompleted, "Completion waited for worker cleanup." );
            }
            finally
            {
                remainingCleanup.TrySetResult( );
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
            using var held = SessionStore.TryAcquireOwnership( Path.Combine( moved, "Copy.wayscriber" ), FastLocks.Operations );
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
