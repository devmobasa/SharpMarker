using SharpMarker.Domain;
using SharpMarker.Platform.Wayland;
using SharpMarker.Services.Persistence;
using SharpMarker.TestSupport;
using static SharpMarker.App.Tests.SessionPersistenceTests;
using static SharpMarker.App.Tests.SessionRecoveryCopyTests;

namespace SharpMarker.App.Tests;

/// <summary>
/// When autosave tries again after a save failed. It waits longer each time, and does not try at all while the same drawing would only
/// fail again.
/// </summary>
public sealed class SessionSaveRetryTests
{
    /// <summary>A drawing over the size limit is encoded once, however long it stays as it is; an edit, new settings or an image try again.</summary>
    [Theory]
    [InlineData( "edit" )]
    [InlineData( "settings" )]
    [InlineData( "undo limit" )]
    [InlineData( "image" )]
    public void AnUnchangedDrawingOverTheSizeLimitIsNotSavedAgainUntilSomethingChanges( string change )
    {
        using var directory = new TestDirectory( );
        var time = new ManualTimeProvider( timestamp: 0, frequency: 1, utcNow: ClockOrigin );
        using var queue = new OwnerCompletionQueue<OwnerResult>( result => result.Dispose( ) );
        using var owner = new SessionPersistence( directory.Path, time, result => queue.Post( result ) ) { Settings = new( ) { MaxFileSizeMb = 1 } };
        var session = Session.Create( );
        owner.Start( session );
        session = WithText( session, 2 * OneMebibyte );
        owner.Observe( session );
        owner.Save( session );
        AcceptSave( owner, queue, failed: true );

        time.Advance( TimeSpan.FromHours( 1 ) );
        Assert.Null( owner.NextDelay( false ) );
        Assert.False( owner.Due( false ) );

        Change( owner, session, change );
        time.Advance( TimeSpan.FromSeconds( 5 ) );

        Assert.True( owner.Due( false ) );
    }

    private static void Change( SessionPersistence owner, Session session, string change )
    {
        switch ( change )
        {
            case "edit":
                Edit( owner, session );

                break;
            case "settings":
                owner.Settings = owner.Settings with { MaxFileSizeMb = 8 };

                break;
            case "undo limit":
                owner.RuntimeUndoLimit = 10;

                break;
            default:
                owner.InstallAsset( new( new string( 'a', 64 ) ), new byte[] { 1 } );

                break;
        }
    }

    /// <summary>The settings that would admit the drawing arrive while the save under the old ones still runs, so its failure is retried.</summary>
    [Fact]
    public void ASettingsChangeDuringTheFailingSaveIsNotMissed( )
    {
        using var directory = new TestDirectory( );
        var time = new ManualTimeProvider( timestamp: 0, frequency: 1, utcNow: ClockOrigin );
        using var queue = new OwnerCompletionQueue<OwnerResult>( result => result.Dispose( ) );
        using var owner = new SessionPersistence( directory.Path, time, result => queue.Post( result ) ) { Settings = new( ) { MaxFileSizeMb = 1 } };
        var session = Session.Create( );
        owner.Start( session );
        session = WithText( session, 2 * OneMebibyte );
        owner.Observe( session );
        owner.Save( session );
        owner.Settings = owner.Settings with { MaxFileSizeMb = 8 };
        AcceptSave( owner, queue, failed: true );

        time.Advance( TimeSpan.FromSeconds( 5 ) );
        Assert.True( owner.Due( false ) );
        owner.Save( session );
        AcceptSave( owner, queue, failed: false );

        Assert.False( owner.Dirty );
    }

    /// <summary>A cause that time may cure is retried after 5, 10 and 20 seconds, and an explicit save starts those waits over.</summary>
    [Fact]
    public void RepeatedFailuresWaitLongerUntilAnExplicitSave( )
    {
        using var directory = new TestDirectory( );
        var time = new ManualTimeProvider( timestamp: 0, frequency: 1, utcNow: ClockOrigin );
        using var queue = new OwnerCompletionQueue<OwnerResult>( result => result.Dispose( ) );
        using var owner = new SessionPersistence( directory.Path, time, result => queue.Post( result ) );
        var session = Session.Create( );
        owner.Start( session );
        session = Edit( owner, session );
        Directory.CreateDirectory( directory.Path );
        time.Advance( TimeSpan.FromHours( 1 ) );
        var waits = new List<double>( );
        for ( var attempt = 0; attempt < 3; attempt++ )
        {
            FailToSave( owner, queue, session, force: false );
            var wait = owner.NextDelay( false )!.Value;
            waits.Add( wait.TotalSeconds );
            time.Advance( wait );
        }

        FailToSave( owner, queue, session, force: true );
        waits.Add( owner.NextDelay( false )!.Value.TotalSeconds );

        Assert.Equal( [5, 10, 20, 5], waits );
    }

    private static void FailToSave( SessionPersistence owner, OwnerCompletionQueue<OwnerResult> queue, Session session, bool force )
    {
        owner.Save( session, force );
        owner.Wait( );
        queue.Drain( result =>
        {
            using var saved = Assert.IsType<SaveCompleted>( result );
            Assert.False( saved.Result.Success );
            owner.Accept( saved );
        } );
    }
}
