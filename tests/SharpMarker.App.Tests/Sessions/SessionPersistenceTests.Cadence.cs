using SharpMarker.App;
using SharpMarker.Domain;
using SharpMarker.Platform.Wayland;
using SharpMarker.Services.Persistence;
using SharpMarker.TestSupport;

namespace SharpMarker.App.Tests;

/// <summary>
/// While the user keeps drawing, durable saves come every <c>AutosaveSeconds</c>: the unsaved period after a save starts at the first edit
/// that save did not carry, and a forced save from a clean session starts a period of its own.
/// </summary>
public sealed partial class SessionPersistenceTests
{
    private const int SecondsBetweenEdits = 3;

    [Fact]
    public void EditsDuringASaveStartTheNextUnsavedPeriodAtTheFirstOfThem( )
    {
        using var directory = new TestDirectory( );
        var time = new ManualTimeProvider( timestamp: 0, frequency: 1, utcNow: ClockOrigin );
        using var queue = new OwnerCompletionQueue<OwnerResult>( result => result.Dispose( ) );
        using var owner = new SessionPersistence( directory.Path, time, result => queue.Post( result ) );
        var session = Session.Create( );
        owner.Start( session );
        session = Edit( owner, session );
        session = KeepEditing( owner, time, session, until: 27 );
        time.Advance( TimeSpan.FromSeconds( SecondsBetweenEdits ) );
        session = Edit( owner, session );
        Assert.True( owner.Due( false ) );

        owner.Save( session );
        time.Advance( TimeSpan.FromSeconds( 1 ) );
        session = Edit( owner, session );
        AcceptSave( owner, queue, failed: false );

        Assert.True( owner.Dirty );
        Assert.False( owner.Due( false ) );
        session = KeepEditing( owner, time, session, until: 58 );
        time.Advance( TimeSpan.FromSeconds( SecondsBetweenEdits ) );
        Edit( owner, session );
        Assert.True( owner.Due( false ) );
    }

    [Fact]
    public void AFailedForcedSaveFromACleanSessionStartsItsOwnUnsavedPeriod( )
    {
        using var directory = new TestDirectory( );
        var time = new ManualTimeProvider( timestamp: 0, frequency: 1, utcNow: ClockOrigin );
        using var queue = new OwnerCompletionQueue<OwnerResult>( result => result.Dispose( ) );
        using var owner = new SessionPersistence( directory.Path, time, result => queue.Post( result ) );
        var session = Session.Create( );
        owner.Start( session );
        time.Advance( TimeSpan.FromSeconds( 100 ) );
        Directory.CreateDirectory( directory.Path );

        owner.Save( session, force: true );
        session = Edit( owner, session );
        AcceptSave( owner, queue, failed: true );

        Assert.True( owner.Dirty );
        session = KeepEditing( owner, time, session, until: 127 );
        time.Advance( TimeSpan.FromSeconds( SecondsBetweenEdits ) );
        Edit( owner, session );
        Assert.True( owner.Due( false ) );
    }

    internal static Session Edit( SessionPersistence owner, Session session )
    {
        var edited = session with { Info = session.Info with { Name = "Edit " + Guid.NewGuid( ) } };
        owner.Observe( edited );

        return edited;
    }

    /// <summary>Edits every few seconds, so editing never pauses, until the clock reads <paramref name="until"/>; no save falls due before.</summary>
    private static Session KeepEditing( SessionPersistence owner, ManualTimeProvider time, Session session, int until )
    {
        while ( time.GetTimestamp( ) < until )
        {
            time.Advance( TimeSpan.FromSeconds( SecondsBetweenEdits ) );
            session = Edit( owner, session );
            Assert.False( owner.Due( false ), "No save is due " + time.GetTimestamp( ) + " seconds in." );
        }

        return session;
    }

    internal static void AcceptSave( SessionPersistence owner, OwnerCompletionQueue<OwnerResult> queue, bool failed )
    {
        owner.Wait( );
        queue.Drain( result =>
        {
            using ( result )
            {
                Assert.Equal( failed, owner.Accept( Assert.IsType<SaveCompleted>( result ) ) is not null );
            }
        } );

        Assert.False( owner.Saving );
    }
}
