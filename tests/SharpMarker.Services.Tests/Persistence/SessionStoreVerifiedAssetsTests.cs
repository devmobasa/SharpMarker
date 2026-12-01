using System.Collections.Immutable;
using System.Security.Cryptography;
using SharpMarker.Domain;
using SharpMarker.Services.Persistence;
using SharpMarker.TestSupport;

namespace SharpMarker.Services.Tests;

/// <summary>Strict reads verify both roots without allowing one root's images to evict the other's.</summary>
[Collection( "Asset descriptor capacity" )]
public sealed class SessionStoreVerifiedAssetsTests : IDisposable
{
    private const int ChosenImageCount = 2;

    private const int PngBytes = 128;

    private readonly string _root = Directory.CreateTempSubdirectory( "sm-verified-assets-" )
        .FullName;

    private string Source => Path.Combine( _root, "Lecture.wayscriber" );

    private string Catalogue => Path.Combine( _root, "sessions.json" );

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void StrictReadRetainsTheChosenRootsImagesAfterVerifyingAFullOtherRoot( bool newerBackup )
    {
        var expected = SaveLayeredImages( );
        if ( newerBackup )
        {
            var primary = File.ReadAllBytes( Source );
            File.WriteAllBytes( Source, File.ReadAllBytes( Source + ".bak" ) );
            File.WriteAllBytes( Source + ".bak", primary );
        }

        var before = RootBytes( );
        StoredSession snapshot;
        using ( var store = new SessionStore( Source ) )
        {
            var ordinary = store.Load( );
            using var ordinaryOwner = ordinary.Value;
            Assert.True( ordinary.Success, ordinary.Error?.ToString( ) );
            Assert.Equal( 2, ordinary.Value!.Revision );

            var strict = store.ReadVerified( );
            using var strictOwner = strict.Value;
            Assert.True( strict.Success, strict.Error?.ToString( ) );
            Assert.Equal( 2, strict.Value!.Revision );
            Assert.Empty( strict.HistoryWarnings );
            AssertImages( expected, strict.Value );

            // A second strict read retires the cache again while the first returned snapshot still owns its images.
            var repeated = store.ReadVerified( );
            using var repeatedOwner = repeated.Value;
            Assert.True( repeated.Success, repeated.Error?.ToString( ) );
            AssertImages( expected, strict.Value );
            AssertImages( expected, repeated.Value! );
            snapshot = strict.Value.Retain( );
        }

        using ( snapshot )
        {
            AssertImages( expected, snapshot );
        }

        Assert.Equal( before.Primary, File.ReadAllBytes( Source ) );
        Assert.Equal( before.Backup, File.ReadAllBytes( Source + ".bak" ) );
    }

    [Theory]
    [InlineData( SessionLibraryTests.LibraryAction.Duplicate )]
    [InlineData( SessionLibraryTests.LibraryAction.Move )]
    [InlineData( SessionLibraryTests.LibraryAction.Clear )]
    [Trait( "Category", "MacKnownFailure" )]
    public void LibraryActionsKeepThePrimaryImagesWhenTheBackupFillsTheCache( SessionLibraryTests.LibraryAction action )
    {
        var expected = SaveLayeredImages( );
        var before = RootBytes( );
        var word = action == SessionLibraryTests.LibraryAction.Move ? "moved" : "copy";
        var target = SessionLibrary.SiblingTarget( Source, word );
        var library = new SessionLibrary( Catalogue );
        var result = action switch
        {
            SessionLibraryTests.LibraryAction.Duplicate => library.Duplicate( Source, target, SessionStorePolicy.Default ),
            SessionLibraryTests.LibraryAction.Move => library.Move( Source, target, SessionStorePolicy.Default ),
            _ => library.Clear( Source, SessionStorePolicy.Default )
        };

        Assert.True( result.Success, result.Error?.ToString( ) );
        Assert.False( result.Partial );
        Assert.NotNull( result.Path );
        if ( action == SessionLibraryTests.LibraryAction.Clear )
        {
            Assert.Contains( ".recovery-", result.Path, StringComparison.Ordinal );
        }
        else
        {
            Assert.Equal( target, result.Path );
        }

        using var destination = new SessionStore( result.Path );
        var loaded = destination.Load( );
        using var loadedOwner = loaded.Value;
        Assert.True( loaded.Success, loaded.Error?.ToString( ) );
        AssertImages( expected, loaded.Value! );
        if ( action == SessionLibraryTests.LibraryAction.Duplicate )
        {
            Assert.Equal( before.Primary, File.ReadAllBytes( Source ) );
            Assert.Equal( before.Backup, File.ReadAllBytes( Source + ".bak" ) );
        }
        else
        {
            Assert.False( File.Exists( Source ) );
            Assert.False( File.Exists( Source + ".bak" ) );
            Assert.False( Directory.Exists( Path.Combine( _root, "Lecture.assets" ) ) );
        }
    }

    /// <summary>An older root with 256 distinct PNGs and a newer root with two other PNGs, under one session identity.</summary>
    private Dictionary<AssetId, byte[]> SaveLayeredImages( )
    {
        var (backup, backupBytes) = PngImages( SessionStore.MaximumRetainedAssets, 0 );
        var (primary, primaryBytes) = PngImages( ChosenImageCount, SessionStore.MaximumRetainedAssets );
        primary = primary with { Info = backup.Info };
        using ( var store = new SessionStore( Source ) )
        {
            var first = store.Save( backup, 0, backupBytes );
            using var firstOwner = first.Value;
            Assert.True( first.Success, first.Error?.ToString( ) );

            var second = store.Save( primary, first.Value!.Revision, primaryBytes );
            using var secondOwner = second.Value;
            Assert.True( second.Success, second.Error?.ToString( ) );
        }

        var info = primary.Info;
        var recorded = new SessionCatalogue( Catalogue ).Record( new( info.Id, "Lecture", Source, info.CreatedUtc, null, null ) );
        Assert.True( recorded.Success );

        return primaryBytes;
    }

    private static (Session Session, Dictionary<AssetId, byte[]> Bytes) PngImages( int count, int firstVariant )
    {
        var session = Session.Create( "Lecture" );
        var assets = ImmutableDictionary.CreateBuilder<AssetId, AssetInfo>( );
        var bytes = new Dictionary<AssetId, byte[]>( );
        var shapes = ImmutableArray.CreateBuilder<Shape>( );
        for ( var i = 0; i < count; i++ )
        {
            var png = ScenePngBuilder.Padded( PngBytes, firstVariant + i );
            var id = new AssetId( Convert.ToHexStringLower( SHA256.HashData( png ) ) );
            assets.Add( id, new( id, "image/png", 1, 1, png.Length ) );
            bytes.Add( id, png );
            shapes.Add( new ImageShape
            {
                Id = ShapeId.New( ),
                Style = session.Tools.StyleFor( Tool.Image ),
                Placement = default,
                Asset = id,
                Size = new( 1, 1 )
            } );
        }

        var scene = session.Document.Scenes[0] with { Shapes = shapes.ToImmutable( ) };
        session = session with { Document = session.Document with { Scenes = [scene], Assets = assets.ToImmutable( ) } };

        return (session, bytes);
    }

    private static void AssertImages( Dictionary<AssetId, byte[]> expected, StoredSession snapshot )
    {
        Assert.Equal( expected.Keys.ToHashSet( ), snapshot.RetainedAssets.Keys.ToHashSet( ) );
        foreach ( var (id, bytes) in expected )
        {
            using var content = new MemoryStream( );
            snapshot.RetainedAssets[id].CopyTo( content );
            Assert.Equal( bytes, content.ToArray( ) );
        }
    }

    private (byte[] Primary, byte[] Backup) RootBytes( ) => (File.ReadAllBytes( Source ), File.ReadAllBytes( Source + ".bak" ));

    public void Dispose( ) => Directory.Delete( _root, recursive: true );
}
