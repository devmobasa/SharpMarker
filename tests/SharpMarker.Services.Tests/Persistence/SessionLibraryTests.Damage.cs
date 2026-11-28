using SharpMarker.Domain;
using SharpMarker.Services.Persistence;

namespace SharpMarker.Services.Tests;

/// <summary>
/// Every Settings action that reads a session refuses each damaged form of it and leaves every file byte for byte as it was: no
/// recovery, quarantine, rename or repair, whatever the action would otherwise have done.
/// </summary>
public sealed partial class SessionLibraryTests
{
    public enum Damage
    {
        BadJson, BadAsset, MissingAsset, BadBackup, BothBad
    }

    public enum LibraryAction
    {
        Duplicate, Move, Clear
    }

    public static TheoryData<Damage, LibraryAction> DamagedSources( )
    {
        var data = new TheoryData<Damage, LibraryAction>( );
        foreach ( var damage in Enum.GetValues<Damage>( ) )
        {
            foreach ( var action in Enum.GetValues<LibraryAction>( ) )
            {
                data.Add( damage, action );
            }
        }

        return data;
    }

    [Theory]
    [MemberData( nameof( DamagedSources ) )]
    public void AnActionOnADamagedSourceIsRefusedAndLeavesEveryFileAsItWas( Damage damage, LibraryAction action )
    {
        var (path, image) = Layered( );
        Apply( damage, path, image );
        var before = Files( );
        var library = new SessionLibrary( Catalogue );

        var result = action switch
        {
            LibraryAction.Duplicate => library.Duplicate( path, "Copy", SessionStorePolicy.Default ),
            LibraryAction.Move => library.Move( path, "Moved", SessionStorePolicy.Default ),
            _ => library.Clear( path, SessionStorePolicy.Default )
        };

        Assert.Equal( SessionLibraryError.Unreadable, result.Error );
        Assert.Equal( before.Keys.Order( StringComparer.Ordinal ), Files( ).Keys.Order( StringComparer.Ordinal ) );
        Assert.All( before, file => Assert.Equal( file.Value, File.ReadAllBytes( file.Key ) ) );
    }

    [Fact]
    public void AnIntactLayeredSourceIsStillDuplicated( )
    {
        var (path, _) = Layered( );
        var before = Files( );

        var duplicated = new SessionLibrary( Catalogue ).Duplicate( path, "Copy", SessionStorePolicy.Default );

        Assert.True( duplicated.Success, duplicated.Error?.ToString( ) );
        Assert.All( before, file => Assert.Equal( file.Value, File.ReadAllBytes( file.Key ) ) );
    }

    /// <summary>
    /// A catalogued session whose primary shows an image while its backup, an older revision, does not, so a damaged image or primary leaves
    /// a loadable backup that recovery would fall back to.
    /// </summary>
    private (string Path, string Image) Layered( )
    {
        var (session, id, bytes) = SessionStoreTests.ImageSession( );
        var path = PathFor( "Lecture" );
        using ( var store = new SessionStore( path ) )
        {
            using var first = store.Save( Session.Create( "Lecture" ) with { Info = session.Info }, 0 )
                .Value!;

            using var second = store.Save( session, first.Revision, new Dictionary<AssetId, byte[]> { [id] = bytes } )
                .Value;

            Assert.NotNull( second );
        }

        Assert.True( new SessionCatalogue( Catalogue ).Record( new( session.Info.Id, "Lecture", path, session.Info.CreatedUtc, null, null ) ).Success );

        return (path, Path.Combine( _root, "Lecture.assets", id.Sha256Hex ));
    }

    private static void Apply( Damage damage, string path, string image )
    {
        if ( damage is Damage.BadJson or Damage.BothBad )
        {
            File.WriteAllText( path, "{ damaged" );
        }

        if ( damage is Damage.BadBackup or Damage.BothBad )
        {
            File.WriteAllText( path + ".bak", "{ damaged" );
        }

        if ( damage is Damage.BadAsset or Damage.MissingAsset )
        {
            File.Delete( image );
        }

        if ( damage is Damage.BadAsset )
        {
            File.WriteAllText( image, "tampered" );
        }
    }
}
