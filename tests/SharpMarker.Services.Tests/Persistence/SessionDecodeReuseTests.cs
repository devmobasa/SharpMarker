using SharpMarker.Domain;
using SharpMarker.Services.Persistence;

namespace SharpMarker.Services.Tests;

public sealed class SessionDecodeReuseTests : IDisposable
{
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory( "sm-session-decodes-" );

    [Theory]
    [InlineData( "primary", "load", 2L )]
    [InlineData( "backup", "load", 2L )]
    [InlineData( "damaged", "load", 1L )]
    [InlineData( "primary", "transfer", 2L )]
    [InlineData( "backup", "transfer", 2L )]
    [InlineData( "damaged", "transfer", 1L )]
    [InlineData( "primary", "verified", 2L )]
    [InlineData( "backup", "verified", 2L )]
    [InlineData( "damaged", "verified", 0L )]
    public void EachCandidateThatIsNeededIsDecodedOnceBeforeAssetAdmission( string candidate, string reader, long expectedRevision )
    {
        var path = Path.Combine( _directory.FullName, "Drawing.wayscriber" );
        SavePair( path );
        if ( candidate == "backup" )
        {
            var primary = File.ReadAllBytes( path );
            File.WriteAllBytes( path, File.ReadAllBytes( path + ".bak" ) );
            File.WriteAllBytes( path + ".bak", primary );
        }
        else if ( candidate == "damaged" )
        {
            File.WriteAllText( path, "{invalid" );
        }

        var codec = new CountingCodec( );
        using var store = new SessionStore( path, codec.Decode );
        var result = reader switch
        {
            "load" => store.Load( ),
            "transfer" => store.ReadForTransfer( ),
            "verified" => store.ReadVerified( ),
            _ => throw new ArgumentOutOfRangeException( nameof( reader ) )
        };

        using var loaded = result.Value;
        if ( expectedRevision == 0 )
        {
            Assert.Equal( LoadError.InvalidJson, result.Error );
            Assert.Null( loaded );
        }
        else
        {
            Assert.True( result.Success, result.Error?.ToString( ) );
            Assert.Equal( expectedRevision, loaded!.Revision );
        }

        // Opening a readable root needs only the header of its older backup.
        Assert.Equal( (candidate, reader) == ("primary", "load") ? 1 : 2, codec.Decodes );
    }

    /// <summary>
    /// The backup's header reads, so opening the root does not notice the damage behind it. The next save reads the backup whole and keeps its
    /// bytes under a damaged name before it replaces the backup.
    /// </summary>
    [Fact]
    public void ABackupDamagedBehindItsHeaderIsSetAsideByTheNextSave( )
    {
        var path = Path.Combine( _directory.FullName, "Drawing.wayscriber" );
        SavePair( path );
        var damaged = File.ReadAllText( path + ".bak" )[..^20];
        File.Delete( path + ".bak" );
        File.WriteAllText( path + ".bak", damaged );
        var codec = new CountingCodec( );
        using var store = new SessionStore( path, codec.Decode );

        using var loaded = store.Load( ).Value;
        Assert.NotNull( loaded );
        var opening = codec.Decodes;
        using var saved = store.Save( loaded.Session, loaded.Revision ).Value;

        Assert.NotNull( saved );
        Assert.Equal( 1, opening );
        var copy = Assert.Single( _directory.GetFiles( "*.damaged-*" ) );
        Assert.Equal( damaged, File.ReadAllText( copy.FullName ) );
        Assert.Equal( 2, store.Inspect( backup: true ).Value?.Revision );
    }

    private static void SavePair( string path )
    {
        using var store = new SessionStore( path );
        var session = Session.Create( );
        using var first = store.Save( session, 0 ).Value;
        Assert.NotNull( first );
        using var second = store.Save( session, 1 ).Value;
        Assert.NotNull( second );
    }

    [Theory]
    [InlineData( false, 1L )]
    [InlineData( true, 2L )]
    public void AssetFallbackAndMissingImageAdmissionReuseTheDecodedRoots( bool allowMissing, long expectedRevision )
    {
        var path = Path.Combine( _directory.FullName, "Images.wayscriber" );
        var (imageSession, asset, bytes) = SessionStoreTests.ImageSession( );
        using ( var writer = new SessionStore( path ) )
        {
            using var first = writer.Save( Session.Create( ) with { Info = imageSession.Info }, 0 ).Value;
            Assert.NotNull( first );
            using var second = writer.Save( imageSession, 1, new Dictionary<AssetId, byte[]> { [asset] = bytes } ).Value;
            Assert.NotNull( second );
            File.Delete( Path.Combine( _directory.FullName, second.AssetsDir, asset.Sha256Hex ) );
        }

        var codec = new CountingCodec( );
        using var store = new SessionStore( path, codec.Decode );
        var result = store.Load( allowMissingImages: allowMissing );
        using var loaded = result.Value;

        Assert.True( result.Success, result.Error?.ToString( ) );
        Assert.Equal( expectedRevision, loaded!.Revision );
        Assert.Equal( !allowMissing, result.RecoveredFromBackup );
        Assert.Equal( allowMissing ? [asset] : [], result.MissingImages );
        Assert.Equal( allowMissing ? 1 : 2, codec.Decodes );
    }

    private sealed class CountingCodec
    {
        internal int Decodes { get; private set; }

        internal LoadResult Decode( byte[] bytes )
        {
            Decodes++;

            return SessionCodec.Decode( bytes );
        }
    }

    public void Dispose( ) => _directory.Delete( true );
}
