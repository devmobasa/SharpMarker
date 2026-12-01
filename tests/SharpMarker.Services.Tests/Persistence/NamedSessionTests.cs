using System.Diagnostics;
using SharpMarker.Config;
using SharpMarker.Config.Storage;
using SharpMarker.Domain;
using SharpMarker.Services.Persistence;

namespace SharpMarker.Services.Tests;

public sealed class NamedSessionTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory( "sharp-next-named-" ).FullName;

    private string PathFor( string name ) => Path.Combine( _root, name + ".wayscriber" );

    private (SessionStore Store, StoredSession State, AssetId Id) Source( )
    {
        var (session, id, bytes) = SessionStoreTests.ImageSession( );
        var store = new SessionStore( PathFor( "Original" ) );
        var saved = store.Save( session, 0, new Dictionary<AssetId, byte[]> { [id] = bytes } );
        Assert.True( saved.Success );

        return (store, saved.Value!, id);
    }

    [Fact]
    public void StartupDiscoversDurableRecoveryAndRecordsAnIndependentRecentSession( )
    {
        var (store, state, _) = Source( );
        using var sourceOwner = store;
        using var captured = state;
        {
            var path = PathFor( "Original.recovery-" +
                                Guid
                                    .NewGuid( )
                                    .ToString( "N" ) );

            var recovered = new SessionOperations( ).SaveRecovery( state, path );
            using var recovery = recovered.Active!.Value;
            var catalogue = new SessionCatalogue( Path.Combine( _root, "sessions.json" ) );
            File.WriteAllText( PathFor( "invalid.recovery-not-a-guid" ), "invalid" );
            var entry = Assert.Single( RecoverySessions.Discover( _root, catalogue ) );
            Assert.Equal( path, entry.Path );
            Assert.NotEqual( state.Session.Info.Id, entry.Id );
            var recent = Assert.Single( catalogue.Load( )
                .Entries );

            Assert.Equal( entry, recent.Entry );
            Assert.False( recent.Missing );
            RecoverySessions.Acknowledge( entry.Path );
            Assert.Empty( RecoverySessions.Discover( _root, catalogue ) );
            Assert.Single( catalogue.Load( )
                .Entries );

            using var restored = new SessionStore( store.Path ).Load( ).Value;

            Assert.Equal( state.Session.Info.Id, restored!.Session.Info.Id );
        }
    }

    [Fact]
    public void RecoveryDiscoveryReadsHeadersWithoutOpeningOrHashingItsImageAssets( )
    {
        var (store, state, id) = Source( );
        using var sourceOwner = store;
        using var captured = state;
        var path = PathFor( "Original.recovery-" +
                            Guid
                                .NewGuid( )
                                .ToString( "N" ) );

        var recovered = new SessionOperations( ).SaveRecovery( state, path );
        using var recovery = recovered.Active!.Value;
        var asset = Path.Combine( _root, Path.GetFileNameWithoutExtension( path ) + ".assets", id.Sha256Hex );
        File.WriteAllBytes( asset, [0] );
        var catalogue = new SessionCatalogue( Path.Combine( _root, "sessions.json" ) );
        var entry = Assert.Single( RecoverySessions.Discover( _root, catalogue ) );
        Assert.Equal( recovered.Active.Value.Session.Info.Id, entry.Id );

        // Discovery is a header receipt; the normal open still performs full validation.
        using var opened = new SessionStore( path );
        Assert.False( opened.Load( )
            .Success );
    }

    [Fact]
    [Trait( "Category", "MacKnownFailure" )]
    public void SaveAsCreatesIndependentPairAndNewIdAndRefusesExistingDestination( )
    {
        var (store, state, id) = Source( );
        var operations = new SessionOperations( );
        var copied = operations.SaveAs( store, state, PathFor( "Copy" ) );
        Assert.True( copied.Success );
        Assert.Equal( PathFor( "Copy" ), copied.Active!.Path );
        Assert.NotEqual( state.Session.Info.Id, copied.Active.Value.Session.Info.Id );
        Assert.True( store.Load( )
            .Success );

        Assert.True( new SessionStore( PathFor( "Copy" ) ).Load( )
            .Success );

        Assert.True( File.Exists( Path.Combine( _root, "Copy.assets", id.Sha256Hex ) ) );
        var originalBytes = File.ReadAllBytes( PathFor( "Original" ) );
        Assert.Equal( SessionOperationError.DestinationExists, operations.SaveAs( store, state, PathFor( "Copy" ) )
            .Error );

        Assert.Equal( originalBytes, File.ReadAllBytes( PathFor( "Original" ) ) );
    }

    [Fact]
    public void RenamePublishesBeforeDeletingOldPairAndRetainsSessionId( )
    {
        var (store, state, id) = Source( );
        var renamed = new SessionOperations( ).Rename( store, state, PathFor( "Renamed" ) );
        Assert.True( renamed.Success );
        Assert.False( renamed.CleanupPending );
        Assert.Equal( state.Session.Info.Id, renamed.Active!.Value.Session.Info.Id );
        Assert.False( File.Exists( store.Path ) );
        Assert.False( Directory.Exists( Path.Combine( _root, "Original.assets" ) ) );
        Assert.True( File.Exists( store.Path + ".lock" ) );
        Assert.True( new SessionStore( PathFor( "Renamed" ) ).Load( )
            .Success );

        Assert.True( File.Exists( Path.Combine( _root, "Renamed.assets", id.Sha256Hex ) ) );
    }

    [Theory]
    [InlineData( "publication" )]
    [InlineData( "cleanup" )]
    [Trait( "Category", "MacKnownFailure" )]
    public void RenameFaultLosesNoDrawing( string stage )
    {
        var (store, state, _) = Source( );
        var destination = PathFor( "Renamed" );
        var durable = FileOperations.Durable;
        var files = durable with
        {
            Move = ( source, target, replace ) =>
            {
                if ( stage == "publication" && target == destination )
                {
                    throw new IOException( "Interrupted" );
                }

                durable.Move( source, target, replace );
            },
            Delete = path =>
            {
                if ( stage == "cleanup" )
                {
                    throw new IOException( "Interrupted" );
                }

                File.Delete( path );
            }
        };

        var renamed = new SessionOperations( files ).Rename( store, state, destination );
        Assert.True( store.Load( )
            .Success );

        if ( stage == "publication" )
        {
            Assert.False( renamed.Success );
            Assert.False( File.Exists( destination ) );
        }
        else
        {
            Assert.True( renamed.Success );
            Assert.True( renamed.CleanupPending );
            Assert.True( new SessionStore( destination ).Load( )
                .Success );
        }
    }

    [Fact]
    [Trait( "Category", "MacKnownFailure" )]
    public void ConcurrentlyChangedSourceIsKeptAfterRenamePublication( )
    {
        var (store, state, _) = Source( );
        var destination = PathFor( "Renamed" );
        var durable = FileOperations.Durable;
        var files = durable with
        {
            Move = ( source, target, replace ) =>
            {
                durable.Move( source, target, replace );
                if ( target == destination )
                {
                    Assert.True( store.Save( state.Session with { Info = state.Session.Info with { Name = "Changed elsewhere" } }, state.Revision )
                        .Success );
                }
            }
        };

        var renamed = new SessionOperations( files ).Rename( store, state, destination );
        Assert.True( renamed.Success );
        Assert.True( renamed.CleanupPending );
        Assert.Equal( "Changed elsewhere", store.Load( )
            .Value!.Session.Info.Name );

        Assert.True( new SessionStore( destination ).Load( )
            .Success );
    }

    [Fact]
    public void StaleSaveCreatesConflictCopyAndFailedCopyRefusesSwitch( )
    {
        var (store, state, _) = Source( );
        Assert.True( store.Save( state.Session, state.Revision )
            .Success );

        var result = new SessionOperations( ).SaveOrConflict( store, state );
        Assert.True( result.Success );
        Assert.True( result.ConflictCopy );
        Assert.False( result.Created );
        Assert.NotEqual( store.Path, result.Active!.Path );
        Assert.NotEqual( state.Session.Info.Id, result.Active.Value.Session.Info.Id );
        Assert.Equal( 2, store.Load( )
            .Value!.Revision );

        var files = FileOperations.Durable with { WriteNewFile = ( _, _ ) => throw new IOException( "No space" ) };
        var failed = new SessionOperations( files ).Switch( store, state, PathFor( "Missing" ) );
        Assert.Equal( SessionOperationError.SaveFailed, failed.Error );
        Assert.Null( failed.Active );
    }

    [Fact]
    public void SwitchSavesCurrentBeforeOpeningTargetAndReturnsSavedStateIfTargetFails( )
    {
        var (store, state, _) = Source( );
        var changed = state with { Session = state.Session with { Info = state.Session.Info with { Name = "Edited" } } };
        var result = new SessionOperations( ).Switch( store, changed, PathFor( "Missing" ) );
        Assert.Equal( SessionOperationError.LoadFailed, result.Error );
        Assert.Equal( 2, result.Active!.Value.Revision );
        Assert.Equal( "Edited", store.Load( )
            .Value!.Session.Info.Name );
    }

    [Fact]
    public void CatalogueCapsAtTwentyPreservesMissingEntriesAndOrdersMostRecentFirst( )
    {
        var catalogue = new SessionCatalogue( Path.Combine( _root, "sessions.json" ) );
        for ( var i = 0; i < 22; i++ )
        {
            Assert.True( catalogue.Record( new( Guid.NewGuid( ), "Session " + i, PathFor( i.ToString( ) ), DateTimeOffset.UnixEpoch,
                    DateTimeOffset.UnixEpoch.AddSeconds( i ), null ) )
                .Success );
        }

        var loaded = catalogue.Load( );
        Assert.True( loaded.Success );
        Assert.Equal( 20, loaded.Entries.Length );
        Assert.Equal( "Session 21", loaded.Entries[0].Entry.DisplayName );
        Assert.All( loaded.Entries, entry => Assert.True( entry.Missing ) );
        Assert.True( catalogue.Remove( PathFor( "21" ) )
            .Success );

        Assert.Equal( 19, catalogue.Load( )
            .Entries.Length );
    }

    [Fact]
    [Trait( "Category", "WindowsKnownFailure" )]
    public void DefaultPathsUseOnlyRewriteDirectoriesAndIgnoreRelativeXdgRoots( )
    {
        var paths = new AppPaths( "/state", "/config", "/home/example" );
        Assert.Equal( "/state/wayscriber/default.wayscriber", paths.DefaultSession );
        Assert.Equal( "/state/wayscriber/recent-sessions.json", paths.Catalogue );
        Assert.Equal( "/config/wayscriber/config.json", paths.Config );
        Assert.Equal( "/home/example/.local/state/wayscriber/default.wayscriber", new AppPaths( "relative", "", "/home/example" ).DefaultSession );
        Assert.Equal( "/data/wayscriber/sessions", new AppPaths( "/state", "/config", "/home/example", "/data" ).SessionsDirectory );
    }

    [Fact]
    [Trait( "Category", "MacKnownFailure" )]
    public void CreatingAndOpeningUpdatesCatalogueWithoutLosingOpenedTimeOnSave( )
    {
        var catalogue = new SessionCatalogue( Path.Combine( _root, "sessions.json" ) );
        var operations = new SessionOperations( catalogue: catalogue );
        var created = operations.Create( PathFor( "New" ) );
        Assert.True( created.Success );
        Assert.True( created.Created );
        var refused = operations.Create( PathFor( "New" ) );
        Assert.Equal( (SessionOperationError.DestinationExists, false), (refused.Error!.Value, refused.Created) );
        Assert.True( operations.Open( PathFor( "New" ) )
            .Success );

        var before = Assert.Single( catalogue.Load( )
                .Entries ).Entry;

        Assert.False( Assert.Single( catalogue.Load( )
                .Entries )
            .Missing );

        var saved = operations.SaveOrConflict( new SessionStore( created.Active!.Path ), created.Active.Value );
        Assert.True( saved.Success );
        var after = Assert.Single( catalogue.Load( )
                .Entries ).Entry;

        Assert.Equal( before.LastOpenedUtc, after.LastOpenedUtc );
        Assert.NotNull( after.LastSavedUtc );

        var renamed = operations.Rename( new SessionStore( saved.Active!.Path ), saved.Active.Value, PathFor( "Renamed" ) );
        Assert.True( renamed.Success );
        Assert.Equal( PathFor( "Renamed" ), Assert.Single( catalogue.Load( )
                .Entries )
            .Entry.Path );
    }

    [Fact]
    public void InvalidOrFailedCataloguePublicationRetainsItsPriorBytes( )
    {
        var path = Path.Combine( _root, "sessions.json" );
        var catalogue = new SessionCatalogue( path );
        var entry = new CatalogueEntry( Guid.NewGuid( ), "Valid", PathFor( "Valid" ), DateTimeOffset.UnixEpoch, null, null );
        Assert.True( catalogue.Record( entry )
            .Success );

        var original = File.ReadAllBytes( path );
        Assert.Equal( CatalogueError.InvalidDocument, catalogue.Record( entry with { DisplayName = "" } )
            .Error );

        var files = FileOperations.Durable with { Move = ( _, _, _ ) => throw new IOException( "Interrupted" ) };
        Assert.Equal( CatalogueError.Io, new SessionCatalogue( path, files ).Remove( entry.Path )
            .Error );

        Assert.Equal( original, File.ReadAllBytes( path ) );

        File.WriteAllText( path, "{\"kind\":\"wayscriber.catalogue\",\"schemaVersion\":999,\"sessions\":[]}" );
        var future = File.ReadAllBytes( path );
        Assert.Equal( CatalogueError.InvalidDocument, catalogue.Record( entry )
            .Error );

        Assert.Equal( future, File.ReadAllBytes( path ) );
    }

    [Fact]
    public void FutureBackupIsPreservedAndRefusesLoadAndSave( )
    {
        var (store, state, _) = Source( );
        var root = System.Text.Json.Nodes.JsonNode.Parse( File.ReadAllBytes( store.Path ) )!;
        root["schemaVersion"] = 999;
        var bytes = System.Text.Encoding.UTF8.GetBytes( root.ToJsonString( ) );
        File.WriteAllBytes( store.Path + ".bak", bytes );

        Assert.Equal( LoadError.UnsupportedSchema, store.Load( )
            .Error );

        Assert.Equal( SaveError.InvalidExisting, store.Save( state.Session, state.Revision )
            .Error );

        Assert.Equal( bytes, File.ReadAllBytes( store.Path + ".bak" ) );
    }

    [Theory]
    [InlineData( "backup" )]
    [InlineData( "owner" )]
    public void InterruptedCleanupAfterRootDeletionStillLeavesDestinationUsable( string stage )
    {
        var (store, state, _) = Source( );
        state = store.Save( state.Session, state.Revision ).Value!;

        var files = FileOperations.Durable with
        {
            Delete = path =>
            {
                if ( stage == "backup" && path == store.Path + ".bak" || stage == "owner" && Path.GetFileName( path ) == ".owner" )
                {
                    throw new IOException( "Interrupted" );
                }

                File.Delete( path );
            }
        };

        var renamed = new SessionOperations( files ).Rename( store, state, PathFor( "Renamed" ) );
        Assert.True( renamed.Success );
        Assert.True( renamed.CleanupPending );
        Assert.True( new SessionStore( renamed.Active!.Path ).Load( )
            .Success );
    }

    [Fact]
    [Trait( "Category", "MacKnownFailure" )]
    [Trait( "Category", "WindowsKnownFailure" )]
    public void SaveAsHardLinksImmutableAssetsLocallyAndCopiesAcrossFilesystems( )
    {
        var (store, state, id) = Source( );
        var original = Path.Combine( _root, "Original.assets", id.Sha256Hex );
        Assert.True( new SessionOperations( ).SaveAs( store, state, PathFor( "Local" ) )
            .Success );

        var local = Path.Combine( _root, "Local.assets", id.Sha256Hex );
        Assert.Equal( FileIdentity( original ), FileIdentity( local ) );

        var sharedMemory = Directory.CreateDirectory( Path.Combine( "/dev/shm", "sharp-next-copy-" +
                                                                                Guid
                                                                                    .NewGuid( )
                                                                                    .ToString( "N" ) ) );

        try
        {
            var path = Path.Combine( sharedMemory.FullName, "Copy.wayscriber" );
            var copied = new SessionOperations( ).SaveAs( store, state, path );
            Assert.True( copied.Success );
            var asset = Path.Combine( sharedMemory.FullName, "Copy.assets", id.Sha256Hex );
            Assert.NotEqual( FileIdentity( original ), FileIdentity( asset ) );
            Assert.Equal( File.ReadAllBytes( original ), File.ReadAllBytes( asset ) );
            Assert.True( new SessionStore( path ).Load( )
                .Success );
        }
        finally
        {
            sharedMemory.Delete( recursive: true );
        }
    }

    private static string FileIdentity( string path )
    {
        var start = new ProcessStartInfo( "stat" ) { RedirectStandardOutput = true, UseShellExecute = false };
        start.ArgumentList.Add( "-c" );
        start.ArgumentList.Add( "%d:%i" );
        start.ArgumentList.Add( "--" );
        start.ArgumentList.Add( path );
        using var process = Process.Start( start )!;
        if ( !process.WaitForExit( 5000 ) )
        {
            process.Kill( entireProcessTree: true );
            process.WaitForExit( );
            Assert.Fail( "stat did not finish." );
        }

        Assert.Equal( 0, process.ExitCode );

        return process
            .StandardOutput.ReadToEnd( )
            .Trim( );
    }

    public void Dispose( ) => Directory.Delete( _root, recursive: true );
}
