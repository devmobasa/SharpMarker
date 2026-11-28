using SharpMarker.Services.Persistence;

namespace SharpMarker.Services.Tests;

public sealed partial class SessionLibraryTests
{
    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void TheCardCountsTheStoredImageFolderFromTheReadableRoot( bool backupOnly )
    {
        var path = Saved( "Lecture", "Lecture 4", "Lecture images.assets" );
        var folder = Path.Combine( _root, "Lecture images.assets" );
        if ( backupOnly )
        {
            File.Move( path, path + ".bak" );
        }

        var before = Files( );
        var item = Assert.Single( new SessionLibrary( Catalogue ).Load( ).Items );
        Assert.True( item.Artifacts.Images );
        Assert.Equal( !backupOnly, item.Artifacts.Primary );
        Assert.Equal( backupOnly, item.Artifacts.Backup );
        var rootBytes = new FileInfo( backupOnly ? path + ".bak" : path ).Length;
        var imageBytes = Directory.GetFiles( folder ).Sum( file => new FileInfo( file ).Length );
        Assert.Equal( rootBytes + imageBytes, item.Artifacts.Bytes );
        using var store = new SessionStore( path );
        using var inspection = store.InspectSaved( );
        Assert.Equal( imageBytes, inspection.ImageBytes );
        Assert.Equal( 0, inspection.MissingImages );
        Assert.Equal( "Lecture images.assets", inspection.Summary!.AssetsDir );
        Assert.Equal( before.Keys.Order( StringComparer.Ordinal ), Files( ).Keys.Order( StringComparer.Ordinal ) );
        foreach ( var file in before )
        {
            Assert.Equal( file.Value, File.ReadAllBytes( file.Key ) );
        }
    }

    [Theory]
    [InlineData( "duplicate" )]
    [InlineData( "move" )]
    [InlineData( "clear" )]
    public void FileActionsCarryImagesFromTheStoredFolder( string action )
    {
        var path = Saved( "Lecture", "Lecture 4", "Lecture images.assets" );
        var library = new SessionLibrary( Catalogue );
        var result = action switch
        {
            "duplicate" => library.Duplicate( path, "Copy", SessionStorePolicy.Default ),
            "move" => library.Move( path, "Moved", SessionStorePolicy.Default ),
            _ => library.Clear( path, SessionStorePolicy.Default )
        };

        Assert.True( result.Success, result.Error?.ToString( ) );
        Assert.False( result.Partial );
        using var store = new SessionStore( result.Path! );
        using var loaded = store.Load( ).Value;
        Assert.NotNull( loaded );
        Assert.Single( loaded.RetainedAssets );
        Assert.Empty( loaded.MissingAssets );
        Assert.Equal( action == "duplicate", File.Exists( path ) );
        Assert.Equal( action == "duplicate", Directory.Exists( Path.Combine( _root, "Lecture images.assets" ) ) );
    }
}
