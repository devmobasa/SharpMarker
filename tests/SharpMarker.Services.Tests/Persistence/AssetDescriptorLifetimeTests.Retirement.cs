using System.Collections.Immutable;
using System.Security.Cryptography;
using SharpMarker.Config.Storage;
using SharpMarker.Domain;
using SharpMarker.Services.Persistence;

namespace SharpMarker.Services.Tests;

public sealed partial class AssetDescriptorLifetimeTests
{
    [Fact]
    [Trait( "Category", "Linux" )]
    public void PublishedSaveSurvivesRetiringTheVerificationCache( )
    {
        var (session, bytes) = Images( 10 );
        var path = Path.Combine( _root, "Observed.wayscriber" );
        var durable = FileOperations.Durable;
        SessionStore? writer = null;
        var observed = false;
        var files = durable with
        {
            Move = ( from, to, replace ) =>
            {
                durable.Move( from, to, replace );
                if ( to != path )
                {
                    return;
                }

                // Force cache retirement at the publication boundary; the result must own independent content leases.
                writer!.Assets.Forget( );

                observed = true;
            }
        };

        using var store = new SessionStore( path, files );
        writer = store;
        var result = store.Save( session, 0, bytes );
        Assert.True( observed );
        Assert.True( result.Success, result.Error.ToString( ) );
        using var saved = result.Value!;
        Assert.Equal( bytes.Keys.ToHashSet( ), saved.RetainedAssets.Keys.ToHashSet( ) );
        using var reopened = new SessionStore( path );
        using var loaded = reopened.Load( ).Value!;

        Assert.Equal( 1, loaded.Revision );
        Assert.Equal( bytes.Keys.ToHashSet( ), loaded.RetainedAssets.Keys.ToHashSet( ) );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    [Trait( "Category", "Linux" )]
    public void TwoNearCapSessionsReturnTypedLimitsAndKeepTheirAssetsOwned( bool copy )
    {
        var (one, oneBytes) = Images( 1 );
        var target = Path.Combine( _root, "Target.wayscriber" );
        using ( var targetStore = new SessionStore( target ) )
        {
            using var prepared = targetStore.Save( one, 0, oneBytes ).Value!;
        }

        var (session, bytes) = Images( 256 );
        using var source = new SessionStore( Path.Combine( _root, "Source.wayscriber" ) );
        var firstSave = source.Save( session, 0, bytes );
        Assert.True( firstSave.Success, firstSave.Error.ToString( ) );
        using var first = firstSave.Value!;
        using var other = new SessionStore( Path.Combine( _root, "Other.wayscriber" ) );
        var secondSave = other.Save( session with { Info = session.Info with { Id = Guid.NewGuid( ) } }, 0, bytes );
        Assert.True( secondSave.Success, secondSave.Error.ToString( ) );
        using var second = secondSave.Value!;
        Assert.Equal( 512, AssetDescriptors( ) );
        var temporary = Directory.CreateDirectory( Path.Combine( "/dev/shm", "sm-capacity-" +
                                                                             Guid
                                                                                 .NewGuid( )
                                                                                 .ToString( "N" ) ) ).FullName;

        try
        {
            var result = copy
                ? new SessionOperations( ).SaveAs( source, first, Path.Combine( temporary, "Copy.wayscriber" ) )
                : new SessionOperations( ).Switch( source, first, target );

            using var retained = result.Active?.Value;
            Assert.False( result.Success );
            if ( copy )
            {
                Assert.Equal( SaveError.AssetLimit, result.SaveError );
            }
            else
            {
                Assert.Equal( LoadError.AssetLimit, result.LoadError );
                Assert.Equal( source.Path, result.Active!.Path );
            }

            Assert.Equal( 256, first.RetainedAssets.Count );
            Assert.Equal( 256, second.RetainedAssets.Count );
            Assert.Equal( 512, AssetDescriptors( ) );
        }
        finally
        {
            Directory.Delete( temporary, recursive: true );
        }
    }

    private int AssetDescriptors( ) => Directory
        .EnumerateFiles( "/proc/self/fd" )
        .Count( descriptor =>
        {
            try
            {
                return new FileInfo( descriptor ).LinkTarget?.StartsWith( _root, StringComparison.Ordinal ) == true;
            }
            catch ( IOException )
            {
                return false;
            }
        } );

    internal static (Session Session, Dictionary<AssetId, byte[]> Bytes) Images( int count )
    {
        var session = Session.Create( );
        var assets = ImmutableDictionary.CreateBuilder<AssetId, AssetInfo>( );
        var bytes = new Dictionary<AssetId, byte[]>( );
        var shapes = ImmutableArray.CreateBuilder<Shape>( );
        for ( var i = 0; i < count; i++ )
        {
            var data = System.Text.Encoding.UTF8.GetBytes( "asset-" + i );
            var id = new AssetId( Convert.ToHexStringLower( SHA256.HashData( data ) ) );
            assets[id] = new( id, "image/png", 10, 10, data.Length );
            bytes[id] = data;
            shapes.Add( new ImageShape
            {
                Id = ShapeId.New( ),
                Style = session.Tools.StyleFor( Tool.Pen ),
                Placement = default,
                Asset = id,
                Size = new( 10, 10 )
            } );
        }

        return (
            session with
            {
                Document = session.Document with
                {
                    Scenes = [session.Document.Scenes[0] with { Shapes = shapes.ToImmutable( ) }],
                    Assets = assets.ToImmutable( )
                }
            }, bytes);
    }

    public void Dispose( ) => Directory.Delete( _root, recursive: true );
}
