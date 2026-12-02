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

public sealed class DurableAssetRetentionTests : IDisposable
{

    private readonly string _root = Directory.CreateTempSubdirectory( "sm-recheck-" ).FullName;

    private string PathFor( string name ) => Path.Combine( _root, name + ".wayscriber" );

    [Fact]
    public void DurableAssetSavesTrustIdentityWithoutAllocatingPayloadCopiesAndDetectReplacement( )
    {
        var session = Session.Create( );
        var assets = ImmutableDictionary<AssetId, AssetInfo>.Empty;
        var bytes = new Dictionary<AssetId, byte[]>( );
        var scenes = new List<Scene>( );
        for ( var i = 0; i < 4; i++ )
        {
            var data = RandomNumberGenerator.GetBytes( 16 * 1024 * 1024 );
            var id = new AssetId( Convert.ToHexStringLower( SHA256.HashData( data ) ) );
            assets = assets.Add( id, new( id, "image/png", 10, 10, data.Length ) );
            bytes[id] = data;
            scenes.Add( Scene.Create( "Scene " + i, new ImageBackground( id ) { Frame = new( 0, 0, 10, 10 ) } ) );
        }

        session = (session with { Document = session.Document with { Assets = assets } }).WithPages( scenes, scenes[0].Id );
        var store = new SessionStore( PathFor( "Big" ) );
        var initialAllocation = GC.GetAllocatedBytesForCurrentThread( );
        var state = store.Save( session, 0, bytes ).Value!;

        Assert.InRange( GC.GetAllocatedBytesForCurrentThread( ) - initialAllocation, 0, 128 * 1024 * 1024 );
        var ops = new SessionOperations( );
        var before = GC.GetAllocatedBytesForCurrentThread( );
        for ( var i = 0; i < 3; i++ )
        {
            var saved = ops.SaveOrConflict( store, state );
            Assert.True( saved.Success );
            state = saved.Active!.Value;
        }

        Assert.InRange( GC.GetAllocatedBytesForCurrentThread( ) - before, 0, 12 * 1024 * 1024 );
        var asset = bytes.Keys.First( );
        var assetPath = Path.Combine( _root, "Big.assets", asset.Sha256Hex );
        File.WriteAllBytes( assetPath, new byte[bytes[asset].Length] );
        Assert.Equal( LoadError.MissingAsset, store.Load( )
            .Error );
    }

    [Fact]
    [Trait( "Category", "WindowsKnownFailure" )]
    public void NestedSymlinkCanonicalizesAndSharesPins( )
    {
        var real = Directory.CreateDirectory( Path.Combine( _root, "d", "c" ) ).FullName;

        Directory.CreateSymbolicLink( Path.Combine( _root, "b" ), Path.Combine( _root, "d" ) );
        Directory.CreateDirectory( Path.Combine( _root, "a" ) );
        Directory.CreateSymbolicLink( Path.Combine( _root, "a", "link" ), Path.Combine( _root, "b", "c" ) );
        var viaLink = new SessionStore( Path.Combine( _root, "a", "link", "X.wayscriber" ) );
        var direct = new SessionStore( Path.Combine( real, "X.wayscriber" ) );
        Assert.Equal( direct.Path, viaLink.Path );
        var (session, id, bytes) = SessionStoreTests.ImageSession( );
        Assert.True( direct.Save( session, 0, new Dictionary<AssetId, byte[]> { [id] = bytes } )
            .Success );

        var cleared = session with
        {
            Document = session.Document with
            {
                Scenes = session.Document.Scenes.SetItem( 0, session.Document.Scenes[0] with { Background = new InheritBackground( ) } )
            }
        };

        using ( viaLink.ProtectSnapshot( session ) )
        {
            Assert.True( direct.Save( cleared, 1 )
                .Success );

            Assert.True( direct.Save( cleared, 2 )
                .Success );

            Assert.True( File.Exists( Path.Combine( real, "X.assets", id.Sha256Hex ) ) );
        }
    }

    [Fact]
    public void ReusingAnExternallyMovedSessionNameDoesNotDeleteItsImages( )
    {
        var (session, id, bytes) = SessionStoreTests.ImageSession( );
        var path = PathFor( "Demo" );
        var store = new SessionStore( path );
        var state = store.Save( session, 0, new Dictionary<AssetId, byte[]> { [id] = bytes } ).Value!;

        Assert.True( store.Save( state.Session, 1 )
            .Success );

        File.Move( path, PathFor( "Demo-old" ) );
        File.Move( path + ".bak", PathFor( "Demo-old" ) + ".bak" );
        Assert.False( new SessionOperations( ).Create( path )
            .Success );

        Assert.True( File.Exists( Path.Combine( _root, "Demo.assets", id.Sha256Hex ) ) );
        File.Move( PathFor( "Demo-old" ), path );
        File.Move( PathFor( "Demo-old" ) + ".bak", path + ".bak" );
        Assert.True( new SessionStore( path ).Load( )
            .Success );
    }

    [Fact]
    public void FailedSaveDoesNotRetainSuppliedAssetBytesForALaterUnsuppliedSave( )
    {
        var (session, id, bytes) = SessionStoreTests.ImageSession( );
        var files = FileOperations.Durable with { CreatePrivateDirectory = _ => throw new IOException( "injected" ) };
        var store = new SessionStore( PathFor( "Failed" ), files );
        Assert.False( store.Save( session, 0, new Dictionary<AssetId, byte[]> { [id] = bytes } )
            .Success );

        Assert.Equal( SaveError.MissingAsset, store.Save( session, 0 )
            .Error );
    }

    public void Dispose( ) => Directory.Delete( _root, recursive: true );
}
