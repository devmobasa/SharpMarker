using SharpMarker.Services.Persistence;

namespace SharpMarker.Services.Tests;

public sealed partial class SessionLibraryTests
{
    [Fact]
    public void ABrokenRecentParentDoesNotHideOtherEntriesOrPreventTheirRename( )
    {
        var healthy = Saved( "Lecture", "Lecture 4" );
        var target = Path.Combine( _root, "temporary" );
        Directory.CreateDirectory( target );
        var alias = Path.Combine( _root, "alias" );
        Directory.CreateSymbolicLink( alias, target );
        var unavailable = Path.Combine( alias, "Missing.wayscriber" );
        var catalogue = new SessionCatalogue( Catalogue );
        Assert.True( catalogue.Record( new( Guid.NewGuid( ), "Missing", unavailable, DateTimeOffset.UtcNow, null, null ) ).Success );
        Directory.Delete( target );

        var recent = catalogue.Load( );
        Assert.True( recent.Success, recent.Error?.ToString( ) );
        Assert.Equal( 2, recent.Entries.Length );
        Assert.True( recent.Entries.Single( item => item.Entry.Path == unavailable ).Missing );
        Assert.False( recent.Entries.Single( item => item.Entry.Path == healthy ).Missing );
        var library = new SessionLibrary( Catalogue );
        var listed = library.Load( );
        Assert.True( listed.Success );
        Assert.Equal( 2, listed.Items.Length );
        var artifacts = listed.Items.Single( item => item.Entry.Path == unavailable ).Artifacts;
        Assert.False( artifacts.Any );
        Assert.Equal( 0, artifacts.Bytes );
        var renamed = library.Rename( healthy, "Week 4" );
        Assert.True( renamed.Success, renamed.Error?.ToString( ) );
        Assert.Equal( "Week 4", renamed.Items.Single( item => item.Entry.Path == healthy ).Entry.DisplayName );
        Assert.Equal( 2, renamed.Items.Length );
        Assert.False( Directory.Exists( target ) );
    }
}
