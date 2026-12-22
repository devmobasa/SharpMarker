using SharpMarker.Domain;
using SharpMarker.Services.Persistence;

namespace SharpMarker.Services.Tests;

/// <summary>Moving a session away from beside its damaged copies: the copies and the image folder they may need stay where they are.</summary>
public sealed class SessionDamagedCopyRemovalTests : IDisposable
{
    private const string DamagedText = "{ damaged";

    private readonly string _root = Directory.CreateTempSubdirectory( "sm-damaged-removal-" ).FullName;

    private string SessionPath => Path.Combine( _root, "Lecture.wayscriber" );

    private string DamagedPath => SessionPath + ".damaged-0123456789abcdef0123456789abcdef";

    [Theory]
    [InlineData( true )]
    [InlineData( false )]
    public void ClearAndRenameMoveTheSessionAndLeaveTheDamagedCopy( bool clear )
    {
        using var store = new SessionStore( SessionPath );
        var (image, saved) = SaveDrawing( store );
        using var owned = saved;
        var operations = new SessionOperations( );

        var moved = clear
            ? SessionClearing.Clear( store, saved, operations ).Result
            : operations.Rename( store, saved, Path.Combine( _root, "Moved.wayscriber" ) );

        using var active = moved.Active?.Value;
        Assert.True( moved.Success, moved.Error?.ToString( ) );
        Assert.False( moved.CleanupPending );
        Assert.Single( active!.RetainedAssets );
        Assert.False( File.Exists( SessionPath ) );
        Assert.False( File.Exists( SessionPath + ".bak" ) );
        AssertKept( image );
        Assert.Single( Directory.GetFiles( _root, "*.wayscriber" ) );
    }

    /// <summary>The kept folder belongs to the damaged copies, so the next session at the path, with an id of its own, uses another one.</summary>
    [Theory]
    [InlineData( true )]
    [InlineData( false )]
    public void ANewSessionAtTheClearedPathSavesIntoAFolderOfItsOwn( bool created )
    {
        using var store = new SessionStore( SessionPath );
        var (image, saved) = SaveDrawing( store );
        using var owned = saved;
        var operations = new SessionOperations( );
        SessionClearing.Clear( store, saved, operations ).Result.Active?.Value.Dispose( );
        var (session, id, bytes) = SessionStoreTests.ImageSession( );
        var images = new Dictionary<AssetId, byte[]> { [id] = bytes };

        using var next = created ? operations.Create( SessionPath, initial: session, newAssets: images ).Active?.Value : store.Save( session, 0, images ).Value;

        Assert.NotNull( next );
        Assert.NotEqual( "Lecture.assets", next.AssetsDir );
        using var again = store.Save( next.Session, next.Revision ).Value;
        Assert.NotNull( again );
        using var reopened = store.Load( ).Value;
        Assert.NotNull( reopened );
        AssertKept( image );
    }

    public void Dispose( ) => Directory.Delete( _root, recursive: true );

    private (AssetId Image, StoredSession Saved) SaveDrawing( SessionStore store )
    {
        var (session, id, bytes) = SessionStoreTests.ImageSession( );
        using var first = store.Save( session, 0, new Dictionary<AssetId, byte[]> { [id] = bytes } ).Value;
        Assert.NotNull( first );
        var second = store.Save( first.Session, first.Revision ).Value;
        Assert.NotNull( second );
        File.WriteAllText( DamagedPath, DamagedText );

        return (id, second);
    }

    private void AssertKept( AssetId image )
    {
        Assert.Equal( DamagedText, File.ReadAllText( DamagedPath ) );
        Assert.True( File.Exists( Path.Combine( _root, "Lecture.assets", image.Sha256Hex ) ) );
    }
}
