using System.Collections.Immutable;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json.Nodes;
using SharpMarker.Config.Storage;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.Services.Persistence;
using SharpMarker.TestSupport;

namespace SharpMarker.Services.Tests;

public sealed class CopyCrashCleanupTests : IDisposable
{

    private readonly string _root = Directory.CreateTempSubdirectory( "sm-recheck-" ).FullName;

    private string PathFor( string name ) => Path.Combine( _root, name + ".wayscriber" );

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void EmptyOrOwnerTemporaryCrashFoldersAndRootTemporariesAreReclaimed( bool ownerTemp )
    {
        var (session, id, bytes) = SessionStoreTests.ImageSession( );
        var store = new SessionStore( PathFor( "Src" ) );
        var state = store.Save( session, 0, new Dictionary<AssetId, byte[]> { [id] = bytes } ).Value!;

        var folder = Directory.CreateDirectory( Path.Combine( _root, "Dest.assets" ) ).FullName;

        if ( ownerTemp )
        {
            File.WriteAllText( Path.Combine( folder, ".owner.tmp-" +
                                                     Guid
                                                         .NewGuid( )
                                                         .ToString( "N" ) ), "partial" );
        }

        var rootTemp = PathFor( "Dest" ) +
                       ".tmp-" +
                       Guid
                           .NewGuid( )
                           .ToString( "N" );

        File.WriteAllText( rootTemp, "partial" );
        Assert.True( new SessionOperations( ).SaveAs( store, state, PathFor( "Dest" ) )
            .Success );

        Assert.False( File.Exists( rootTemp ) );
        Assert.Empty( Directory.GetFiles( folder, ".owner.tmp-*" ) );
    }

    public void Dispose( ) => Directory.Delete( _root, recursive: true );
}
