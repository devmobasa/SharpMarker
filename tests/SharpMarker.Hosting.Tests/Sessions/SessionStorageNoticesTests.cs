using SharpMarker.Domain;
using SharpMarker.Interaction.Operations;
using SharpMarker.Services.Persistence;

namespace SharpMarker.Hosting.Tests;

/// <summary>Storage reports a session's image bytes and an overfull page as facts; the overlay turns them into the notices it shows.</summary>
public sealed class SessionStorageNoticesTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory( "sm-storage-facts-" );

    [Theory]
    [InlineData( 512L * 1024 * 1024 - 1, null )]
    [InlineData( 512L * 1024 * 1024, 512L )]
    [InlineData( 513L * 1024 * 1024 + 1, 513L )]
    public void AnImageFolderOfFiveHundredTwelveMiBOrMoreIsWarnedAbout( long bytes, long? warnedMiB )
    {
        var path = Path.Combine( _root.FullName, "Demo.wayscriber" );
        using var store = new SessionStore( path );
        using ( var saved = store.Save( Session.Create( ), 0 ).Value! )
        {
            // Sparse: the folder's bytes are counted from the file's size, without allocating or reading them.
            using var image = File.Create( Path.Combine( _root.FullName, saved.AssetsDir, new string( 'a', 64 ) ) );
            image.SetLength( bytes );
        }

        using var loaded = store.Load( ).Value!;
        var expected = warnedMiB is { } size ? new SessionStorageWarningNotice( 512, size, "Demo.assets" ) : null;

        Assert.Equal( bytes, loaded.AssetBytes );
        Assert.Equal( expected, SessionStorageNotices.Storage( loaded ) );
    }

    [Fact]
    public void APageOpenedOverTheShapeLimitIsExplained( )
    {
        using var stored = new StoredSession( Session.Create( ), 1, "Demo.assets", DateTimeOffset.UnixEpoch );
        using var overfull = stored with { ShapesOverLimit = new( 3, 1 ) };

        Assert.Equal( new SessionShapesOverLimitNotice( 1, 3 ), SessionStorageNotices.ShapeLimit( overfull ) );
        Assert.Null( SessionStorageNotices.ShapeLimit( stored ) );
        Assert.Null( SessionStorageNotices.ShapeLimit( null ) );
        Assert.Null( SessionStorageNotices.Storage( null ) );
    }

    public void Dispose( ) => _root.Delete( true );
}
