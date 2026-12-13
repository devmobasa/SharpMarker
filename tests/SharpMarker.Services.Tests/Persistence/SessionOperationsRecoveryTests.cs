using System.Diagnostics;
using SharpMarker.Config.Storage;
using SharpMarker.Domain;
using SharpMarker.Services.Persistence;

namespace SharpMarker.Services.Tests;

public sealed class SessionOperationsRecoveryTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory( "sharp-review-" ).FullName;

    private string PathFor( string name ) => Path.Combine( _root, name + ".wayscriber" );

    private static Session Renamed( Session session, string scene ) => session with
    {
        Document = session.Document with { Scenes = [session.Document.Scenes[0] with { Name = scene }] }
    };

    [Fact]
    public void DuplicatedPageRoundTripsWithoutSplittingASurrogate( )
    {
        var prefix = new string( 'a', 58 );
        var session = Session.Create( );
        var page = session.Document.ActiveScene;
        var named = DocumentEdits.Rename( session, page, $"{prefix}😀" );

        var copy = DocumentEdits.Duplicate( named.Value, page );

        Assert.Equal( $"{prefix} copy", copy.Value.Document.Active.Name );

        using var store = new SessionStore( PathFor( "Drawing" ) );
        using var saved = store.Save( copy.Value, 0 ).Value;
        using var loaded = store.Load( ).Value;

        Assert.Equal( $"{prefix} copy", loaded!.Session.Document.Active.Name );
    }

    [Fact]
    public void RecoveryAndConflictKeepWholeCharactersInTheirStems( )
    {
        var recoveryStem = new string( 'r', 19 );
        var conflictStem = new string( 'c', 30 );
        var original = PathFor( $"{conflictStem}😀" );
        using var store = new SessionStore( original );
        using var first = store.Save( Session.Create( ), 0 ).Value!;
        using var second = store.Save( first.Session, first.Revision ).Value;

        var recovery = SessionClearing.RecoveryPath( PathFor( $"{recoveryStem}😀" ) );
        var result = new SessionOperations( ).SaveOrConflict( store, first );
        using var conflict = result.Active?.Value;

        Assert.StartsWith( $"{recoveryStem}.recovery-", Path.GetFileName( recovery ), StringComparison.Ordinal );
        Assert.True( result.ConflictCopy );
        Assert.StartsWith( $"{conflictStem} (conflict ", Path.GetFileName( result.Active!.Path ), StringComparison.Ordinal );
        Assert.True( File.Exists( result.Active.Path ) );
    }

    // the next save then forks a spurious conflict copy and moves the active path.
    [Fact]
    [Trait( "Category", "MacKnownFailure" )]
    public void FlushFailureReportsPublishedRevisionAndRetryStaysAtSamePath( )
    {
        var path = PathFor( "Flush" );
        var store = new SessionStore( path );
        var state = store.Save( Session.Create( ), 0 ).Value!;

        var durable = FileOperations.Durable;
        var published = false;
        var files = durable with
        {
            Move = ( s, d, r ) =>
            {
                durable.Move( s, d, r );
                if ( d == path )
                {
                    published = true;
                }
            },
            FlushDirectory = d =>
            {
                if ( published )
                {
                    throw new IOException( "EIO on dir fsync" );
                }

                durable.FlushDirectory( d );
            }
        };

        var edited = state with { Session = Renamed( state.Session, "Edited" ) };
        var failed = new SessionOperations( files ).SaveOrConflict( new SessionStore( path, files ), edited );
        Assert.Equal( SessionOperationError.SavedNotFlushed, failed.Error );
        Assert.NotNull( failed.Active );
        Assert.Equal( 2, failed.Active.Value.Revision );
        Assert.Equal( 2, store.Load( )
            .Value!.Revision );

        var retry = new SessionOperations( ).SaveOrConflict( new SessionStore( path ), failed.Active!.Value );
        Assert.True( retry.Success );
        Assert.False( retry.ConflictCopy );
        Assert.Equal( path, retry.Active!.Path );
    }

    // stale writer holding (id, rev 1) overwrites without conflict.
    [Fact]
    public void RenameRoundTripKeepsMonotonicRevisionAndRefusesStaleWriter( )
    {
        var pathA = PathFor( "A" );
        var ops = new SessionOperations( );
        var created = ops.Create( pathA );
        Assert.True( created.Success );
        var p2State = new SessionStore( pathA ).Load( )
            .Value!; // other process, rev 1

        var p1 = ops.SaveOrConflict( new SessionStore( pathA ), created.Active!.Value with { Session = Renamed( created.Active.Value.Session, "P1 work" ) } );
        Assert.Equal( 2, p1.Active!.Value.Revision );
        var toB = ops.Rename( new SessionStore( pathA ), p1.Active.Value, PathFor( "B" ) );
        Assert.True( toB.Success );
        var back = ops.Rename( new SessionStore( PathFor( "B" ) ), toB.Active!.Value, pathA );
        Assert.True( back.Success );
        Assert.Equal( 4, back.Active!.Value.Revision );
        var stale = new SessionStore( pathA ).Save( Renamed( p2State.Session, "P2 stale" ), p2State.Revision );
        Assert.Equal( SaveError.Conflict, stale.Error );
        Assert.Equal( "P1 work", new SessionStore( pathA ).Load( )
            .Value!.Session.Document.Scenes[0].Name );
    }

    public void Dispose( ) => Directory.Delete( _root, recursive: true );

    [Fact]
    public void DeletedSourceCanBeRescuedToConflictCopyAndSaveAs( )
    {
        var path = PathFor( "Gone" );
        var store = new SessionStore( path );
        var state = store.Save( Session.Create( ), 0 ).Value!;

        File.Delete( path );
        var ops = new SessionOperations( );
        var saved = ops.SaveOrConflict( store, state );
        Assert.True( saved.Success );
        Assert.True( saved.ConflictCopy );
        var saveAs = ops.SaveAs( store, state, PathFor( "Elsewhere" ) );
        Assert.True( saveAs.Success );
    }

    [Fact]
    public void CorruptSourceCanBeRescuedFromMemory( )
    {
        var path = PathFor( "Corrupt" );
        var store = new SessionStore( path );
        var state = store.Save( Session.Create( ), 0 ).Value!;

        File.WriteAllText( path, "garbage" );
        var ops = new SessionOperations( );
        Assert.True( ops.SaveOrConflict( store, state )
            .Success );

        Assert.True( ops.SaveAs( store, state, PathFor( "Rescue" ) )
            .Success );
    }

    [Fact]
    public void CleanupByAnotherStoreDoesNotPreventRescue( )
    {
        var (session, id, bytes) = SessionStoreTests.ImageSession( );
        var path = PathFor( "Shared" );
        var a = new SessionStore( path );
        var stateA = a.Save( session, 0, new Dictionary<AssetId, byte[]> { [id] = bytes } ).Value!;

        var b = new SessionStore( path );
        var cleared = session with
        {
            Document = session.Document with
            {
                Scenes = session.Document.Scenes.SetItem( 0, session.Document.Scenes[0] with { Background = new InheritBackground( ) } ),
                Assets = System.Collections.Immutable.ImmutableDictionary<AssetId, AssetInfo>.Empty
            }
        };

        Assert.True( b.Save( cleared, 1 )
            .Success );

        Assert.True( b.Save( cleared, 2 )
            .Success );

        Assert.False( File.Exists( Path.Combine( _root, "Shared.assets", id.Sha256Hex ) ) );
        var ops = new SessionOperations( );
        var conflict = ops.SaveOrConflict( a, stateA );
        Assert.True( conflict.Success );
        Assert.True( conflict.ConflictCopy );
        Assert.True( ops.SaveAs( a, stateA, PathFor( "Rescue" ) )
            .Success );
    }

    // and is never collected.
    [Fact]
    public void CrashLeftAssetTemporaryIsCollectedAndRenameFinishes( )
    {
        var (session, id, bytes) = SessionStoreTests.ImageSession( );
        var path = PathFor( "Tmp" );
        var store = new SessionStore( path );
        var state = store.Save( session, 0, new Dictionary<AssetId, byte[]> { [id] = bytes } ).Value!;

        File.WriteAllText( Path.Combine( _root, "Tmp.assets", id.Sha256Hex + ".tmp-0123" ), "partial" );
        state = store.Save( state.Session, state.Revision ).Value!;

        Assert.False( File.Exists( Path.Combine( _root, "Tmp.assets", id.Sha256Hex + ".tmp-0123" ) ) );
        var renamed = new SessionOperations( ).Rename( store, state, PathFor( "Tmp2" ) );
        Assert.True( renamed.Success );
        Assert.False( renamed.CleanupPending );
    }

    [Fact]
    [Trait( "Category", "MacKnownFailure" )]
    public void InterruptedCopyCanRetryOwnedOrphanFolder( )
    {
        var (session, id, bytes) = SessionStoreTests.ImageSession( );
        var store = new SessionStore( PathFor( "Src" ) );
        var state = store.Save( session, 0, new Dictionary<AssetId, byte[]> { [id] = bytes } ).Value!;

        var destination = PathFor( "Dest" );
        var destinationId = Guid.CreateVersion7( );
        var durable = FileOperations.Durable;
        var crash = durable with
        {
            Move = ( s, d, r ) =>
            {
                if ( d == destination )
                {
                    throw new IOException( "power cut" );
                }

                durable.Move( s, d, r );
            },
            Delete = _ => throw new IOException( "process gone" )
        };

        Assert.False( new SessionOperations( crash ).SaveAs( store, state, destination, destinationId: destinationId )
            .Success );

        Assert.True( Directory.Exists( Path.Combine( _root, "Dest.assets" ) ) );
        var retry = new SessionOperations( ).SaveAs( store, state, destination, destinationId: destinationId );
        Assert.True( retry.Success );
    }
}
