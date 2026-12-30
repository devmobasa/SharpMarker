using Wayscriber.Domain;
using Wayscriber.Services.Persistence;
using Wayscriber.TestSupport;

namespace Wayscriber.Services.Tests;

/// <summary>Settings' saved-session actions, as Wayscriber's session page offers them, over temporary files only.</summary>
public sealed partial class SessionLibraryTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory( "sharp-next-library-" )
        .FullName;

    private string Catalogue => Path.Combine( _root, "state", "sessions.json" );

    private string PathFor( string name ) => Path.Combine( _root, name + ".wayscriber" );

    /// <summary>A saved named session with one image, catalogued under <paramref name="label"/>.</summary>
    private string Saved( string name, string label, string? assetsDir = null )
    {
        var (session, id, bytes) = SessionStoreTests.ImageSession( );
        var path = PathFor( name );
        using ( var store = new SessionStore( path ) )
        {
            using var saved = store.Save( session with { Info = session.Info with { Name = name } }, 0,
                    new Dictionary<AssetId, byte[]> { [id] = bytes }, assetsDir )
                .Value!;

            var catalogue = new SessionCatalogue( Catalogue );
            Assert.True( catalogue.Record( new( saved.Session.Info.Id, name, path, saved.Session.Info.CreatedUtc, null, saved.SavedAtUtc ) ).Success );
            Assert.True( catalogue.RenameDisplayName( path, label ).Success );
        }

        return path;
    }

    [Fact]
    public void TheListShowsEachSessionsFilesAndRenameAndForgetTouchOnlyTheCatalogue( )
    {
        var path = Saved( "Lecture", "Lecture 4" );
        var bytes = File.ReadAllBytes( path );
        var library = new SessionLibrary( Catalogue );

        var item = Assert.Single( library.Load( ).Items );
        Assert.Equal( "Lecture 4", item.Entry.DisplayName );
        Assert.True( item.Artifacts is { Primary: true, Backup: false, Damaged: false, Images: true } );
        Assert.True( item.Artifacts.Bytes > bytes.Length );

        var renamed = library.Rename( path, "  Week 4  " );
        Assert.True( renamed.Success );
        Assert.Equal( "Week 4", Assert.Single( renamed.Items ).Entry.DisplayName );
        Assert.Equal( SessionLibraryError.InvalidName, library.Rename( path, "Bad\nname" ).Error );
        Assert.Equal( SessionLibraryError.InvalidName, library.Rename( path, new string( 'n', 65 ) ).Error );

        var forgotten = library.Forget( path );
        Assert.True( forgotten.Success );
        Assert.Empty( forgotten.Items );
        Assert.Equal( bytes, File.ReadAllBytes( path ) );
        Assert.Equal( SessionLibraryError.NotInCatalogue, library.Rename( path, "Gone" ).Error );
    }

    [Fact]
    [Trait( "Category", "MacKnownFailure" )]
    public void DuplicateCopiesTheSessionWithItsImagesUnderTheSourcesLabelAndANewIdentity( )
    {
        var path = Saved( "Lecture", "Lecture 4" );
        var library = new SessionLibrary( Catalogue );
        var target = SessionLibrary.SiblingTarget( path, "copy" );

        var duplicated = library.Duplicate( path, target, SessionStorePolicy.Default );

        Assert.True( duplicated.Success, duplicated.Error?.ToString( ) );
        Assert.Equal( PathFor( "Lecture copy" ), duplicated.Path );
        Assert.False( duplicated.Partial );
        Assert.True( File.Exists( path ) );
        Assert.Equal( 2, duplicated.Items.Length );
        Assert.All( duplicated.Items, item => Assert.Equal( "Lecture 4", item.Entry.DisplayName ) );
        using var source = new SessionStore( path );
        using var copy = new SessionStore( target );
        using var original = source.Load( )
            .Value!;

        using var loaded = copy.Load( )
            .Value!;

        Assert.NotEqual( original.Session.Info.Id, loaded.Session.Info.Id );
        Assert.Equal( original.Session.Document.Scenes.Length, loaded.Session.Document.Scenes.Length );
        Assert.Single( loaded.RetainedAssets );
        Assert.Equal( SessionLibraryError.DestinationExists, library.Duplicate( path, target, SessionStorePolicy.Default ).Error );
    }

    [Fact]
    [Trait( "Category", "MacKnownFailure" )]
    public void MoveTakesTheFilesAndImagesToTheTargetKeepingTheIdentityAndLabel( )
    {
        var path = Saved( "Lecture", "Lecture 4" );
        Directory.CreateDirectory( Path.Combine( _root, "archive" ) );
        Guid id;
        using ( var before = new SessionStore( path ) )
        {
            using var original = before.Load( )
                .Value!;

            id = original.Session.Info.Id;
        }

        var library = new SessionLibrary( Catalogue );
        var moved = library.Move( path, "archive/Week 4", SessionStorePolicy.Default );

        Assert.True( moved.Success, moved.Error?.ToString( ) );
        Assert.Equal( Path.Combine( _root, "archive", "Week 4.wayscriber" ), moved.Path );
        Assert.False( File.Exists( path ) );
        Assert.False( Directory.Exists( Path.Combine( _root, "Lecture.assets" ) ) );
        var item = Assert.Single( moved.Items );
        Assert.Equal( moved.Path, item.Entry.Path );
        Assert.Equal( "Lecture 4", item.Entry.DisplayName );
        using var after = new SessionStore( moved.Path! );
        using var loaded = after.Load( )
            .Value!;

        Assert.Equal( id, loaded.Session.Info.Id );
        Assert.Single( loaded.RetainedAssets );
    }

    [Fact]
    [Trait( "Category", "MacKnownFailure" )]
    public void ClearKeepsARecoveryCopyAndLeavesTheEntryShowingNoSavedFiles( )
    {
        var path = Saved( "Lecture", "Lecture 4" );
        var library = new SessionLibrary( Catalogue );

        var cleared = library.Clear( path, SessionStorePolicy.Default );

        Assert.True( cleared.Success, cleared.Error?.ToString( ) );
        Assert.False( File.Exists( path ) );
        Assert.StartsWith( Path.Combine( _root, "Lecture.recovery-" ), cleared.Path, StringComparison.Ordinal );
        using var recovery = new SessionStore( cleared.Path! );
        Assert.True( recovery.Load( ).Success );
        var item = Assert.Single( cleared.Items );
        Assert.False( item.Artifacts.Any );
        Assert.True( library.Clear( path, SessionStorePolicy.Default ).NothingSaved );
    }

    [Fact]
    public void ASessionARunningInstanceHoldsIsRefusedForEveryFileAction( )
    {
        var path = Saved( "Lecture", "Lecture 4" );
        var bytes = File.ReadAllBytes( path );
        var library = new SessionLibrary( Catalogue, files: FastLocks.Operations );
        using var live = SessionStore.TryAcquireOwnership( path );

        Assert.NotNull( live );
        Assert.Equal( SessionLibraryError.InUse, library.Clear( path, SessionStorePolicy.Default ).Error );
        Assert.Equal( SessionLibraryError.InUse, library.Move( path, "Moved", SessionStorePolicy.Default ).Error );
        Assert.Equal( SessionLibraryError.InUse, library.Duplicate( path, "Copy", SessionStorePolicy.Default ).Error );
        Assert.True( library.Rename( path, "Still renameable" ).Success );
        Assert.Equal( bytes, File.ReadAllBytes( path ) );
    }

    [Fact]
    public void TargetsResolveBesideTheSourceAndRefuseFoldersThatDoNotExist( )
    {
        var path = Saved( "Lecture", "Lecture 4" );
        var library = new SessionLibrary( Catalogue );

        Assert.Equal( PathFor( "Week 4" ), SessionLibrary.ResolveTarget( path, " Week 4 " ) );
        Assert.Equal( Path.Combine( _root, "notes.wayscriber-session" ), SessionLibrary.ResolveTarget( path, "notes.wayscriber-session" ) );
        Assert.Null( SessionLibrary.ResolveTarget( path, "   " ) );
        Assert.Equal( SessionLibraryError.InvalidTarget, library.Move( path, "missing/Week 4", SessionStorePolicy.Default ).Error );
        Assert.Equal( SessionLibraryError.InvalidTarget, library.Duplicate( path, path, SessionStorePolicy.Default ).Error );
        Assert.True( File.Exists( path ) );
    }

    public void Dispose( ) => Directory.Delete( _root, recursive: true );
}
