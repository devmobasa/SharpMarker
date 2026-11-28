using System.IO.Compression;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.Services.Persistence;

namespace SharpMarker.Services.Tests;

/// <summary>Wayscriber's session file settings: compression, backups, history and the file size cap, read back under any policy.</summary>
public sealed partial class SessionStoreTests
{
    [Theory]
    [InlineData( SessionCompression.Off, 0, false )]
    [InlineData( SessionCompression.On, 0, true )]
    [InlineData( SessionCompression.Auto, 1, true )]
    [InlineData( SessionCompression.Auto, 1_000_000, false )]
    public void CompressionFollowsThePolicyAndEveryPolicyReadsTheFileBack( SessionCompression compression, long threshold, bool gzip )
    {
        var policy = new SessionStorePolicy { Compression = compression, CompressionThresholdBytes = threshold };
        using var writer = new SessionStore( PathFor( ), policy: policy );
        var session = Session.Create( "Compressed" );
        using var saved = writer.Save( session, 0 )
            .Value;

        Assert.NotNull( saved );
        var bytes = File.ReadAllBytes( PathFor( ) );
        Assert.Equal( gzip, bytes is [0x1f, 0x8b, ..] );
        using var reader = new SessionStore( PathFor( ) );
        using var loaded = reader.Load( )
            .Value;

        Assert.Equal( session.Info.Id, loaded!.Session.Info.Id );
        Assert.Equal( "Compressed", loaded.Session.Info.Name );
    }

    [Fact]
    public void ACompressedRecoveryCopyIsStillDiscoveredFromItsHeader( )
    {
        var policy = new SessionStorePolicy { Compression = SessionCompression.On };
        var path = PathFor( "Lecture.recovery-" +
                            Guid
                                .NewGuid( )
                                .ToString( "N" ) );

        using var state = new StoredSession( Session.Create( "Lecture" ), 0, "Lecture.assets", DateTimeOffset.UnixEpoch );
        var recovered = new SessionOperations( policy: policy ).SaveRecovery( state, path );
        using var recovery = recovered.Active!.Value;

        Assert.Equal( [0x1f, 0x8b], File.ReadAllBytes( path )[..2] );
        var entry = Assert.Single( RecoverySessions.Discover( _root, new SessionCatalogue( Path.Combine( _root, "sessions.json" ) ) ) );
        Assert.Equal( path, entry.Path );
    }

    [Fact]
    public void ACompressedRootThatExpandsPastTheRootLimitIsRefusedAndLeftInPlace( )
    {
        using ( var file = File.Create( PathFor( ) ) )
        {
            using var gzip = new GZipStream( file, CompressionLevel.Fastest );
            var zeros = new byte[1024 * 1024];
            for ( var written = 0L; written <= SharpMarker.Config.Storage.StorageLimits.SessionRootBytes; written += zeros.Length )
            {
                gzip.Write( zeros );
            }
        }

        var length = new FileInfo( PathFor( ) ).Length;
        using var store = new SessionStore( PathFor( ) );

        Assert.Equal( LoadError.TooLarge, store.Inspect( ).Error );
        Assert.Equal( LoadError.TooLarge, store.Load( ).Error );
        Assert.Equal( length, new FileInfo( PathFor( ) ).Length );
    }

    [Fact]
    public void ADamagedCompressedRootReadsAsInvalidAndFallsBackToItsBackup( )
    {
        using var store = new SessionStore( PathFor( ) );
        using var first = store.Save( Session.Create( "First" ), 0 )
            .Value!;

        using var second = store.Save( first.Session with { Info = first.Session.Info with { Name = "Second" } }, first.Revision )
            .Value!;

        File.WriteAllBytes( PathFor( ), [0x1f, 0x8b, 0x08, 0x00, 0xff, 0xff] );
        Assert.Equal( LoadError.InvalidJson, store.Inspect( ).Error );
        using var loaded = store.Load( )
            .Value;

        Assert.Equal( "First", loaded!.Session.Info.Name );
    }

    [Fact]
    public void BackupsOffWritesNoBackupAndLeavesAnOlderOneAsItWas( )
    {
        var policy = new SessionStorePolicy { KeepBackup = false };
        using var store = new SessionStore( PathFor( ), policy: policy );
        using var first = store.Save( Session.Create( "First" ), 0 )
            .Value!;

        using var second = store.Save( first.Session with { Info = first.Session.Info with { Name = "Second" } }, first.Revision )
            .Value!;

        Assert.False( File.Exists( PathFor( ) + ".bak" ) );
        using var backedUp = new SessionStore( PathFor( ) );
        using var third = backedUp.Save( second.Session with { Info = second.Session.Info with { Name = "Third" } }, second.Revision )
            .Value!;

        var older = File.ReadAllBytes( PathFor( ) + ".bak" );
        using var fourth = store.Save( third.Session with { Info = third.Session.Info with { Name = "Fourth" } }, third.Revision )
            .Value!;

        Assert.Equal( older, File.ReadAllBytes( PathFor( ) + ".bak" ) );
        using var loaded = store.Load( )
            .Value;

        Assert.Equal( "Fourth", loaded!.Session.Info.Name );
    }

    /// <summary>
    /// Without history the file holds no undo or redo steps and opens with none, while the session handed back keeps its history and holds
    /// the image only that history shows. With no backup to keep it, that image leaves the folder, yet undoing in the running overlay still
    /// finds it and the next save still succeeds.
    /// </summary>
    [Fact]
    public void WithoutHistoryTheFileHasNoStepsWhileTheImagesOnlyHistoryShowsStayHeld( )
    {
        var (session, id, bytes) = ImageSession( );
        var kinds = KindCatalog.Create( );
        var page = session.Document.Active;
        var policy = new SessionStorePolicy { PersistHistory = false, KeepBackup = false };
        using var store = new SessionStore( PathFor( ), policy: policy );
        using var first = store.Save( session, 0, new Dictionary<AssetId, byte[]> { [id] = bytes } )
            .Value!;

        var edited = HistoryEdits.Commit( session, page.Id, page with { Background = new TransparentBackground( ) }, "Remove image", kinds )
            .Value;

        using var second = store.SaveRetained( first with { Session = edited }, null )
            .Value!;

        Assert.False( File.Exists( Path.Combine( _root, second.AssetsDir, id.Sha256Hex ) ) );
        Assert.NotEmpty( second.Session.Histories[page.Id].Undo );
        Assert.Equal( bytes, Held( second, id ) );
        using var third = store.SaveRetained( second with { Session = edited with { Info = edited.Info with { Name = "Third" } } }, null )
            .Value;

        Assert.NotNull( third );
        using var reopened = new SessionStore( PathFor( ) );
        using var loaded = reopened.Load( )
            .Value;

        Assert.All( loaded!.Session.Histories.Values, history => Assert.True( history is { Undo.IsEmpty: true, Redo.IsEmpty: true } ) );
        Assert.IsType<TransparentBackground>( loaded.Session.Document.Active.Background );
    }

    [Fact]
    public void AFileOverTheSizeCapIsRefusedAndTheSavedRootStays( )
    {
        using var store = new SessionStore( PathFor( ) );
        using var first = store.Save( Session.Create( "Small" ), 0 )
            .Value!;

        var before = File.ReadAllBytes( PathFor( ) );
        using var capped = new SessionStore( PathFor( ), policy: new SessionStorePolicy { MaximumFileBytes = before.Length } );
        var refused = capped.Save( first.Session with { Info = first.Session.Info with { Name = "A longer name than before" } }, first.Revision );

        Assert.Equal( SaveError.FileSizeCap, refused.Error );
        Assert.Null( refused.Value );
        Assert.Equal( before, File.ReadAllBytes( PathFor( ) ) );
    }

    [Fact]
    public void ThePolicyComesFromTheSessionSettings( )
    {
        var policy = SessionStorePolicy.From( new SessionConfig
        {
            PersistHistory = false,
            BackupRetention = 0,
            Compress = SessionCompression.Auto,
            AutoCompressThresholdKb = 3,
            MaxFileSizeMb = 2
        } );

        Assert.Equal( new SessionStorePolicy
        {
            PersistHistory = false,
            KeepBackup = false,
            Compression = SessionCompression.Auto,
            CompressionThresholdBytes = 3 * 1024,
            MaximumFileBytes = 2 * 1024 * 1024
        }, policy );

        Assert.Equal( SessionStorePolicy.Default, SessionStorePolicy.From( new SessionConfig( ) ) );
    }
}
