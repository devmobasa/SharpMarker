using SharpMarker.Domain;
using SharpMarker.Services.Persistence;

namespace SharpMarker.Services.Tests;

/// <summary>
/// A board set not to save its pages leaves none in the backup, also when the root it replaces is gone: a load set a damaged root aside
/// and opened the backup, which still holds the pages. The save used to keep that old backup until the save after it.
/// </summary>
public sealed partial class SessionStoreTests
{
    [Fact]
    public void ABoardKeptToItselfLeavesNoPagesInAnOlderBackupAfterItsRootWasSetAside( )
    {
        var (session, id, bytes) = ImageSession( );
        using var store = new SessionStore( PathFor( ) );
        using var first = store.Save( session, 0, new Dictionary<AssetId, byte[]> { [id] = bytes } ).Value!;
        using var second = store.Save( session, first.Revision ).Value!;
        File.WriteAllText( store.Path, "not a session" );

        using var loaded = store.Load( ).Value!;
        Assert.False( File.Exists( store.Path ) );

        var saved = store.Save( Unsaved( loaded.Session ), loaded.Revision );
        using var third = saved.Value;
        Assert.True( saved.Success, saved.Error?.ToString( ) );

        using var backup = SessionCodec.Decode( File.ReadAllBytes( store.Path + ".bak" ) ).Value!;
        Assert.Empty( backup.Session.Document.PagesOf( BoardId.Whiteboard ) );

        // The damaged copy does not read, and a recovery root that does not read stops every collection, so the page's image stays in
        // the folder while that copy is there. The first save after it is gone deletes the image, as no root beside the session holds it.
        foreach ( var damaged in new SessionFiles( store.Path ).DamagedCopies( ) )
        {
            File.Delete( damaged );
        }

        var collected = store.Save( Unsaved( loaded.Session ), third!.Revision );
        using var fourth = collected.Value;

        Assert.True( collected.Success, collected.Error?.ToString( ) );
        Assert.False( File.Exists( Path.Combine( _root, third.AssetsDir, id.Sha256Hex ) ) );
    }

    /// <summary>With backups off, a backup left from before is replaced all the same, so it cannot keep the pages either.</summary>
    [Fact]
    public void WithBackupsOffAnOlderBackupIsStillReplacedAfterTheRootWasSetAside( )
    {
        var (session, id, bytes) = ImageSession( );
        using ( var store = new SessionStore( PathFor( ) ) )
        {
            using var first = store.Save( session, 0, new Dictionary<AssetId, byte[]> { [id] = bytes } ).Value!;
            using var second = store.Save( session, first.Revision ).Value!;
        }

        File.WriteAllText( PathFor( ), "not a session" );
        using var unbacked = new SessionStore( PathFor( ), policy: new SessionStorePolicy { KeepBackup = false } );
        using var loaded = unbacked.Load( ).Value!;

        var saved = unbacked.Save( Unsaved( loaded.Session ), loaded.Revision );
        using var third = saved.Value;

        Assert.True( saved.Success, saved.Error?.ToString( ) );
        using var backup = SessionCodec.Decode( File.ReadAllBytes( unbacked.Path + ".bak" ) ).Value!;
        Assert.Empty( backup.Session.Document.PagesOf( BoardId.Whiteboard ) );
        Assert.Equal( third!.Revision, backup.Revision );
    }

    /// <summary>With backups off and no backup from before, saving a board kept to itself after its root went makes none.</summary>
    [Fact]
    public void WithBackupsOffAndNoBackupNoneAppearsAfterTheRootWasSetAside( )
    {
        var (session, id, bytes) = ImageSession( );
        using var store = new SessionStore( PathFor( ), policy: new SessionStorePolicy { KeepBackup = false } );
        using ( var first = store.Save( session, 0, new Dictionary<AssetId, byte[]> { [id] = bytes } ).Value! )
        {
            File.Move( store.Path, SessionFiles.DamagedCopy( store.Path ) );
        }

        var saved = store.Save( Unsaved( session ), 0 );
        using var second = saved.Value;

        Assert.True( saved.Success, saved.Error?.ToString( ) );
        Assert.False( File.Exists( store.Path + ".bak" ) );
    }
}
