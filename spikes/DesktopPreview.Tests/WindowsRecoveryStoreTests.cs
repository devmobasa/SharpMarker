using System.Collections.Immutable;
using System.Security.Cryptography;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Services.Persistence;

namespace SharpMarker.DesktopPreview.Tests;

public sealed class WindowsRecoveryStoreTests
{
    [Fact]
    public async Task MissingImageDirectoryFallsBackToBackupAndAllowsNewImageCheckpoints( )
    {
        Assert.SkipUnless( OperatingSystem.IsWindows( ), "Windows pins the recovery image directory before reading it." );
        using var directory = new PreviewTemporaryDirectory( );
        var (drawing, assets) = SessionAssetTests.ImageDrawing( );
        WriteRoot( directory, PreviewRecoveryStore.PrimaryFile, new( 2, drawing, null, HasChanges: true ) );
        WriteRoot( directory, PreviewRecoveryStore.BackupFile, new( 1, Session.Create( ), null, HasChanges: true ) );

        await using ( var store = PreviewRecoveryStore.Open( directory.Root ) )
        {
            var recovery = store.Load( );
            Assert.Equal( 1, recovery.Snapshot?.Revision );
            Assert.Contains( "recovery image directory is missing", recovery.Warning, StringComparison.Ordinal );

            await store.SaveAsync( new( 3, drawing, null, HasChanges: true ) { NewAssets = assets.ToImmutableDictionary( ) } );
        }

        Assert.Single( Directory.EnumerateFiles( directory.Root, "recovery.json.corrupt-*" ) );
        await using var reopened = PreviewRecoveryStore.Open( directory.Root );
        var latest = reopened.Load( ).Snapshot;
        Assert.Equal( 3, latest?.Revision );
        Assert.Single( latest!.Retained!.RetainedAssets );
    }

    [Fact]
    public async Task FailedImageDirectoryAdmissionKeepsTheStoreReadOnly( )
    {
        Assert.SkipUnless( OperatingSystem.IsWindows( ), "Windows pins the recovery image directory before reading it." );
        using var directory = new PreviewTemporaryDirectory( );
        var (drawing, _) = SessionAssetTests.ImageDrawing( );
        WriteRoot( directory, PreviewRecoveryStore.PrimaryFile, new( 1, drawing, null, HasChanges: true ) );
        File.WriteAllText( directory.File( "recovery-sessions" ), "An unexpected file occupies the image directory." );

        await using var store = PreviewRecoveryStore.Open( directory.Root );
        var recovery = store.Load( );

        Assert.Null( recovery.Snapshot );
        Assert.Contains( "Recovery could not be accessed", recovery.Warning, StringComparison.Ordinal );
        await Assert.ThrowsAsync<IOException>( ( ) => store.SaveAsync( new( 2, Session.Create( ), null, HasChanges: true ) ) );
        Assert.Empty( Directory.EnumerateFiles( directory.Root, "recovery.json.corrupt-*" ) );
    }

    [Fact]
    public async Task PublishedCheckpointLeavesHeldOldImagesAvailableUntilTheirSnapshotIsReleased( )
    {
        Assert.SkipUnless( OperatingSystem.IsWindows( ), "Windows holds image deletions pending until their handles close." );
        using var directory = new PreviewTemporaryDirectory( );
        var (drawing, images) = SessionAssetTests.ImageDrawing( );
        await using ( var initial = PreviewRecoveryStore.Open( directory.Root ) )
        {
            initial.Load( );
            await initial.SaveAsync( new( 1, drawing, null, HasChanges: true ) { NewAssets = images.ToImmutableDictionary( ) } );
        }

        var sidecar = Assert.Single( Directory.GetFiles( directory.File( "recovery-sessions" ), "*.wayscriber" ) );
        var folder = Path.ChangeExtension( sidecar, ".assets" );
        var image = Assert.Single( images );
        var imagePath = Path.Combine( folder, image.Key.Sha256Hex );
        await using var first = PreviewRecoveryStore.Open( directory.Root );
        var loaded = first.Load( ).Snapshot;
        Assert.NotNull( loaded?.Retained );
        using var retained = loaded.Retained.Retain( );
        var next = new PreviewRecoverySnapshot( 2, Session.Create( ), null, HasChanges: true );

        await first.SaveAsync( next, discardPrevious: true );
        Assert.Equal( 2, PreviewRecoveryCodec.Decode( File.ReadAllBytes( directory.File( PreviewRecoveryStore.PrimaryFile ) ) ).Revision );
        Assert.True( File.Exists( sidecar ) );
        Assert.Equal( image.Value, File.ReadAllBytes( imagePath ) );
        await first.DisposeAsync( );

        await using var second = PreviewRecoveryStore.Open( directory.Root );
        second.Load( );
        await second.SaveAsync( next with { Revision = 3 }, discardPrevious: true );
        Assert.True( File.Exists( sidecar ) );
        Assert.Equal( image.Value, File.ReadAllBytes( imagePath ) );

        retained.Dispose( );
        await second.SaveAsync( next with { Revision = 4 }, discardPrevious: true );
        Assert.False( File.Exists( sidecar ) );
        Assert.False( Directory.Exists( folder ) );
    }

    [Fact]
    public async Task PublishedCheckpointKeepsTheOldImageFolderWhileItsSidecarRootIsHeld( )
    {
        Assert.SkipUnless( OperatingSystem.IsWindows( ), "The Windows sidecar root can be held open without delete sharing." );
        using var directory = new PreviewTemporaryDirectory( );
        var (drawing, images) = SessionAssetTests.ImageDrawing( );
        await using var store = PreviewRecoveryStore.Open( directory.Root );
        store.Load( );
        await store.SaveAsync( new( 1, drawing, null, HasChanges: true ) { NewAssets = images.ToImmutableDictionary( ) } );

        var sidecar = Assert.Single( Directory.GetFiles( directory.File( "recovery-sessions" ), "*.wayscriber" ) );
        var folder = Path.ChangeExtension( sidecar, ".assets" );
        var image = Assert.Single( images );
        var imagePath = Path.Combine( folder, image.Key.Sha256Hex );
        var next = new PreviewRecoverySnapshot( 2, Session.Create( ), null, HasChanges: true );
        using ( File.OpenHandle( sidecar, FileMode.Open, FileAccess.Read, FileShare.ReadWrite ) )
        {
            await store.SaveAsync( next, discardPrevious: true );
            Assert.Equal( 2, PreviewRecoveryCodec.Decode( File.ReadAllBytes( directory.File( PreviewRecoveryStore.PrimaryFile ) ) ).Revision );
            Assert.True( File.Exists( sidecar ) );
            Assert.Equal( image.Value, File.ReadAllBytes( imagePath ) );
        }

        await store.SaveAsync( next with { Revision = 3 }, discardPrevious: true );
        Assert.False( File.Exists( sidecar ) );
        Assert.False( Directory.Exists( folder ) );
    }

    [Theory]
    [InlineData( false, 60, 60, 0 )]
    [InlineData( true, 10, 12, 10 )]
    [InlineData( true, 12, 10, 10 )]
    [InlineData( true, 60, 55, 55 )]
    public async Task WindowsCheckpointWritesOnlyTheConfiguredHistoryAndItsReferencedImages( bool persist, int persisted, int runtime, int expected )
    {
        Assert.SkipUnless( OperatingSystem.IsWindows( ), "Windows checkpoints use the configured session history policy." );
        using var directory = new PreviewTemporaryDirectory( );
        var (drawing, newAssets) = DrawingWithHistory( 61 );
        var policy = SessionStorePolicy.From( new AppConfig
        {
            Session = new( ) { PersistHistory = persist, MaxPersistedUndoDepth = persisted },
            Drawing = new( ) { UndoLimit = runtime }
        } );
        await using ( var store = PreviewRecoveryStore.Open( directory.Root ) )
        {
            store.Load( );
            await store.SaveAsync( new( 1, drawing, null, HasChanges: true ) { NewAssets = newAssets.ToImmutableDictionary( ) }, historyPolicy: policy );
        }

        var root = PreviewRecoveryCodec.Decode( File.ReadAllBytes( directory.File( PreviewRecoveryStore.PrimaryFile ) ) );
        AssertHistoryAndImages( drawing, root.Drawing, expected );
        var sidecar = Assert.Single( Directory.EnumerateFiles( directory.File( "recovery-sessions" ), "*.wayscriber" ) );
        using var assetStore = new SessionStore( sidecar );
        using var stored = assetStore.ReadVerified( ).Value;
        Assert.NotNull( stored );
        AssertHistoryAndImages( drawing, stored.Session, expected );
        Assert.Single( stored.RetainedAssets );
    }

    [Fact]
    public async Task StartupTrimsTheWorkingCopyAndArchivesTheOriginalHistoryAndImages( )
    {
        Assert.SkipUnless( OperatingSystem.IsWindows( ), "Windows checkpoints use the configured session history policy." );
        using var directory = new PreviewTemporaryDirectory( );
        var (drawing, newAssets) = DrawingWithHistory( 4 );
        await using ( var store = PreviewRecoveryStore.Open( directory.Root ) )
        {
            store.Load( );
            await store.SaveAsync( new( 1, drawing, null, HasChanges: true ) { NewAssets = newAssets.ToImmutableDictionary( ) } );
        }

        await using var reopened = PreviewRecoveryStore.Open( directory.Root );
        var recovery = reopened.Load( SessionStorePolicy.From( new SessionConfig { PersistHistory = false } ) );
        Assert.Null( recovery.Warning );
        Assert.NotNull( recovery.Snapshot );
        AssertHistoryAndImages( drawing, recovery.Snapshot.Drawing, 0 );
        Assert.Single( recovery.Snapshot.Retained!.RetainedAssets );

        reopened.DeferCheckpoint( recovery.Snapshot );
        await reopened.SaveAsync( new( 2, Session.Create( ), null, HasChanges: true ), discardPrevious: true );

        using var archive = ReadArchive( reopened );
        var id = drawing.Document.ActiveScene;
        Assert.Equal( drawing.Histories[id].Undo.Length, archive.Session.Histories[id].Undo.Length );
        Assert.Equal( drawing.Histories[id].Redo.Length, archive.Session.Histories[id].Redo.Length );
        Assert.Equal( newAssets.Keys.OrderBy( key => key.Sha256Hex ), archive.RetainedAssets.Keys.OrderBy( key => key.Sha256Hex ) );
    }

    [Fact]
    public async Task ExcludingABoardRemovesItsEarlierCheckpointAndImagesFromBothRecoveryCopies( )
    {
        Assert.SkipUnless( OperatingSystem.IsWindows( ), "Windows checkpoints honor the board's save setting." );
        using var directory = new PreviewTemporaryDirectory( );
        var (drawing, images) = DrawingWithHistory( 3 );
        await using var store = PreviewRecoveryStore.Open( directory.Root );
        store.Load( );
        await store.SaveAsync( new( 1, drawing, null, HasChanges: true ) { NewAssets = images.ToImmutableDictionary( ) } );
        var excluded = ExcludeBoard( drawing, BoardId.Whiteboard );

        await store.SaveAsync( new( 2, excluded, null, HasChanges: true ) );

        foreach ( var root in new[] { PreviewRecoveryStore.PrimaryFile, PreviewRecoveryStore.BackupFile } )
        {
            var checkpoint = PreviewRecoveryCodec.Decode( File.ReadAllBytes( directory.File( root ) ) );
            Assert.Equal( 2, checkpoint.Revision );
            AssertExcludedWhiteboard( checkpoint.Drawing, drawing.Document.ActiveScene );
        }

        Assert.Empty( Directory.EnumerateFiles( directory.File( "recovery-sessions" ), "*.wayscriber" ) );
    }

    [Fact]
    public async Task RequiredBlankOverlayPageHasTheSameIdentityInMetadataAndSidecarAfterRetry( )
    {
        Assert.SkipUnless( OperatingSystem.IsWindows( ), "Windows checkpoints honor the board's save setting." );
        using var directory = new PreviewTemporaryDirectory( );
        var (drawing, images) = SessionAssetTests.ImageDrawing( );
        var originalPage = Assert.Single( drawing.Document.PagesOf( BoardId.Overlay ) );
        var excluded = ExcludeBoard( drawing, BoardId.Overlay );
        var snapshot = new PreviewRecoverySnapshot( 1, excluded, null, HasChanges: true ) { NewAssets = images.ToImmutableDictionary( ) };
        var fail = true;
        await using var recovery = PreviewRecoveryStore.Open( directory.Root, ( path, bytes ) =>
        {
            if ( fail )
            {
                throw new IOException( "Injected metadata publication failure after saving the sidecar." );
            }

            PreviewFileIO.Publish( path, bytes );
        } );
        recovery.Load( );
        await Assert.ThrowsAsync<IOException>( ( ) => recovery.SaveAsync( snapshot ) );
        fail = false;
        await recovery.SaveAsync( snapshot );

        var checkpoint = PreviewRecoveryCodec.Decode( File.ReadAllBytes( directory.File( PreviewRecoveryStore.PrimaryFile ) ) );
        var projectedPage = Assert.Single( checkpoint.Drawing.Document.PagesOf( BoardId.Overlay ) );
        Assert.NotEqual( originalPage.Id, projectedPage.Id );
        Assert.Empty( projectedPage.Shapes );
        var path = Assert.Single( Directory.EnumerateFiles( directory.File( "recovery-sessions" ), "*.wayscriber" ) );
        using var sidecar = new SessionStore( path );
        using var stored = sidecar.ReadVerified( ).Value;
        Assert.NotNull( stored );
        Assert.Equal( projectedPage.Id, Assert.Single( stored.Session.Document.PagesOf( BoardId.Overlay ) ).Id );
        Assert.Single( stored.RetainedAssets );
    }

    [Fact]
    public async Task AnInterruptedCheckpointRetainsItsDefaultIdentityAndBackupImages( )
    {
        Assert.SkipUnless( OperatingSystem.IsWindows( ), "Windows uses scoped recovery checkpoints." );
        using var directory = new PreviewTemporaryDirectory( );
        var originalPath = directory.File( "First.wayscriber" );
        var newPath = directory.File( "Second.wayscriber" );
        var (drawing, images) = SessionAssetTests.ImageDrawing( );
        await using ( var recovery = PreviewRecoveryStore.Open( directory.Root ) )
        {
            recovery.Load( );
            await recovery.SaveAsync( new( 1, drawing, originalPath, HasChanges: true )
            {
                IsDefault = true,
                NewAssets = images.ToImmutableDictionary( )
            } );
        }

        await using ( var interrupted = PreviewRecoveryStore.Open( directory.Root, ( _, _ ) => throw new IOException( "Interrupted." ) ) )
        {
            interrupted.Load( );
            await Assert.ThrowsAsync<IOException>( ( ) => interrupted.SaveAsync(
                new( 2, Session.Create( ), newPath, HasChanges: false ) { IsDefault = true, Discarded = true } ) );
        }

        await using var reopened = PreviewRecoveryStore.Open( directory.Root );
        var actual = Assert.IsType<PreviewRecoverySnapshot>( reopened.Load( ).Snapshot );
        Assert.Equal( 1, actual.Revision );
        Assert.Equal( originalPath, actual.FilePath );
        Assert.True( actual.IsDefault );
        Assert.True( actual.HasChanges );
        Assert.False( actual.Discarded );
        Assert.Single( actual.Retained!.RetainedAssets );
    }

    private static void WriteRoot( PreviewTemporaryDirectory directory, string file, PreviewRecoverySnapshot snapshot ) =>
        File.WriteAllBytes( directory.File( file ), PreviewRecoveryCodec.Encode( snapshot ) );

    private static StoredSession ReadArchive( PreviewRecoveryStore store )
    {
        Assert.NotNull( store.ArchivedCheckpoint );
        using var archived = new SessionStore( store.ArchivedCheckpoint.Path );
        var stored = archived.ReadVerified( ).Value;
        Assert.NotNull( stored );

        return stored;
    }

    private static Session ExcludeBoard( Session drawing, BoardId id ) => drawing with
    {
        Document = drawing.Document with
        {
            Boards = [.. drawing.Document.Boards.Select( board => board.Id == id ? board with { Persist = false } : board )]
        }
    };

    private static void AssertExcludedWhiteboard( Session drawing, SceneId page )
    {
        Assert.False( drawing.Document.FindBoard( BoardId.Whiteboard )!.Persist );
        Assert.Empty( drawing.Document.PagesOf( BoardId.Whiteboard ) );
        Assert.Equal( BoardId.Overlay, drawing.Document.Active.Board );
        Assert.DoesNotContain( page, drawing.Histories.Keys );
        Assert.Empty( drawing.Document.Assets );
    }

    private static (Session Drawing, Dictionary<AssetId, byte[]> Assets) DrawingWithHistory( int steps )
    {
        var (drawing, assets) = SessionAssetTests.ImageDrawing( );
        var active = drawing.Document.Active;
        byte[] oldBytes = [2, 4, 6, 8];
        var old = new AssetId( Convert.ToHexStringLower( SHA256.HashData( oldBytes ) ) );
        assets.Add( old, oldBytes );
        var oldPage = active with { Background = new ImageBackground( old ) { Frame = new( 0, 0, 1, 1 ) } };
        var undoPages = new[] { oldPage }.Concat( Enumerable.Range( 1, steps - 1 ).Select( index => active with { Name = $"Undo {index}" } ) ).Append( active );
        var redoPages = new[] { active }.Concat( Enumerable.Range( 1, steps ).Select( index => active with { Name = $"Redo {index}" } ) );
        var history = new SceneHistory( [.. HistorySteps( undoPages )], [.. HistorySteps( redoPages ).Reverse( )] );
        var metadata = drawing.Document.Assets.Add( old, new( old, "image/png", 1, 1, oldBytes.Length ) );

        return (drawing with
        {
            Document = drawing.Document with { Assets = metadata },
            Histories = drawing.Histories.SetItem( active.Id, history )
        }, assets);
    }

    private static IEnumerable<HistoryStep> HistorySteps( IEnumerable<Scene> pages ) =>
        pages.Zip( pages.Skip( 1 ), ( before, after ) => new HistoryStep( "Edit image page", before, after ) );

    private static void AssertHistoryAndImages( Session original, Session restored, int expected )
    {
        var id = original.Document.ActiveScene;
        var originalHistory = original.Histories[id];
        var restoredHistory = restored.Histories[id];
        Assert.Equal( original.Document.Active.Background, restored.Document.Active.Background );
        Assert.Equal( originalHistory.Undo.TakeLast( expected ).Select( step => step.Before.Name ), restoredHistory.Undo.Select( step => step.Before.Name ) );
        Assert.Equal( originalHistory.Redo.TakeLast( expected ).Select( step => step.After.Name ), restoredHistory.Redo.Select( step => step.After.Name ) );
        Assert.Equal( Assert.IsType<ImageBackground>( original.Document.Active.Background ).Asset, Assert.Single( restored.Document.Assets ).Key );
    }
}
