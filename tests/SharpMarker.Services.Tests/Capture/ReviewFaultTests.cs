using System.Collections.Immutable;
using System.Text;
using System.Text.Json.Nodes;
using SharpMarker.Config.Storage;
using SharpMarker.Domain;
using SharpMarker.Services.Persistence;

namespace SharpMarker.Services.Tests;

public sealed class ReviewFaultTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory( "sm-review-fault-" ).FullName;

    private string PathFor( string name ) => Path.Combine( _root, name + ".wayscriber" );

    [Theory]
    [InlineData( "folder" )]
    [InlineData( "asset" )]
    [InlineData( "quarantine" )]
    public void PreparationAndQuarantineFaultsRetainPublishedSource( string stage )
    {
        var (session, id, bytes) = SessionStoreTests.ImageSession( );
        var source = PathFor( "Source" );
        var store = new SessionStore( source );
        var state = store.Save( session, 0, new Dictionary<AssetId, byte[]> { [id] = bytes } ).Value!;

        var original = File.ReadAllBytes( source );
        var durable = FileOperations.Durable;
        var files = durable with
        {
            CreatePrivateDirectory = path =>
            {
                if ( stage == "folder" )
                {
                    throw new IOException( "Cannot create asset folder" );
                }

                durable.CreatePrivateDirectory( path );
            },
            WriteNewFile = ( path, write ) =>
            {
                if ( stage == "asset" &&
                     Path
                         .GetFileName( path )
                         .StartsWith( id.Sha256Hex, StringComparison.Ordinal ) )
                {
                    throw new IOException( "Cannot publish asset" );
                }

                durable.WriteNewFile( path, write );
            },
            Move = ( from, to, replace ) =>
            {
                if ( stage == "quarantine" && to.Contains( ".damaged-", StringComparison.Ordinal ) )
                {
                    throw new IOException( "Cannot quarantine backup" );
                }

                durable.Move( from, to, replace );
            }
        };

        if ( stage == "quarantine" )
        {
            File.WriteAllText( source + ".bak", "broken" );
            Assert.Equal( SaveError.Io, new SessionStore( source, files ).Save( state.Session, state.Revision )
                .Error );
        }
        else
        {
            // Remove disk bytes to force the real retained-byte publication path rather than hard-link optimization.
            File.Delete( Path.Combine( _root, "Source.assets", id.Sha256Hex ) );
            var result = new SessionOperations( files ).SaveAs( store, state, PathFor( "Destination" ) );
            Assert.False( result.Success );
            Assert.Null( result.Active );
            Assert.False( File.Exists( PathFor( "Destination" ) ) );
        }

        Assert.Equal( original, File.ReadAllBytes( source ) );
    }

    [Fact]
    public void FailedAssetCollectionIsDeferredAfterAcknowledgedPublicationAndCanRetry( )
    {
        var (session, id, bytes) = SessionStoreTests.ImageSession( );
        var path = PathFor( "Cleanup" );
        var store = new SessionStore( path );
        var state = store.Save( session, 0, new Dictionary<AssetId, byte[]> { [id] = bytes } ).Value!;

        var cleared = session with
        {
            Document = session.Document with
            {
                Scenes = session.Document.Scenes.SetItem( 0, session.Document.Scenes[0] with { Background = new InheritBackground( ) } ),
                Assets = ImmutableDictionary<AssetId, AssetInfo>.Empty
            }
        };

        state = store.Save( cleared, state.Revision ).Value!;

        var durable = FileOperations.Durable;
        var files = durable with { Delete = _ => throw new IOException( "Deletion interrupted" ) };
        var result = new SessionStore( path, files ).Save( cleared, state.Revision );
        Assert.True( result.Success );
        Assert.True( result.CleanupDeferred );
        Assert.Equal( 3, result.Value!.Revision );
        Assert.True( File.Exists( Path.Combine( _root, "Cleanup.assets", id.Sha256Hex ) ) );
        Assert.True( store.Save( result.Value.Session, result.Value.Revision )
            .Success );

        Assert.False( File.Exists( Path.Combine( _root, "Cleanup.assets", id.Sha256Hex ) ) );
    }

    [Fact]
    public void CorruptCatalogueIsQuarantinedAndCanRecordAgainButFutureSchemaStaysUntouched( )
    {
        var path = Path.Combine( _root, "sessions.json" );
        var damaged = Encoding.UTF8.GetBytes( "broken catalogue" );
        File.WriteAllBytes( path, damaged );
        var catalogue = new SessionCatalogue( path );
        var recovered = catalogue.Record( new( Guid.NewGuid( ), "New", PathFor( "New" ), DateTimeOffset.UnixEpoch, null, null ) );
        Assert.True( recovered.Success );
        Assert.True( recovered.RecoveredFromDamage );
        Assert.Single( recovered.Entries );
        Assert.Equal( damaged, File.ReadAllBytes( Assert.Single( Directory.GetFiles( _root, "sessions.json.damaged-*" ) ) ) );
        File.WriteAllText( path, "{\"kind\":\"wayscriber.catalogue\",\"schemaVersion\":99,\"sessions\":[]}" );
        var future = File.ReadAllBytes( path );
        Assert.Equal( CatalogueError.InvalidDocument, catalogue.Load( )
            .Error );

        Assert.Equal( future, File.ReadAllBytes( path ) );
    }

    [Fact]
    public void UnreferencedShapePoolHashIsCheckedAndReported( )
    {
        var root = JsonNode.Parse( SessionCodec.Encode( Session.Create( ), 0, "Pool.assets", DateTimeOffset.UnixEpoch ) )!;
        root["history"]!["shapePool"]![new string( 'a', 64 )] = "invalid version";
        var loaded = SessionCodec.Decode( Encoding.UTF8.GetBytes( root.ToJsonString( ) ) );
        Assert.True( loaded.Success );
        Assert.NotEmpty( loaded.HistoryWarnings );
    }

    [Fact]
    public void AssetDirectoryIsPrivateAtCreationAndDirectoryDeletionCanBeFaultInjected( )
    {
        var path = PathFor( "Private" );
        var durable = FileOperations.Durable;
        var createdPrivate = false;
        var files = durable with
        {
            CreatePrivateDirectory = folder =>
            {
                durable.CreatePrivateDirectory( folder );
                if ( OperatingSystem.IsLinux( ) )
                {
                    Assert.Equal( UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute, File.GetUnixFileMode( folder ) );
                }

                createdPrivate = true;
            },
            DeleteDirectory = _ => throw new IOException( "Cannot remove folder" )
        };

        var store = new SessionStore( path, files );
        var state = store.Save( Session.Create( ), 0 ).Value!;

        Assert.True( createdPrivate );
        var renamed = new SessionOperations( files ).Rename( store, state, PathFor( "Renamed" ) );
        Assert.True( renamed.Success );
        Assert.True( renamed.CleanupPending );
        Assert.True( new SessionStore( renamed.Active!.Path ).Load( )
            .Success );
    }

    public void Dispose( ) => Directory.Delete( _root, true );
}
