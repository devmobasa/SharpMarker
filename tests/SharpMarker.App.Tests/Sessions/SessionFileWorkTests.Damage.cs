using System.Security.Cryptography;
using SharpMarker.App;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.Services.Persistence;
using SharpMarker.TestSupport;

namespace SharpMarker.App.Tests;

/// <summary>Session info reads every damaged form of a session without recovery, leaving each file byte for byte as it was.</summary>
public sealed partial class SessionFileWorkTests
{
    public enum InfoDamage
    {
        BadJson, BadAsset, MissingAsset, BadBackup, BothBad
    }

    [Theory]
    [InlineData( InfoDamage.BadJson )]
    [InlineData( InfoDamage.BadAsset )]
    [InlineData( InfoDamage.MissingAsset )]
    [InlineData( InfoDamage.BadBackup )]
    [InlineData( InfoDamage.BothBad )]
    public void InfoLeavesEveryFileOfADamagedSessionAsItWas( InfoDamage damage )
    {
        var root = Directory.CreateTempSubdirectory( "sm-session-info-damaged-" );
        try
        {
            var path = Path.Combine( root.FullName, "Lecture.wayscriber" );
            var (session, image) = Layered( path );
            Damage( damage, path, image );
            var before = SessionFiles( root );
            using var snapshot = new StoredSession( session, 2, "Lecture.assets", DateTimeOffset.UtcNow );

            using var delivered = SessionFileWork.Run( Input( root, SessionFileAction.Info, path, snapshot ), TestContext.Current.CancellationToken );

            Assert.NotNull( delivered.Summary );
            Assert.Equal( before.Keys.Order( StringComparer.Ordinal ), SessionFiles( root ).Keys.Order( StringComparer.Ordinal ) );
            Assert.All( before, file => Assert.Equal( file.Value, File.ReadAllBytes( file.Key ) ) );
        }
        finally
        {
            root.Delete( true );
        }
    }

    /// <summary>A session whose primary shows an image while its backup, the revision before, does not.</summary>
    private static (Session Session, string Image) Layered( string path )
    {
        var bytes = ScenePngBuilder.Padded( 256, 1 );
        var id = new AssetId( Convert.ToHexStringLower( SHA256.HashData( bytes ) ) );
        var plain = Session.Create( "Lecture" );
        var imported = ImageSceneEdits.Import( plain, new( id, "image/png", 1, 1, bytes.Length ), "Picture", KindCatalog.Create( ) );
        Assert.True( imported.Success );
        using var store = new SessionStore( path );
        using var first = store.Save( plain, 0 )
            .Value!;

        using var second = store.Save( imported.Value, first.Revision, new Dictionary<AssetId, byte[]> { [id] = bytes } )
            .Value;

        Assert.NotNull( second );

        return (imported.Value, Path.Combine( Path.GetDirectoryName( path )!, "Lecture.assets", id.Sha256Hex ));
    }

    private static void Damage( InfoDamage damage, string path, string image )
    {
        if ( damage is InfoDamage.BadJson or InfoDamage.BothBad )
        {
            File.WriteAllText( path, "{ damaged" );
        }

        if ( damage is InfoDamage.BadBackup or InfoDamage.BothBad )
        {
            File.WriteAllText( path + ".bak", "{ damaged" );
        }

        if ( damage is InfoDamage.BadAsset or InfoDamage.MissingAsset )
        {
            File.Delete( image );
        }

        if ( damage is InfoDamage.BadAsset )
        {
            File.WriteAllText( image, "tampered" );
        }
    }

    /// <summary>Every saved file with its bytes; locks and the recent list may be created by any session operation.</summary>
    private static Dictionary<string, byte[]> SessionFiles( DirectoryInfo root ) => Directory
        .EnumerateFiles( root.FullName, "*", SearchOption.AllDirectories )
        .Where( file => !file.EndsWith( ".lock", StringComparison.Ordinal ) && !file.EndsWith( "catalogue.json", StringComparison.Ordinal ) )
        .ToDictionary( file => file, File.ReadAllBytes );
}
