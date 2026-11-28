using System.Collections.Immutable;
using System.Security.Cryptography;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.Services.Persistence;

namespace SharpMarker.Services.Tests;

/// <summary>Storage admits and publishes only sessions within the shared asset budgets, and never reads past an admitted size.</summary>
[Collection( "Asset descriptor capacity" )]
public sealed class AssetBudgetStorageTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory( "sm-asset-budget-" ).FullName;

    [Fact]
    public void ASaveOverTheSharedByteBudgetIsRefusedBeforeAnyAssetIsRead( )
    {
        var atLimit = Declared( 4, ImageSceneEdits.LiveBytes / 4 );
        var over = Declared( 4, ImageSceneEdits.LiveBytes / 4 + 1 );
        Assert.Null( ImageSceneEdits.BudgetRefusal( atLimit, KindCatalog.Create( ) ) );
        Assert.Equal( EditRefusal.AssetBudget, ImageSceneEdits.BudgetRefusal( over, KindCatalog.Create( ) ) );
        using var store = new SessionStore( Path.Combine( _root, "Budget.wayscriber" ) );

        // No bytes are supplied: a session within the budget reaches asset gathering and misses them; one over it never does.
        Assert.Equal( SaveError.MissingAsset, store.Save( atLimit, 0, new Dictionary<AssetId, byte[]>( ) )
            .Error );

        Assert.Equal( SaveError.AssetLimit, store.Save( over, 0, new Dictionary<AssetId, byte[]>( ) )
            .Error );

        Assert.False( File.Exists( store.Path ) );
    }

    [Fact]
    public void ARootOverTheSharedByteBudgetIsRefusedOnLoadAndKept( )
    {
        var path = Path.Combine( _root, "Crafted.wayscriber" );
        var root = SessionCodec.Encode( Declared( 5, 27L * 1024 * 1024 ), 1, "Crafted.assets", DateTimeOffset.UnixEpoch );
        File.WriteAllBytes( path, root );
        using var store = new SessionStore( path );

        var loaded = store.Load( );

        Assert.Equal( LoadError.AssetLimit, loaded.Error );
        Assert.Equal( root, File.ReadAllBytes( path ) );
    }

    [Fact]
    public void ACopyStopsAtTheAdmittedSizeWhenTheFileGrowsBehindItsDescriptor( )
    {
        var data = RandomNumberGenerator.GetBytes( 4096 );
        var id = new AssetId( Convert.ToHexStringLower( SHA256.HashData( data ) ) );
        var session = Declared( 1, data.Length );
        session = session with
        {
            Document = session.Document with
            {
                Scenes =
                [
                    session.Document.Scenes[0] with
                    {
                        Shapes =
                        [
                            (( ImageShape ) session
                                    .Document.Scenes[0]
                                    .Shapes[0]) with
                                {
                                    Asset = id
                                }
                        ]
                    }
                ],
                Assets = [new( id, new( id, "image/png", 10, 10, data.Length ) )]
            }
        };

        var path = Path.Combine( _root, "Grown.wayscriber" );
        using ( var saving = new SessionStore( path ) )
        {
            Assert.True( saving.Save( session, 0, new Dictionary<AssetId, byte[]> { [id] = data } )
                .Success );
        }

        using var store = new SessionStore( path );
        using var loaded = store.Load( ).Value!;

        var asset = loaded.RetainedAssets[id];
        var file = Path.Combine( _root, "Grown.assets", id.Sha256Hex );
        if ( OperatingSystem.IsLinux( ) )
        {
            File.SetUnixFileMode( file, UnixFileMode.UserRead | UnixFileMode.UserWrite );
        }

        using ( var grow = new FileStream( file, FileMode.Open, FileAccess.Write ) )
        {
            grow.SetLength( 64L * 1024 * 1024 );
        }

        using var copy = new MemoryStream( );
        Assert.Throws<IOException>( ( ) => asset.CopyTo( copy, TestContext.Current.CancellationToken ) );
        Assert.Equal( data.Length, copy.Length );
    }

    /// <summary>A session whose <paramref name="count"/> images each declare <paramref name="bytes"/>; their files are not written.</summary>
    private static Session Declared( int count, long bytes )
    {
        var (session, _) = AssetDescriptorLifetimeTests.Images( count );

        return session with
        {
            Document = session.Document with
            {
                Assets = session.Document.Assets.ToImmutableDictionary( pair => pair.Key, pair => pair.Value with { Bytes = bytes } )
            }
        };
    }

    public void Dispose( ) => Directory.Delete( _root, recursive: true );
}
