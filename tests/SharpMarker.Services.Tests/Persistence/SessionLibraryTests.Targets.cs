using SharpMarker.Services.Persistence;

namespace SharpMarker.Services.Tests;

/// <summary>A typed destination expands its variables and a leading <c>~</c> before it is placed beside the source.</summary>
public sealed partial class SessionLibraryTests
{
    /// <summary>A variable only these cases set, naming a folder apart from the source's.</summary>
    private const string Destination = "WAYSCRIBER_SESSION_LIBRARY_TEST_DEST";

    /// <summary>
    /// Duplicate and Move reach the folder a variable names, or the source's folder for a plain name. The source's folder was once put in
    /// front first, so $DEST/copy beside /x/source.wayscriber became /x/$DEST-value/copy.wayscriber, under the source's folder.
    /// </summary>
    [Theory]
    [InlineData( "$" + Destination + "/copy", false )]
    [InlineData( "${" + Destination + "}/copy", false )]
    [InlineData( "$" + Destination + "/moved", true )]
    [InlineData( "${" + Destination + "}/moved", true )]
    public void DuplicateAndMoveReachTheFolderAVariableNames( string target, bool move )
    {
        var path = Saved( "Lecture", "Lecture 4" );
        var folder = Directory.CreateDirectory( Path.Combine( _root, "elsewhere" ) ).FullName;
        Environment.SetEnvironmentVariable( Destination, folder );
        var library = new SessionLibrary( Catalogue );

        var result = move ? library.Move( path, target, SessionStorePolicy.Default ) : library.Duplicate( path, target, SessionStorePolicy.Default );

        Assert.True( result.Success, result.Error.ToString( ) );
        Assert.True( File.Exists( Path.Combine( folder, (move ? "moved" : "copy") + ".wayscriber" ) ) );
        Assert.Equal( !move, File.Exists( path ) );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void DuplicateAndMoveKeepAPlainNameBesideTheSource( bool move )
    {
        var path = Saved( "Lecture", "Lecture 4" );
        var library = new SessionLibrary( Catalogue );

        var result = move ? library.Move( path, "Week 4", SessionStorePolicy.Default ) : library.Duplicate( path, "Week 4", SessionStorePolicy.Default );

        Assert.True( result.Success, result.Error.ToString( ) );
        Assert.True( File.Exists( PathFor( "Week 4" ) ) );
    }

    /// <summary>A leading ~ is the home folder, wherever the source is; only the path is resolved here, nothing is written there.</summary>
    [Fact]
    public void ALeadingTildeNamesTheHomeFolder( )
    {
        var home = Environment.GetFolderPath( Environment.SpecialFolder.UserProfile );

        Assert.Equal( Path.Combine( home, "copy.wayscriber" ), SessionLibrary.ResolveTarget( PathFor( "Lecture" ), "~/copy" ) );
    }
}
