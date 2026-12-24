using System.Security.Cryptography;
using SharpMarker.Config.Storage;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.Interaction.Sessions;
using SharpMarker.Services.Persistence;
using SharpMarker.TestSupport;

namespace SharpMarker.App.Tests;

/// <summary>What Clear leaves on disk: the whole drawing in one recovery copy, and nothing of it beside the empty session that took its file.</summary>
public sealed class ClearInPlaceTests : IDisposable
{
    private const string RecoveryPattern = "*.recovery-*.wayscriber";

    private static readonly IComparer<AssetId> ImageOrder =
        Comparer<AssetId>.Create( ( left, right ) => string.CompareOrdinal( left.Sha256Hex, right.Sha256Hex ) );

    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory( "sm-clear-in-place-" );

    private string SessionPath => Path.Combine( _root.FullName, "Lecture.wayscriber" );

    private string BackupPath => SessionPath + ".bak";

    /// <summary>A backup from before is there in each case; with backups off, the empty session replaces it all the same.</summary>
    [Theory]
    [InlineData( true )]
    [InlineData( false )]
    public void NothingOfTheDrawingStaysInTheBackupOrTheImageFolder( bool keepsBackup )
    {
        var images = SaveDrawingTwice( );
        using var snapshot = Load( SessionPath );
        Assert.True( File.Exists( BackupPath ) );
        var input = Input( snapshot ) with { Policy = SessionStorePolicy.Default with { KeepBackup = keepsBackup } };

        using var delivered = SessionFileWork.Run( input, TestContext.Current.CancellationToken );

        Assert.True( delivered.Result.Success, delivered.Result.Error?.ToString( ) );
        Assert.False( delivered.Result.CleanupPending );
        using var backup = SessionCodec.Decode( File.ReadAllBytes( BackupPath ) ).Value;
        AssertEmpty( backup );
        using var emptied = Load( SessionPath );
        AssertEmpty( emptied );
        Assert.Equal( snapshot.Session.Info.Id, emptied.Session.Info.Id );
        Assert.All( images, id => Assert.False( File.Exists( ImagePath( id ) ) ) );
    }

    [Fact]
    public void TheRecoveryCopyOpensWithEveryImageUnderAnIdOfItsOwn( )
    {
        var images = SaveDrawingTwice( );
        using var snapshot = Load( SessionPath );

        using var delivered = SessionFileWork.Run( Input( snapshot ), TestContext.Current.CancellationToken );

        Assert.True( delivered.Result.Success, delivered.Result.Error?.ToString( ) );
        var recovery = Assert.Single( _root.GetFiles( RecoveryPattern ) ).FullName;
        Assert.Equal( delivered.RecoveryPath, recovery );
        AssertWholeDrawing( recovery, images );
        using var copy = Load( recovery );
        Assert.NotEqual( snapshot.Session.Info.Id, copy.Session.Info.Id );
    }

    /// <summary>The process ends once the recovery copy is complete and before the empty session is written.</summary>
    [Fact]
    public void ACrashAfterTheRecoveryCopyLeavesTheDrawingInItsFileAndInTheCopy( )
    {
        var images = SaveDrawingTwice( );
        using var snapshot = Load( SessionPath );
        var faults = new SessionFileWorkTests.ClearFaults( SessionPath, failSaveBack: false, published: false );
        var files = faults.Files with
        {
            WriteNewFile = ( file, write ) =>
            {
                if ( faults.OriginalBytes is not null )
                {
                    throw new ProcessEndedException( );
                }

                faults.Files.WriteNewFile( file, write );
            }
        };

        Assert.Throws<ProcessEndedException>( ( ) => SessionFileWork.Run( Input( snapshot ) with { Files = files }, TestContext.Current.CancellationToken ) );

        Assert.Equal( faults.OriginalBytes, File.ReadAllBytes( SessionPath ) );
        AssertWholeDrawing( SessionPath, images );
        var catalogue = new SessionCatalogue( Path.Combine( _root.FullName, "found.json" ) );
        var found = Assert.Single( RecoverySessions.Discover( _root.FullName, catalogue ) );
        AssertWholeDrawing( found.Path, images );
    }

    /// <summary>
    /// An image that cannot be deleted yet does not undo a finished Clear. The result says that cleanup is not done, and the next save does it.
    /// </summary>
    [Fact]
    public void AnImageThatCannotBeDeletedYetLeavesTheClearDoneAndGoesWithTheNextSave( )
    {
        var images = SaveDrawingTwice( );
        using var snapshot = Load( SessionPath );
        var durable = FileOperations.Durable;
        var files = durable with { Delete = file => DeleteUnlessImage( durable, file ) };

        using var delivered = SessionFileWork.Run( Input( snapshot ) with { Files = files }, TestContext.Current.CancellationToken );

        Assert.True( delivered.Result.Success, delivered.Result.Error?.ToString( ) );
        Assert.True( delivered.Result.CleanupPending );
        var active = delivered.Result.Active!.Value;
        AssertEmpty( active );
        AssertWholeDrawing( delivered.RecoveryPath!, images );

        using var store = new SessionStore( SessionPath );
        using var next = store.Save( active.Session, active.Revision ).Value;

        Assert.NotNull( next );
        Assert.All( images, id => Assert.False( File.Exists( ImagePath( id ) ) ) );
    }

    /// <summary>Another program saves the drawing's file while the recovery copy is written. Its file stays, and so does the copy.</summary>
    [Fact]
    public void AFileChangedDuringTheCopyIsNotClearedAndTheCopyStays( )
    {
        var images = SaveDrawingTwice( );
        using var snapshot = Load( SessionPath );
        var foreign = SessionCodec.Encode( Session.Create( "Foreign" ), revision: 9, "Lecture.assets", DateTimeOffset.UtcNow );
        var faults = new SessionFileWorkTests.ClearFaults( SessionPath, failSaveBack: false, published: false );
        var files = faults.Files with
        {
            Delete = file =>
            {
                faults.Files.Delete( file );
                if ( faults.OriginalBytes is not null )
                {
                    File.WriteAllBytes( SessionPath, foreign );
                }
            }
        };

        using var delivered = SessionFileWork.Run( Input( snapshot ) with { Files = files }, TestContext.Current.CancellationToken );

        Assert.Equal( SaveError.Conflict, delivered.Result.SaveError );
        Assert.Equal( foreign, File.ReadAllBytes( SessionPath ) );
        AssertWholeDrawing( delivered.RecoveryPath!, images );
    }

    public void Dispose( ) => _root.Delete( true );

    private SessionFileInput Input( StoredSession snapshot ) =>
        SessionFileWorkTests.Input( _root, SessionFileAction.Clear, SessionPath, snapshot, Session.Create( "Lecture" ) );

    private string ImagePath( AssetId id ) => Path.Combine( _root.FullName, "Lecture.assets", id.Sha256Hex );

    /// <summary>A drawing with two images, saved twice so that a backup holds it too.</summary>
    private AssetId[] SaveDrawingTwice( )
    {
        var (drawing, images) = SessionPathFixture.Drawing( );
        var png = ScenePngBuilder.Padded( 256, 2 );
        var second = new AssetId( Convert.ToHexStringLower( SHA256.HashData( png ) ) );
        var imported = ImageSceneEdits.Import( drawing, new( second, "image/png", 1, 1, png.Length ), "Second", KindCatalog.Create( ) );
        Assert.True( imported.Success );
        images[second] = png;
        SessionPathFixture.Save( SessionPath, imported.Value, images );
        Assert.All( images.Keys, id => Assert.True( File.Exists( ImagePath( id ) ) ) );

        return [.. images.Keys];
    }

    private static StoredSession Load( string path )
    {
        using var store = new SessionStore( path );
        var loaded = store.Load( );
        Assert.True( loaded.Success, loaded.Error?.ToString( ) );

        return loaded.Value!;
    }

    private static void AssertWholeDrawing( string path, AssetId[] images )
    {
        using var loaded = Load( path );

        Assert.Single( loaded.Session.Document.Scenes.SelectMany( scene => scene.Shapes ) );
        Assert.Empty( loaded.MissingAssets );
        Assert.Equal( images.Order( ImageOrder ), loaded.RetainedAssets.Keys.Order( ImageOrder ) );
    }

    private static void AssertEmpty( StoredSession? stored )
    {
        Assert.NotNull( stored );
        Assert.Empty( stored.Session.Document.Scenes.SelectMany( scene => scene.Shapes ) );
        Assert.Empty( stored.Session.Document.Assets );
    }

    private static void DeleteUnlessImage( FileOperations durable, string file )
    {
        if ( Path.GetFileName( Path.GetDirectoryName( file ) ) == "Lecture.assets" )
        {
            throw new IOException( "Injected image deletion failure." );
        }

        durable.Delete( file );
    }

    private sealed class ProcessEndedException : Exception;
}
