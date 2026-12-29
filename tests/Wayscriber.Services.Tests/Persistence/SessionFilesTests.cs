using System.Text;
using System.Text.RegularExpressions;
using Wayscriber.Config.Storage;
using Wayscriber.Domain;
using Wayscriber.Services.Persistence;

namespace Wayscriber.Services.Tests;

/// <summary>
/// The names and small records stored beside a session are the ones earlier releases wrote, so old sessions still open and their
/// leftovers are still recognised.
/// </summary>
public sealed class SessionFilesTests : IDisposable
{
    private const string Hash = "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";

    private const string Guid32 = "0123456789abcdef0123456789abcdef";

    private readonly string _root = Directory.CreateTempSubdirectory( "sharp-next-files-" ).FullName;

    [Fact]
    [Trait( "Category", "WindowsKnownFailure" )]
    public void TheNamesBesideARootAreTheStoredOnes( )
    {
        var session = Path.Combine( _root, "Lecture 4.wayscriber" );
        var assets = Path.Combine( _root, "Lecture 4.assets" );
        var files = new SessionFiles( session );

        Assert.Equal( _root, files.Directory );
        Assert.Equal( "Lecture 4.wayscriber", files.Name );
        Assert.Equal( session + ".bak", files.Backup );
        Assert.Equal( session + ".lock", files.WriterLock );
        Assert.Equal( session + ".active.lock", files.LiveLock );
        Assert.Equal( session + ".copy", files.CopyJournal );
        Assert.Equal( "Lecture 4.assets", files.DefaultAssetsDir );
        Assert.Equal( assets, files.AssetFolder( files.DefaultAssetsDir ) );
        Assert.Equal( "Lecture 4.wayscriber*.damaged-*", files.DamagedPattern );
        Assert.Equal( "Lecture 4.wayscriber.tmp-*", files.TemporaryPattern );
        Assert.Equal( Path.Combine( assets, ".owner" ), SessionFiles.OwnerMarker( assets ) );
        Assert.Matches( "^" + Regex.Escape( session + ".bak.damaged-" ) + "[0-9a-f]{32}$", SessionFiles.DamagedCopy( files.Backup ) );
    }

    [Theory]
    [InlineData( "Lecture 4.wayscriber.tmp-" + Guid32, true )]
    [InlineData( "Lecture 4.wayscriber.tmp-0123456789abcdef0123456789abcde", false )]
    [InlineData( "Lecture 4.wayscriber.tmp-" + Guid32 + "0", false )]
    [InlineData( "Lecture 4.wayscriber.tmp-0123456789abcdef0123456789abcdeg", false )]
    [InlineData( "Lecture 4.wayscriber.bak.tmp-" + Guid32, false )]
    public void ARootsUnfinishedWritesAreRecognised( string name, bool temporary ) =>
        Assert.Equal( temporary, new SessionFiles( "/sessions/Lecture 4.wayscriber" ).IsTemporary( name ) );

    [Theory]
    [InlineData( Hash, true, false, false, false )]
    [InlineData( "0123456789ABCDEF0123456789ABCDEF0123456789ABCDEF0123456789ABCDEF", true, false, false, false )]
    [InlineData( "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcde", false, false, false, false )]
    [InlineData( Hash + ".tmp-" + Guid32, false, true, false, false )]
    [InlineData( Hash + ".tmp-a", false, true, false, false )]
    [InlineData( Hash + ".tmp-", false, false, false, false )]
    [InlineData( ".owner", false, false, true, false )]
    [InlineData( ".owner.tmp-" + Guid32, false, false, false, true )]
    [InlineData( ".owner.tmp-a", false, false, false, false )]
    public void AnImageFoldersFilesAreRecognised( string name, bool image, bool imageWrite, bool marker, bool markerWrite )
    {
        Assert.Equal( image, SessionFiles.IsAssetFile( name ) );
        Assert.Equal( imageWrite, SessionFiles.IsAssetTemporary( name ) );
        Assert.Equal( marker, SessionFiles.IsOwnerMarker( name ) );
        Assert.Equal( markerWrite, SessionFiles.IsOwnerTemporary( name ) );
    }

    [Fact]
    public void AnImageFoldersOwnerMarkerNamesTheSessionAndItsRoot( )
    {
        var (session, id, bytes) = SessionStoreTests.ImageSession( );
        var path = Path.Combine( _root, "Lecture 4.wayscriber" );
        using var store = new SessionStore( path );
        using var saved = store.Save( session, 0, new Dictionary<AssetId, byte[]> { [id] = bytes } ).Value;

        var marker = File.ReadAllText( Path.Combine( _root, "Lecture 4.assets", ".owner" ) );

        Assert.Equal( "wayscriber.assets\n" + session.Info.Id.ToString( "D" ) + "\nLecture 4.wayscriber", marker );
    }

    [Fact]
    public void ACopysAdmissionJournalNamesItsSourceAndItsIdentity( )
    {
        var destination = Path.Combine( _root, "Copy.wayscriber" );
        var source = Path.Combine( _root, "Original.wayscriber" );
        var sourceId = Guid.NewGuid( );
        var copyId = Guid.NewGuid( );

        Assert.Equal( copyId, PendingCopy.Begin( destination, source, sourceId, copyId, FileOperations.Durable ) );
        Assert.Equal( copyId, PendingCopy.Begin( destination, source, sourceId, null, FileOperations.Durable ) );

        var journal = File.ReadAllText( destination + ".copy" );

        Assert.Equal( "wayscriber.copy.v1\n" + Base64( source ) + "\n" + sourceId.ToString( "D" ) + "\n" + copyId.ToString( "D" ) + "\n" +
                      Base64( "Copy.wayscriber" ), journal );
        Assert.Throws<IOException>( ( ) => PendingCopy.Begin( destination, source, Guid.NewGuid( ), null, FileOperations.Durable ) );
    }

    [Fact]
    public void ACreatesAdmissionJournalReadsBackItsIdentity( )
    {
        var destination = Path.Combine( _root, "New.wayscriber" );
        var created = PendingCopy.Begin( destination, PendingCopy.CreateSource, Guid.Empty, null, FileOperations.Durable );

        Assert.NotNull( created );
        Assert.Equal( created, PendingCopy.Begin( destination, PendingCopy.CreateSource, Guid.Empty, null, FileOperations.Durable ) );
        Assert.True( PendingCopy.Complete( destination, FileOperations.Durable ) );
        Assert.False( File.Exists( destination + ".copy" ) );
    }

    private static string Base64( string value ) => Convert.ToBase64String( Encoding.UTF8.GetBytes( value ) );

    public void Dispose( ) => Directory.Delete( _root, recursive: true );
}
