using SharpMarker.Config.Storage;
using SharpMarker.Domain;
using SharpMarker.Services.Persistence;

namespace SharpMarker.Services.Tests;

/// <summary>
/// A session whose image folder is missing or belongs to another file still opens, and saving it never shares or changes the other file's
/// folder. Users get there by renaming, copying or restoring only the session file.
/// </summary>
public sealed class SessionForeignFolderTests : IDisposable
{
    /// <summary>Without links, as the store names its files; the temporary folder of macOS is below one.</summary>
    private readonly string _root = NativeFiles.ResolvePath( Directory.CreateTempSubdirectory( "sm-foreign-folder-" ).FullName );

    private string PathFor( string name ) => Path.Combine( _root, name + ".wayscriber" );

    private string FolderFor( string name ) => Path.Combine( _root, name + ".assets" );

    [Theory]
    [InlineData( true )]
    [InlineData( false )]
    public void ARenamedOrCopiedRootOpensWithItsImagesAndSavesIntoAFolderOfItsOwn( bool copied )
    {
        var (session, id, bytes) = SaveOriginal( );
        var original = File.ReadAllBytes( PathFor( "Original" ) );
        MoveRoot( "Renamed", keepOriginal: copied );
        var before = Contents( FolderFor( "Original" ) );
        using var store = new SessionStore( PathFor( "Renamed" ) );

        using var opened = Opened( store );
        using var saved = Saved( store, opened );
        using var again = Saved( store, saved );

        Assert.Equal( session.Document.Scenes.Length, opened.Session.Document.Scenes.Length );
        Assert.Empty( opened.MissingAssets );
        Assert.Equal( before, Contents( FolderFor( "Original" ) ) );
        Assert.NotEqual( session.Info.Id, saved.Session.Info.Id );
        Assert.Equal( saved.Session.Info.Id, again.Session.Info.Id );
        Assert.NotEqual( "Original.assets", again.AssetsDir );
        Assert.Equal( bytes, File.ReadAllBytes( Path.Combine( _root, again.AssetsDir, id.Sha256Hex ) ) );
        using var verified = store.ReadVerified( ).Value;
        Assert.NotNull( verified );
        if ( copied )
        {
            Assert.Equal( original, File.ReadAllBytes( PathFor( "Original" ) ) );
        }
    }

    /// <summary>The image a copied file drops must stay with the file it was copied from.</summary>
    [Fact]
    public void RemovingAnImageFromACopiedRootKeepsItForTheOriginal( )
    {
        SaveOriginal( );
        MoveRoot( "Copied", keepOriginal: true );
        using var store = new SessionStore( PathFor( "Copied" ) );
        using var opened = Opened( store );

        using var first = store.SaveRetained( opened with { Session = Session.Create( ) with { Info = opened.Session.Info } }, null ).Value!;
        using var second = Saved( store, first );
        using var third = Saved( store, second );

        using var original = new SessionStore( PathFor( "Original" ) );
        using var intact = original.Load( ).Value;
        Assert.Empty( third.RetainedAssets );
        Assert.NotNull( intact );
    }

    [Theory]
    [InlineData( true )]
    [InlineData( false )]
    public void ARootWithoutItsFolderOpensAndTheNextSaveMakesTheFolderAgain( bool image )
    {
        using var store = new SessionStore( PathFor( "Original" ) );
        var (session, _, _) = image ? SaveOriginal( ) : (SavePlain( store ), default, []);
        Directory.Delete( FolderFor( "Original" ), recursive: true );

        using var opened = Opened( store );
        using var saved = Saved( store, opened );

        Assert.Equal( image ? 1 : 0, opened.MissingAssets.Count );
        Assert.Equal( session.Info.Id, saved.Session.Info.Id );
        Assert.Equal( "Original.assets", saved.AssetsDir );
        Assert.True( Directory.Exists( FolderFor( "Original" ) ) );
        using var reopened = Opened( store );
        Assert.Equal( opened.MissingAssets, reopened.MissingAssets );
    }

    [Fact]
    public void ARenamedRootWithoutAnyFolderSavesIntoAFolderOfItsOwn( )
    {
        SaveOriginal( );
        MoveRoot( "Renamed", keepOriginal: false );
        Directory.Delete( FolderFor( "Original" ), recursive: true );
        using var store = new SessionStore( PathFor( "Renamed" ) );

        using var opened = Opened( store );
        using var saved = Saved( store, opened );

        Assert.Single( opened.MissingAssets );
        Assert.Equal( opened.MissingAssets, saved.MissingAssets );
        Assert.False( Directory.Exists( FolderFor( "Original" ) ) );
    }

    /// <summary>The folder was renamed with the file, so its images are there under the new name although the file still names the old one.</summary>
    [Fact]
    public void ARootRenamedWithItsFolderFindsItsImages( )
    {
        var (_, id, bytes) = SaveOriginal( );
        MoveRoot( "Renamed", keepOriginal: false );
        Directory.Move( FolderFor( "Original" ), FolderFor( "Renamed" ) );
        using var store = new SessionStore( PathFor( "Renamed" ) );

        using var opened = Opened( store );
        using var saved = Saved( store, opened );

        Assert.Empty( opened.MissingAssets );
        Assert.Equal( bytes, File.ReadAllBytes( Path.Combine( _root, saved.AssetsDir, id.Sha256Hex ) ) );
    }

    [Fact]
    public void AFailedSaveIsTriedAgainInTheSameFolder( )
    {
        SaveOriginal( );
        MoveRoot( "Renamed", keepOriginal: false );
        var path = PathFor( "Renamed" );
        var files = FileOperations.Durable;
        var failing = files with { Move = ( source, destination, replace ) => Refuse( files, path, source, destination, replace ) };
        using var broken = new SessionStore( path, failing );
        using var opened = Opened( broken );

        Assert.False( broken.SaveRetained( opened, null ).Success );
        Assert.False( broken.SaveRetained( opened, null ).Success );
        using var store = new SessionStore( path );
        using var saved = Saved( store, opened );

        Assert.Equal( new[] { "Original.assets", saved.AssetsDir }.Order( ), Directory.GetDirectories( _root ).Select( Path.GetFileName ).Order( ) );
    }

    /// <summary>Clearing and renaming move the drawing and remove the renamed file, never the folder of the file it came from.</summary>
    [Theory]
    [InlineData( true )]
    [InlineData( false )]
    public void MovingARenamedRootLeavesTheOtherFolderAlone( bool clear )
    {
        SaveOriginal( );
        MoveRoot( "Renamed", keepOriginal: true );
        var before = Contents( FolderFor( "Original" ) );
        using var store = new SessionStore( PathFor( "Renamed" ) );
        using var opened = Opened( store );
        var operations = new SessionOperations( );

        var moved = clear ? SessionClearing.Clear( store, opened, operations ).Result : operations.Rename( store, opened, PathFor( "Moved" ) );

        using var active = moved.Active?.Value;
        Assert.True( moved.Success, moved.Error?.ToString( ) );
        Assert.False( moved.CleanupPending );
        Assert.False( File.Exists( PathFor( "Renamed" ) ) );
        Assert.Equal( before, Contents( FolderFor( "Original" ) ) );
        Assert.NotEqual( opened.Session.Info.Id, active!.Session.Info.Id );
        Assert.Single( active.RetainedAssets );
        using var original = new SessionStore( PathFor( "Original" ) );
        Assert.True( original.Load( ).Success );
    }

    [Fact]
    public void AFolderThatIsALinkAndAnAlteredImageAreStillRefused( )
    {
        var (_, id, _) = SaveOriginal( );
        MoveRoot( "Renamed", keepOriginal: true );
        using var store = new SessionStore( PathFor( "Renamed" ) );
        File.WriteAllText( Path.Combine( FolderFor( "Original" ), id.Sha256Hex ), "tampered" );
        Assert.Equal( LoadError.MissingAsset, store.Load( allowMissingImages: true ).Error );

        Directory.Move( FolderFor( "Original" ), FolderFor( "Elsewhere" ) );
        Directory.CreateSymbolicLink( FolderFor( "Original" ), FolderFor( "Elsewhere" ) );
        Assert.Equal( LoadError.UnsafeAssetsDirectory, store.Load( allowMissingImages: true ).Error );
    }

    public void Dispose( ) => Directory.Delete( _root, recursive: true );

    private (Session Session, AssetId Id, byte[] Bytes) SaveOriginal( )
    {
        var (session, id, bytes) = SessionStoreTests.ImageSession( );
        using var store = new SessionStore( PathFor( "Original" ) );
        using var saved = store.Save( session, 0, new Dictionary<AssetId, byte[]> { [id] = bytes } ).Value;
        Assert.NotNull( saved );

        return (session, id, bytes);
    }

    private static Session SavePlain( SessionStore store )
    {
        var session = Session.Create( );
        using var saved = store.Save( session, 0 ).Value;
        Assert.NotNull( saved );

        return session;
    }

    private void MoveRoot( string name, bool keepOriginal )
    {
        File.Copy( PathFor( "Original" ), PathFor( name ) );
        if ( !keepOriginal )
        {
            File.Delete( PathFor( "Original" ) );
        }
    }

    private static StoredSession Opened( SessionStore store )
    {
        var loaded = store.Load( allowMissingImages: true );
        Assert.True( loaded.Success, loaded.Error?.ToString( ) );

        return loaded.Value!;
    }

    private static StoredSession Saved( SessionStore store, StoredSession state )
    {
        var saved = store.SaveRetained( state, null );
        Assert.True( saved.Success, saved.Error?.ToString( ) );

        return saved.Value!;
    }

    private static void Refuse( FileOperations files, string path, string source, string destination, bool replace )
    {
        if ( destination == path )
        {
            throw new IOException( "The root cannot be published." );
        }

        files.Move( source, destination, replace );
    }

    private static string[] Contents( string folder ) =>
        [.. Directory.GetFiles( folder ).Order( ).Select( file => $"{Path.GetFileName( file )} {Convert.ToHexString( File.ReadAllBytes( file ) )}" )];
}
