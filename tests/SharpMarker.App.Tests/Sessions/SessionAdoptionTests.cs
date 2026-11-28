using SharpMarker.App;
using SharpMarker.Domain;
using SharpMarker.Platform.Wayland;
using SharpMarker.Services.Persistence;

namespace SharpMarker.App.Tests;

public sealed class SessionAdoptionTests
{
    [Fact]
    public void PublishedSaveCompletionDoesNotWaitForTheWorkersRemainingCleanup( )
    {
        var root = Directory.CreateTempSubdirectory( "sharp-session-completion-" );
        try
        {
            using var queue = new OwnerCompletionQueue<OwnerResult>( result => result.Dispose( ) );
            using var persistence = new SessionPersistence( Path.Combine( root.FullName, "Current.wayscriber" ), TimeProvider.System, queue );
            var session = Session.Create( );
            persistence.Start( session );
            persistence.Save( session, force: true );
            persistence.Wait( );
            var remainingCleanup = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );
            typeof( SessionPersistence ).GetField( "_saving", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic )!.SetValue(
                persistence, remainingCleanup.Task );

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
        var root = Directory.CreateTempSubdirectory( "sharp-session-adoption-" );
        try
        {
            var directory = Directory.CreateDirectory( Path.Combine( root.FullName, "destination" ) ).FullName;

            var path = Path.Combine( directory, "Copy.wayscriber" );
            using var store = new SessionStore( path );
            using var saved = store.Save( Session.Create( ), 0 ).Value!;

            using var reservations = new SessionReservations( null );
            Assert.True( reservations.Reserve( path ) );
            var moved = directory + "-moved";
            Directory.Move( directory, moved );
            Directory.CreateSymbolicLink( directory, Path.Combine( root.FullName, "missing" ) );
            using var queue = new OwnerCompletionQueue<OwnerResult>( result => result.Dispose( ) );
            using var persistence = new SessionPersistence( Path.Combine( root.FullName, "Current.wayscriber" ), TimeProvider.System, queue );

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
