using SharpMarker.Domain;
using SharpMarker.Services.Persistence;
using SharpMarker.TestSupport;

namespace SharpMarker.Hosting.Tests;

public sealed partial class SessionPersistenceTests
{
    [Fact]
    public void FailedSaveWaitsFiveSecondsAndRepeatedFailuresDoNotRepeatTheNotice( )
    {
        using var directory = new TestDirectory( );
        var time = new ManualTimeProvider( timestamp: 0, frequency: 1, utcNow: ClockOrigin );
        using var queue = new CompletionQueue<OwnerResult>( result => result.Dispose( ) );
        using var owner = new SessionPersistence( directory.Path, time, result => queue.Post( result ) );
        owner.Settings = new( ) { AutosaveSeconds = 1 };
        var session = Session.Create( );
        owner.Start( session );
        session = session with { Info = session.Info with { Name = "Dirty" } };
        owner.Observe( session );
        time.Advance( TimeSpan.FromSeconds( 6 ) );
        Directory.CreateDirectory( directory.Path );
        owner.Save( session );
        owner.Wait( );
        queue.Drain( result =>
        {
            using ( result )
            {
                Assert.NotNull( owner.Accept( Assert.IsType<SaveCompleted>( result ) ) );
            }
        } );

        Assert.False( owner.Due( false ) );
        time.Advance( TimeSpan.FromSeconds( 4 ) );
        Assert.False( owner.Due( false ) );
        time.Advance( TimeSpan.FromSeconds( 1 ) );
        Assert.True( owner.Due( false ) );
        owner.Save( session );
        owner.Wait( );
        queue.Drain( result =>
        {
            using ( result )
            {
                Assert.Null( owner.Accept( Assert.IsType<SaveCompleted>( result ) ) );
            }
        } );
    }

    [Fact]
    public void StoreConstructorFailurePostsAResultAndDoesNotFaultTheWorker( )
    {
        Assert.SkipWhen( OperatingSystem.IsWindows( ), "Creating a symbolic link needs a privilege the Windows runner lacks." );
        using var directory = new TestDirectory( );
        File.CreateSymbolicLink( directory.Path, directory.Path );
        using var queue = new CompletionQueue<OwnerResult>( result => result.Dispose( ) );
        using var owner = new SessionPersistence( System.IO.Path.Combine( directory.Path, "child.json" ), TimeProvider.System, result => queue.Post( result ) );
        var session = Session.Create( );
        owner.Start( session );
        owner.Observe( session with { Info = session.Info with { Name = "Unsaved" } } );
        owner.Save( session );
        owner.Wait( );
        var received = 0;
        queue.Drain( result =>
        {
            using ( result )
            {
                received++;
                Assert.False( Assert.IsType<SaveCompleted>( result )
                    .Result.Success );

                Assert.NotNull( owner.Accept( ( SaveCompleted ) result ) );
            }
        } );

        Assert.Equal( 1, received );
        Assert.True( owner.Dirty );
    }
}
