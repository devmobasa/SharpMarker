using System.Collections.Immutable;
using System.Diagnostics;
using System.Security.Cryptography;
using Wayscriber.Config.Storage;
using Wayscriber.Domain;
using Wayscriber.Domain.Kinds;
using Wayscriber.Services.Persistence;
using Wayscriber.TestSupport;

namespace Wayscriber.Services.Tests;

public sealed partial class SessionStoreTests
{
    [Fact]
    [Trait( "Category", "Linux" )]
    public async Task LockHeldByAnotherProcessRefusesLoadAndSaveAndCanBeReacquired( )
    {
        var path = PathFor( );
        var session = Session.Create( );
        Assert.True( new SessionStore( path ).Save( session, 0 )
            .Success );

        var start = new ProcessStartInfo( "flock" ) { RedirectStandardOutput = true, RedirectStandardInput = true, UseShellExecute = false };
        foreach ( var argument in new[] { "-x", path + ".lock", "/bin/sh", "-c", "printf 'ready\\n'; read reply" } )
        {
            start.ArgumentList.Add( argument );
        }

        using var child = Process.Start( start )!;
        try
        {
            Assert.Equal( "ready", await child
                .StandardOutput.ReadLineAsync( TestContext.Current.CancellationToken )
                .AsTask( )
                .WaitAsync( TimeSpan.FromSeconds( 5 ), TestContext.Current.CancellationToken ) );

            Assert.Equal( LoadError.Locked, new SessionStore( path, FastLocks.Operations ).Load( )
                .Error );

            Assert.Equal( SaveError.Locked, new SessionStore( path, FastLocks.Operations ).Save( session, 1 )
                .Error );
        }
        finally
        {
            child.StandardInput.Close( );
            if ( !child.WaitForExit( 5000 ) )
            {
                child.Kill( entireProcessTree: true );

                child.WaitForExit( );
            }
        }

        Assert.True( new SessionStore( path ).Load( )
            .Success );

        Assert.True( File.Exists( path + ".lock" ) );
    }

    [Fact]
    public void AssetCleanupRetainsBackupAndPinnedSnapshotsUntilTheirRootsDisappear( )
    {
        var (session, id, bytes) = ImageSession( );
        var store = new SessionStore( PathFor( ) );
        Assert.True( store.Save( session, 0, new Dictionary<AssetId, byte[]> { [id] = bytes } )
            .Success );

        var cleared = session with
        {
            Document = session.Document with
            {
                Scenes = session.Document.Scenes.SetItem( 0, session.Document.Scenes[0] with { Background = new InheritBackground( ) } )
            }
        };

        using ( store.ProtectSnapshot( session ) )
        {
            var later = store.Save( cleared, 1 );
            Assert.True( later.Success, later.Error?.ToString( ) );
            Assert.True( store.Save( cleared, 2 )
                .Success );

            Assert.True( File.Exists( Path.Combine( _root, "Demo.assets", id.Sha256Hex ) ) );
        }

        Assert.True( store.Save( cleared, 3 )
            .Success );

        Assert.False( File.Exists( Path.Combine( _root, "Demo.assets", id.Sha256Hex ) ) );
    }

    [Fact]
    public void DirectoryAndSymlinkPathsAreRefusedAndCorruptBackupIsArchived( )
    {
        var path = PathFor( );
        Directory.CreateDirectory( path );
        Assert.Equal( LoadError.Io, new SessionStore( path ).Load( )
            .Error );

        Directory.Delete( path );
        var outside = Path.Combine( _root, "outside" );
        File.WriteAllText( outside, "keep" );
        File.CreateSymbolicLink( path, outside );
        Assert.Equal( LoadError.Io, new SessionStore( path ).Load( )
            .Error );

        File.Delete( path );
        var session = Session.Create( );
        var store = new SessionStore( path );
        Assert.True( store.Save( session, 0 )
            .Success );

        File.WriteAllText( path + ".bak", "broken backup" );
        var later = store.Save( session, 1 );
        Assert.True( later.Success, later.Error?.ToString( ) );
        Assert.Single( Directory.GetFiles( _root, "Demo.wayscriber.bak.damaged-*" ) );
        Assert.Equal( "keep", File.ReadAllText( outside ) );
    }

    [Fact]
    [Trait( "Category", "WindowsKnownFailure" )]
    public void DanglingLockSymlinkDoesNotCreateItsTargetAndFifoDoesNotBlock( )
    {
        var path = PathFor( );
        var outside = Path.Combine( _root, "absent" );
        File.CreateSymbolicLink( path + ".lock", outside );
        Assert.Equal( SaveError.Io, new SessionStore( path ).Save( Session.Create( ), 0 )
            .Error );

        Assert.False( File.Exists( outside ) );
        File.Delete( path + ".lock" );
        var start = new ProcessStartInfo( "mkfifo" ) { UseShellExecute = false };
        start.ArgumentList.Add( path );
        using var child = Process.Start( start )!;
        Assert.True( child.WaitForExit( 5000 ) );
        Assert.Equal( 0, child.ExitCode );
        Assert.Equal( LoadError.Io, new SessionStore( path ).Load( )
            .Error );

        Assert.Equal( SaveError.Io, new SessionStore( path ).Save( Session.Create( ), 0 )
            .Error );
    }

    [Fact]
    public void RestartUndoRetainsHistoricalImageAndMissingHistoryAssetOnlyTruncatesHistory( )
    {
        var (session, id, bytes) = ImageSession( );
        var store = new SessionStore( PathFor( ) );
        Assert.True( store.Save( session, 0, new Dictionary<AssetId, byte[]> { [id] = bytes } )
            .Success );

        var scene = session.Document.Scenes[0];
        var kinds = KindCatalog.Create( );
        session = HistoryEdits.Commit( session, scene.Id, scene with { Background = new InheritBackground( ) }, "Remove image", kinds ).Value;

        Assert.True( store.Save( session, 1 )
            .Success );

        var loaded = store.Load( );
        Assert.True( loaded.Success );
        var undone = HistoryEdits.Undo( loaded.Value!.Session, scene.Id, kinds ).Value;

        Assert.Equal( id, (( ImageBackground ) undone.Document.Scenes[0].Background).Asset );
        File.Delete( Path.Combine( _root, "Demo.assets", id.Sha256Hex ) );
        loaded = store.Load( );
        Assert.True( loaded.Success, loaded.Error?.ToString( ) );
        Assert.IsType<InheritBackground>( loaded.Value!.Session.Document.Scenes[0].Background );
        Assert.Empty( loaded.Value.Session.Histories[scene.Id].Undo );
        Assert.NotEmpty( loaded.HistoryWarnings );
    }

    /// <summary>
    /// A board set not to save its pages is written without them or the images only they show, and opens empty next time; the session handed
    /// back keeps its pages and holds their images, given or saved before, as the overlay shows them for as long as it runs. The backup is
    /// then the root just written, not the one it replaces, so their images go from the folder.
    /// </summary>
    [Fact]
    public void ABoardThatKeepsItsPagesToItselfIsWrittenWithoutThemOrTheirImages( )
    {
        var (session, id, bytes) = ImageSession( );
        var unsaved = Unsaved( session );
        using var fresh = new SessionStore( PathFor( "Fresh" ) );

        using var written = fresh.Save( unsaved, 0, new Dictionary<AssetId, byte[]> { [id] = bytes } ).Value!;

        using var loaded = fresh.Load( ).Value!;

        Assert.Empty( loaded.Session.Document.PagesOf( BoardId.Whiteboard ) );
        Assert.False( loaded.Session.Document.FindBoard( BoardId.Whiteboard )!.Persist );
        Assert.False( File.Exists( Path.Combine( _root, written.AssetsDir, id.Sha256Hex ) ) );
        Assert.Single( written.Session.Document.PagesOf( BoardId.Whiteboard ) );
        Assert.Equal( bytes, Held( written, id ) );

        using var store = new SessionStore( PathFor( ) );
        using var first = store.Save( session, 0, new Dictionary<AssetId, byte[]> { [id] = bytes } ).Value!;

        using var second = store.Save( unsaved, first.Revision ).Value!;

        using var reloaded = store.Load( ).Value!;

        using var backup = SessionCodec.Decode( File.ReadAllBytes( store.Path + ".bak" ) ).Value!;

        Assert.Single( second.Session.Document.PagesOf( BoardId.Whiteboard ) );
        Assert.Equal( bytes, Held( second, id ) );
        Assert.Empty( reloaded.Session.Document.PagesOf( BoardId.Whiteboard ) );
        Assert.Empty( backup.Session.Document.PagesOf( BoardId.Whiteboard ) );
        Assert.Equal( second.Revision, backup.Revision );
        Assert.False( File.Exists( Path.Combine( _root, second.AssetsDir, id.Sha256Hex ) ) );
    }

    /// <summary>An image only a board not saving its pages shows is held from the folder the session uses, whatever its name.</summary>
    [Fact]
    public void AnImageKeptToItselfIsHeldFromTheFolderTheSessionUses( )
    {
        var (session, id, bytes) = ImageSession( );
        using var store = new SessionStore( PathFor( ) );
        using var first = store.Save( session, 0, new Dictionary<AssetId, byte[]> { [id] = bytes }, "Other.assets" ).Value!;

        using var second = store.Save( Unsaved( session ), first.Revision ).Value!;

        Assert.Equal( "Other.assets", second.AssetsDir );
        Assert.Equal( bytes, Held( second, id ) );
        Assert.False( File.Exists( Path.Combine( _root, "Other.assets", id.Sha256Hex ) ) );
    }

    /// <summary>Bytes given for an image only such a board shows are checked as any others: wrong ones refuse the save, and its file stays.</summary>
    [Fact]
    public void WrongBytesForAnImageKeptToItselfRefuseTheSave( )
    {
        var (session, id, bytes) = ImageSession( );
        using var store = new SessionStore( PathFor( ) );
        using var first = store.Save( session, 0, new Dictionary<AssetId, byte[]> { [id] = bytes } ).Value!;

        var refused = store.Save( Unsaved( session ), first.Revision, new Dictionary<AssetId, byte[]> { [id] = "other pixels"u8.ToArray( ) } );

        Assert.Equal( SaveError.MissingAsset, refused.Error );
        Assert.True( File.Exists( Path.Combine( _root, first.AssetsDir, id.Sha256Hex ) ) );
    }

    /// <summary>
    /// An image known to be missing that only a board not saving its pages shows is still allowed missing in the session handed back, so
    /// turning saving back on saves that session as it stands.
    /// </summary>
    [Fact]
    public void AnImageKnownMissingOnABoardThatIsNotSavedStaysAllowedMissing( )
    {
        var (session, id, _) = ImageSession( );
        using var store = new SessionStore( PathFor( ) );
        using var state = new StoredSession( Unsaved( session ), 0, "Demo.assets", DateTimeOffset.UnixEpoch ) { MissingAssets = [id] };

        using var saved = store.SaveRetained( state, null ).Value!;

        var again = store.SaveRetained( saved with { Session = session }, null );
        using var resaved = again.Value;

        Assert.Contains( id, saved.MissingAssets );
        Assert.True( again.Success, again.Error?.ToString( ) );
    }

    private static Session Unsaved( Session session ) => session with
    {
        Document = session.Document with
        {
            Boards = [.. session.Document.Boards.Select( board => board.Id == BoardId.Whiteboard ? board with { Persist = false } : board )]
        }
    };

    private static byte[] Held( StoredSession stored, AssetId id )
    {
        using var held = new MemoryStream( );
        stored
            .RetainedAssets[id]
            .CopyTo( held, TestContext.Current.CancellationToken );

        return held.ToArray( );
    }

    public void Dispose( ) => Directory.Delete( _root, recursive: true );
}
