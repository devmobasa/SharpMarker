using SharpMarker.Config.Storage;
using SharpMarker.Services.Persistence;

namespace SharpMarker.Services.Tests;

public sealed partial class SessionLibraryTests
{
    [Theory]
    [InlineData( "duplicate" )]
    [InlineData( "move" )]
    [InlineData( "clear" )]
    public void AnUnflushedPublicationReportsFailureAndLeavesTheSourceUntouched( string action )
    {
        var path = Saved( "Lecture", "Lecture 4" );
        var before = Files( );
        var durable = FileOperations.Durable;
        var published = false;
        var files = durable with
        {
            Move = ( source, destination, replace ) =>
            {
                durable.Move( source, destination, replace );
                published |= destination.EndsWith( ".wayscriber", StringComparison.Ordinal ) && destination != path;
            },
            FlushDirectory = folder =>
            {
                if ( published )
                {
                    published = false;

                    throw new IOException( "Injected destination directory flush failure." );
                }

                durable.FlushDirectory( folder );
            }
        };

        var library = new SessionLibrary( Catalogue, files: files );
        var result = action switch
        {
            "duplicate" => library.Duplicate( path, "Copy", SessionStorePolicy.Default ),
            "move" => library.Move( path, "Moved", SessionStorePolicy.Default ),
            _ => library.Clear( path, SessionStorePolicy.Default )
        };

        Assert.False( result.Success );
        Assert.Equal( SessionLibraryError.Failed, result.Error );
        Assert.True( result.Partial );
        Assert.NotNull( result.Path );
        Assert.True( File.Exists( result.Path ) );
        Assert.Equal( path, Assert.Single( result.Items ).Entry.Path );
        Assert.Equal( result.Path, result.UnconfirmedPublication?.Entry.Path );
        Assert.True( result.UnconfirmedPublication?.Artifacts.Primary );
        foreach ( var file in before )
        {
            Assert.Equal( file.Value, File.ReadAllBytes( file.Key ) );
        }
    }
}
