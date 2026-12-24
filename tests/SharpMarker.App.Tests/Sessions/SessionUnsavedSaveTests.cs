using SharpMarker.App;
using SharpMarker.Domain;
using SharpMarker.Platform.Wayland;
using SharpMarker.Services.Persistence;
using static SharpMarker.App.Tests.SessionPersistenceTests;

namespace SharpMarker.App.Tests;

/// <summary>The save at a hide, which writes only what no save has yet.</summary>
public sealed class SessionUnsavedSaveTests
{
    /// <summary>A hide with nothing to save leaves the file and the backup, which holds the state before the last change.</summary>
    [Fact]
    public void SavingWhatIsUnsavedLeavesAnUnchangedSessionAndItsBackupAlone( )
    {
        using var directory = new TestDirectory( );
        using var queue = new OwnerCompletionQueue<OwnerResult>( result => result.Dispose( ) );
        using var owner = new SessionPersistence( directory.Path, TimeProvider.System, result => queue.Post( result ) );
        var session = Session.Create( );
        owner.Start( session );
        for ( var revision = 0; revision < 2; revision++ )
        {
            session = Edit( owner, session );
            owner.SaveUnsaved( session );
            AcceptSave( owner, queue, failed: false );
        }

        var root = File.ReadAllBytes( directory.Path );
        var backup = File.ReadAllBytes( directory.Path + ".bak" );

        owner.SaveUnsaved( session );

        Assert.False( owner.Saving );
        Assert.Equal( root, File.ReadAllBytes( directory.Path ) );
        Assert.Equal( backup, File.ReadAllBytes( directory.Path + ".bak" ) );
        Assert.NotEqual( root, backup );
    }

    /// <summary>A hide while a save runs saves again only for the edits that save does not carry.</summary>
    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void SavingWhatIsUnsavedDuringASaveFollowsItOnlyWithNewEdits( bool edited )
    {
        using var directory = new TestDirectory( );
        using var queue = new OwnerCompletionQueue<OwnerResult>( result => result.Dispose( ) );
        using var owner = new SessionPersistence( directory.Path, TimeProvider.System, result => queue.Post( result ) );
        var session = Session.Create( );
        owner.Start( session );
        session = Edit( owner, session );
        owner.Save( session );
        session = edited ? Edit( owner, session ) : session;

        owner.SaveUnsaved( session );
        owner.Wait( );
        queue.Drain( result => owner.Accept( Assert.IsType<SaveCompleted>( result ) )?.ToString( ) );

        Assert.Equal( edited, owner.Saving );
        if ( edited )
        {
            AcceptSave( owner, queue, failed: false );
        }

        using var store = new SessionStore( directory.Path );
        using var saved = store.Load( ).Value!;

        Assert.False( owner.Dirty );
        Assert.Equal( session.Info.Name, saved.Session.Info.Name );
    }
}
