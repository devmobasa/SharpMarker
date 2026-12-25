using System.Collections.Immutable;
using Avalonia.Headless.XUnit;
using SharpMarker.Config;
using SharpMarker.Config.Storage;
using SharpMarker.Domain;
using SharpMarker.Services.Persistence;

namespace SharpMarker.Desktop.Tests;

public sealed class LegacyCheckpointImporterTests
{
    [Fact]
    public void ReturnsNoneWhenNoCheckpointFilesExist( )
    {
        using var directory = new PreviewTemporaryDirectory( );

        var result = LegacyCheckpointImporter.Import( directory.Root );

        Assert.Equal( LegacyCheckpointImportStatus.None, result.Status );
        Assert.Null( result.Entry );
        Assert.False( File.Exists( directory.File( LegacyCheckpointImporter.LockFile ) ) );
    }

    [Fact]
    public async Task ImportsValidCheckpointPairWithInkImagesAndUndoHistoryAndRenamesBothToImported( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var (drawing, images) = DrawingWithInkImageAndUndo( );
        var expectedShapeIds = drawing.Document.Active.Shapes
            .Select( shape => shape.Id )
            .ToArray( );
        var expectedUndo = drawing.Histories[drawing.Document.ActiveScene].Undo;
        var expectedImage = Assert.Single( images );

        await WriteCheckpointPairAsync( directory.Root, drawing, images, revision: 2 );

        var result = LegacyCheckpointImporter.Import( directory.Root );

        Assert.Equal( LegacyCheckpointImportStatus.Imported, result.Status );
        Assert.NotNull( result.Entry );
        Assert.False( result.UsedBackup );
        Assert.True( File.Exists( directory.File( LegacyCheckpointImporter.PrimaryFile + LegacyCheckpointImporter.ImportedSuffix ) ) );
        Assert.True( File.Exists( directory.File( LegacyCheckpointImporter.BackupFile + LegacyCheckpointImporter.ImportedSuffix ) ) );
        Assert.False( File.Exists( directory.File( LegacyCheckpointImporter.PrimaryFile ) ) );
        Assert.False( File.Exists( directory.File( LegacyCheckpointImporter.BackupFile ) ) );

        var paths = AppPaths.ForProfile( directory.Root );
        var catalogue = new SessionCatalogue( paths.Catalogue ).Load( );
        var listed = Assert.Single( catalogue.Entries );
        Assert.Equal( result.Entry.Path, listed.Entry.Path );

        using var store = new SessionStore( result.Entry.Path );
        var loaded = store.Load( allowMissingImages: true );
        using var stored = loaded.Value;
        Assert.True( loaded.Success );
        Assert.NotNull( stored );

        var actualShapeIds = stored.Session.Document.Active.Shapes
            .Select( shape => shape.Id )
            .ToArray( );
        Assert.Equal( expectedShapeIds, actualShapeIds );
        Assert.Equal( expectedUndo.Length, stored.Session.Histories[stored.Session.Document.ActiveScene].Undo.Length );
        Assert.Empty( stored.MissingAssets );

        var retained = Assert.Single( stored.RetainedAssets );
        Assert.Equal( expectedImage.Key, retained.Key );
        using var pixels = new MemoryStream( );
        retained.Value.CopyTo( pixels, TestContext.Current.CancellationToken );
        Assert.Equal( expectedImage.Value, pixels.ToArray( ) );
    }

    [Fact]
    public async Task FallsBackToBackupWhenPrimaryIsDamagedAndRenamesBothToImported( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var (drawing, images) = DrawingWithInkImageAndUndo( );
        await WriteCheckpointPairAsync( directory.Root, drawing, images, revision: 1 );
        File.WriteAllText( directory.File( LegacyCheckpointImporter.PrimaryFile ), "{damaged" );

        var result = LegacyCheckpointImporter.Import( directory.Root );

        Assert.Equal( LegacyCheckpointImportStatus.Imported, result.Status );
        Assert.True( result.UsedBackup );
        Assert.NotNull( result.Entry );
        Assert.True( File.Exists( result.Entry.Path ) );
        Assert.True( File.Exists( directory.File( LegacyCheckpointImporter.PrimaryFile + LegacyCheckpointImporter.ImportedSuffix ) ) );
        Assert.True( File.Exists( directory.File( LegacyCheckpointImporter.BackupFile + LegacyCheckpointImporter.ImportedSuffix ) ) );
        Assert.Equal( "{damaged", File.ReadAllText( directory.File( LegacyCheckpointImporter.PrimaryFile + LegacyCheckpointImporter.ImportedSuffix ) ) );

        var catalogue = new SessionCatalogue( AppPaths.ForProfile( directory.Root ).Catalogue ).Load( );
        Assert.Single( catalogue.Entries );
    }

    [Fact]
    public void ReportsFailureAndLeavesBothFilesUntouchedWhenBothAreDamaged( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        File.WriteAllText( directory.File( LegacyCheckpointImporter.PrimaryFile ), "{broken-primary" );
        File.WriteAllText( directory.File( LegacyCheckpointImporter.BackupFile ), "{broken-backup" );

        var result = LegacyCheckpointImporter.Import( directory.Root );

        Assert.Equal( LegacyCheckpointImportStatus.Failed, result.Status );
        Assert.Null( result.Entry );
        Assert.NotNull( result.Error );
        Assert.Equal( "{broken-primary", File.ReadAllText( directory.File( LegacyCheckpointImporter.PrimaryFile ) ) );
        Assert.Equal( "{broken-backup", File.ReadAllText( directory.File( LegacyCheckpointImporter.BackupFile ) ) );
        Assert.False( File.Exists( directory.File( LegacyCheckpointImporter.PrimaryFile + LegacyCheckpointImporter.ImportedSuffix ) ) );
        Assert.False( File.Exists( directory.File( LegacyCheckpointImporter.BackupFile + LegacyCheckpointImporter.ImportedSuffix ) ) );
    }

    [Fact]
    public void SkipsDiscardedCheckpointWithoutWritingRecentSessionAndRenamesToImported( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var defaultPath = AppPaths.ForProfile( directory.Root ).DefaultSession;
        var snapshot = new PreviewRecoverySnapshot( 1, Session.Create( ), defaultPath, HasChanges: false )
        {
            IsDefault = true,
            Discarded = true
        };
        WriteCheckpointPair( directory.Root, snapshot );

        var result = LegacyCheckpointImporter.Import( directory.Root );

        Assert.Equal( LegacyCheckpointImportStatus.Skipped, result.Status );
        Assert.Null( result.Entry );
        Assert.Empty( new SessionCatalogue( AppPaths.ForProfile( directory.Root ).Catalogue ).Load( ).Entries );
        Assert.True( File.Exists( directory.File( LegacyCheckpointImporter.PrimaryFile + LegacyCheckpointImporter.ImportedSuffix ) ) );
        Assert.True( File.Exists( directory.File( LegacyCheckpointImporter.BackupFile + LegacyCheckpointImporter.ImportedSuffix ) ) );
    }

    [Fact]
    public void SkipsCleanCheckpointWithoutWritingRecentSessionAndRenamesToImported( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        using var drawing = new PreviewSession( );
        drawing.AddTestScene( );
        WriteCheckpointPair( directory.Root, new( 1, drawing.Snapshot, null, HasChanges: false ) );

        var result = LegacyCheckpointImporter.Import( directory.Root );

        Assert.Equal( LegacyCheckpointImportStatus.Skipped, result.Status );
        Assert.Null( result.Entry );
        Assert.Empty( new SessionCatalogue( AppPaths.ForProfile( directory.Root ).Catalogue ).Load( ).Entries );
        Assert.True( File.Exists( directory.File( LegacyCheckpointImporter.PrimaryFile + LegacyCheckpointImporter.ImportedSuffix ) ) );
        Assert.True( File.Exists( directory.File( LegacyCheckpointImporter.BackupFile + LegacyCheckpointImporter.ImportedSuffix ) ) );
    }

    [Fact]
    public async Task ReportsFailureAndLeavesFilesUntouchedWhenRecoveryLockIsBusy( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var (drawing, images) = DrawingWithInkImageAndUndo( );
        await WriteCheckpointPairAsync( directory.Root, drawing, images, revision: 1 );
        var primaryBefore = File.ReadAllBytes( directory.File( LegacyCheckpointImporter.PrimaryFile ) );
        var backupBefore = File.ReadAllBytes( directory.File( LegacyCheckpointImporter.BackupFile ) );

        using var busyLock = HoldRecoveryLock( directory.File( LegacyCheckpointImporter.LockFile ) );
        var result = LegacyCheckpointImporter.Import( directory.Root );

        Assert.Equal( LegacyCheckpointImportStatus.Failed, result.Status );
        Assert.Null( result.Entry );
        Assert.NotNull( result.Error );
        Assert.Equal( primaryBefore, File.ReadAllBytes( directory.File( LegacyCheckpointImporter.PrimaryFile ) ) );
        Assert.Equal( backupBefore, File.ReadAllBytes( directory.File( LegacyCheckpointImporter.BackupFile ) ) );
        Assert.False( File.Exists( directory.File( LegacyCheckpointImporter.PrimaryFile + LegacyCheckpointImporter.ImportedSuffix ) ) );
        Assert.False( File.Exists( directory.File( LegacyCheckpointImporter.BackupFile + LegacyCheckpointImporter.ImportedSuffix ) ) );
    }

    [Fact]
    public async Task ReportsFailureAndLeavesFilesUntouchedWhenWriteFailsDuringImport( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var (drawing, images) = DrawingWithInkImageAndUndo( );
        await WriteCheckpointPairAsync( directory.Root, drawing, images, revision: 1 );
        var primaryBefore = File.ReadAllBytes( directory.File( LegacyCheckpointImporter.PrimaryFile ) );
        var backupBefore = File.ReadAllBytes( directory.File( LegacyCheckpointImporter.BackupFile ) );

        var paths = AppPaths.ForProfile( directory.Root );
        var failingOps = FileOperations.Durable with
        {
            WriteNewFile = ( path, write ) =>
            {
                if ( path.StartsWith( paths.SessionsDirectory, StringComparison.OrdinalIgnoreCase ) )
                {
                    throw new IOException( "Simulated disk full." );
                }

                FileOperations.Durable.WriteNewFile( path, write );
            }
        };

        var result = LegacyCheckpointImporter.Import( directory.Root, paths, failingOps );

        Assert.Equal( LegacyCheckpointImportStatus.Failed, result.Status );
        Assert.Null( result.Entry );
        Assert.NotNull( result.Error );
        Assert.Equal( primaryBefore, File.ReadAllBytes( directory.File( LegacyCheckpointImporter.PrimaryFile ) ) );
        Assert.Equal( backupBefore, File.ReadAllBytes( directory.File( LegacyCheckpointImporter.BackupFile ) ) );
        Assert.False( File.Exists( directory.File( LegacyCheckpointImporter.PrimaryFile + LegacyCheckpointImporter.ImportedSuffix ) ) );
        Assert.False( File.Exists( directory.File( LegacyCheckpointImporter.BackupFile + LegacyCheckpointImporter.ImportedSuffix ) ) );
    }

    [Fact]
    public async Task AvoidsOverwritingExistingImportedFilesByPickingAFreeSuffix( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var (drawing, images) = DrawingWithInkImageAndUndo( );
        var existingImported = directory.File( LegacyCheckpointImporter.PrimaryFile + LegacyCheckpointImporter.ImportedSuffix );
        File.WriteAllText( existingImported, "earlier-import" );
        await WriteCheckpointPairAsync( directory.Root, drawing, images, revision: 1 );

        var result = LegacyCheckpointImporter.Import( directory.Root );

        Assert.Equal( LegacyCheckpointImportStatus.Imported, result.Status );
        Assert.Equal( "earlier-import", File.ReadAllText( existingImported ) );
        Assert.True( File.Exists( existingImported + "-2" ) );
        Assert.False( File.Exists( directory.File( LegacyCheckpointImporter.PrimaryFile ) ) );
    }

    [AvaloniaFact]
    public async Task StartupImportsDirtyLegacyCheckpointAndPreservesStatusAndRecoveryNotice( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var (drawing, images) = DrawingWithInkImageAndUndo( );
        await WriteCheckpointPairAsync( directory.Root, drawing, images, revision: 2 );

        using var session = new PreviewSession( );
        using var panel = PanelTestFactory.Create( true, ( ) => { }, session, settingsPath: directory.File( "settings.json" ), windowedSample: false );
        try
        {
            await panel.InitializeRecoveryAsync( );

            var paths = AppPaths.ForProfile( directory.Root );
            var archived = Assert.Single( Directory.GetFiles( paths.SessionsDirectory, "*.recovery-*.wayscriber" ) );
            Assert.Contains( Path.GetFileName( archived ), (( IPreviewRecoveryHost ) panel).RecoveryStatus, StringComparison.Ordinal );
            Assert.Contains( session.Controller.Build( ), node => node.Key.Owner == "recoveries:dismiss" );
            Assert.False( File.Exists( directory.File( LegacyCheckpointImporter.PrimaryFile ) ) );
            Assert.True( File.Exists( directory.File( LegacyCheckpointImporter.PrimaryFile + LegacyCheckpointImporter.ImportedSuffix ) ) );
        }
        finally
        {
            await panel.CloseRecoveryAsync( );
        }
    }

    [AvaloniaFact]
    public async Task StartupHonorsLegacyDiscardedDefaultCheckpointOnceWithoutDeletingDefault( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var paths = AppPaths.ForProfile( directory.Root );
        using ( var original = new PreviewSession( ) )
        {
            original.AddTestScene( );
            using var store = new SessionStore( paths.DefaultSession );
            using var saved = store.Save( original.Snapshot, 0 ).Value;
            Assert.NotNull( saved );
        }

        var defaultBytes = File.ReadAllBytes( paths.DefaultSession );
        var discarded = new PreviewRecoverySnapshot( 1, Session.Create( ), paths.DefaultSession, HasChanges: false )
        {
            IsDefault = true,
            Discarded = true
        };
        WriteCheckpointPair( directory.Root, discarded );

        using ( var firstSession = new PreviewSession( ) )
        {
            using var firstPanel = PanelTestFactory.Create( true, ( ) => { }, firstSession,
                settingsPath: directory.File( "settings.json" ), windowedSample: false );
            try
            {
                await firstPanel.InitializeRecoveryAsync( );

                Assert.Empty( firstSession.Snapshot.Document.Active.Shapes );
                Assert.Equal( defaultBytes, File.ReadAllBytes( paths.DefaultSession ) );
                Assert.False( File.Exists( directory.File( LegacyCheckpointImporter.PrimaryFile ) ) );
                Assert.True( File.Exists( directory.File( LegacyCheckpointImporter.PrimaryFile + LegacyCheckpointImporter.ImportedSuffix ) ) );
            }
            finally
            {
                await firstPanel.CloseRecoveryAsync( );
            }
        }

        using var secondSession = new PreviewSession( );
        using var secondPanel = PanelTestFactory.Create( true, ( ) => { }, secondSession,
            settingsPath: directory.File( "settings.json" ), windowedSample: false );
        try
        {
            await secondPanel.InitializeRecoveryAsync( );

            Assert.Single( secondSession.Snapshot.Document.Active.Shapes );
        }
        finally
        {
            await secondPanel.CloseRecoveryAsync( );
        }
    }

    private static (Session Drawing, Dictionary<AssetId, byte[]> Images) DrawingWithInkImageAndUndo( )
    {
        var (drawing, images) = SessionAssetTests.ImageDrawing( );
        using var host = new PreviewSession( );
        host.Restore( drawing );
        host.AddTestScene( );

        Assert.NotEmpty( host.Snapshot.Document.Assets );
        Assert.NotEmpty( host.Snapshot.Document.Active.Shapes );
        Assert.NotEmpty( host.Snapshot.Histories[host.Snapshot.Document.ActiveScene].Undo );

        return (host.Snapshot, images);
    }

    private static Task WriteCheckpointPairAsync(
        string root,
        Session drawing,
        Dictionary<AssetId, byte[]> images,
        long revision )
    {
        var snapshot = new PreviewRecoverySnapshot( revision, drawing, null, HasChanges: true )
        {
            NewAssets = images.ToImmutableDictionary( )
        };
        WriteCheckpointPair( root, snapshot );

        return Task.CompletedTask;
    }

    private static void WriteCheckpointPair( string root, PreviewRecoverySnapshot snapshot )
    {
        if ( !snapshot.Drawing.Document.Assets.IsEmpty )
        {
            var checkpoints = Path.Combine( root, "recovery-sessions" );
            Directory.CreateDirectory( checkpoints );
            var path = Path.Combine( checkpoints, $"{snapshot.Drawing.Info.Id:N}-{snapshot.Revision}.{PreviewSessionFileNames.Extension}" );
            using var store = new SessionStore( path );
            var saved = store.Save( snapshot.Drawing, 0, snapshot.NewAssets );
            Assert.True( saved.Success );
            saved.Value!.Dispose( );
        }

        var bytes = PreviewRecoveryCodec.Encode( snapshot );
        File.WriteAllBytes( Path.Combine( root, LegacyCheckpointImporter.PrimaryFile ), bytes );
        File.WriteAllBytes( Path.Combine( root, LegacyCheckpointImporter.BackupFile ), bytes );
    }

    private static IDisposable HoldRecoveryLock( string path )
    {
        if ( OperatingSystem.IsWindows( ) )
        {
            var owned = NativeFiles.TryLock( path );
            Assert.NotNull( owned );

            return owned;
        }

        return new FileStream( path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None );
    }
}
