using System.Collections.Immutable;
using System.Security.Cryptography;
using SharpMarker.Config.Storage;
using SharpMarker.Domain;
using SharpMarker.Services.Persistence;

namespace SharpMarker.Services.Tests;

public sealed partial class AssetDescriptorLifetimeTests
{
    [Fact]
    [Trait( "Category", "Linux" )]
    public void StoresShareDescriptorsForTheSameVerifiedAssets( )
    {
        var (session, bytes) = Images( 50 );
        var path = Path.Combine( _root, "Shared.wayscriber" );
        using var store = new SessionStore( path );
        using var saved = store.Save( session, 0, bytes ).Value!;

        using var secondStore = new SessionStore( path );
        using var loaded = secondStore.Load( ).Value!;

        Assert.Equal( 50, AssetDescriptors( ) );
        GC.KeepAlive( saved );
        GC.KeepAlive( loaded );
        GC.KeepAlive( store );
        GC.KeepAlive( secondStore );
    }

    [Fact]
    [Trait( "Category", "Linux" )]
    public void CopyRetryRecoversItsIdentityAfterRestart( )
    {
        var (session, bytes) = Images( 1 );
        using var source = new SessionStore( Path.Combine( _root, "Source.wayscriber" ) );
        using var state = source.Save( session, 0, bytes ).Value!;

        var destination = Path.Combine( _root, "Destination.wayscriber" );
        var durable = FileOperations.Durable;
        var interrupted = durable with
        {
            Move = ( from, to, replace ) =>
            {
                if ( to == destination )
                {
                    throw new IOException( "interrupted before root publication" );
                }

                durable.Move( from, to, replace );
            },
            Delete = _ => throw new IOException( "process was killed" )
        };

        Assert.False( new SessionOperations( interrupted ).SaveAs( source, state, destination )
            .Success );

        using var reopened = new SessionStore( source.Path );
        using var reopenedState = reopened.Load( ).Value!;

        var retry = new SessionOperations( ).SaveAs( reopened, reopenedState, destination );
        Assert.True( retry.Success );
        retry.Active!.Value.Dispose( );
        Assert.False( File.Exists( destination + ".copy" ) );
    }

    [Fact]
    [Trait( "Category", "Linux" )]
    public void LastSnapshotReleaseClosesUnlinkedDescriptorsWithoutGarbageCollection( )
    {
        var (session, bytes) = Images( 50 );
        var path = Path.Combine( _root, "Retired.wayscriber" );
        using var store = new SessionStore( path );
        using var saved = store.Save( session, 0, bytes ).Value!;

        var snapshot = store.ProtectSnapshot( saved );
        saved.Dispose( );
        store.Dispose( );
        foreach ( var asset in Directory
                     .GetFiles( Path.Combine( _root, "Retired.assets" ) )
                     .Where( file => Path.GetFileName( file )
                                         .Length ==
                                     64 ) )
        {
            File.Delete( asset );
        }

        Assert.Equal( 50, AssetDescriptors( ) );
        snapshot.Dispose( );
        Assert.Equal( 0, AssetDescriptors( ) );
    }

    [Fact]
    [Trait( "Category", "Linux" )]
    public void OversizedSessionsAreRefusedBeforeOpeningAnyAssetDescriptors( )
    {
        var (session, bytes) = Images( 2000 );
        using var store = new SessionStore( Path.Combine( _root, "Many.wayscriber" ) );
        Assert.Equal( SaveError.AssetLimit, store.Save( session, 0, bytes )
            .Error );

        Assert.Equal( 0, AssetDescriptors( ) );
    }

    [Fact]
    [Trait( "Category", "Linux" )]
    public void FailedCopyCleanupReleasesAdmissionForADifferentSource( )
    {
        var (session, bytes) = Images( 1 );
        using var source = new SessionStore( Path.Combine( _root, "Source.wayscriber" ) );
        using var state = source.Save( session, 0, bytes ).Value!;

        var destination = Path.Combine( _root, "Retry.wayscriber" );
        var durable = FileOperations.Durable;
        var fail = durable with
        {
            Move = ( from, to, replace ) =>
            {
                if ( to == destination )
                {
                    throw new IOException( "publication failed" );
                }

                durable.Move( from, to, replace );
            }
        };

        Assert.False( new SessionOperations( fail ).SaveAs( source, state, destination )
            .Success );

        Assert.False( File.Exists( destination + ".copy" ) );
        using var other = new SessionStore( Path.Combine( _root, "Other.wayscriber" ) );
        using var otherState = other.Save( Session.Create( ), 0 ).Value!;

        var copied = new SessionOperations( ).SaveAs( other, otherState, destination );
        Assert.True( copied.Success );
        copied.Active!.Value.Dispose( );
    }

    [Fact]
    [Trait( "Category", "Linux" )]
    public void SwitchDisposesItsIntermediateSaveWithoutGarbageCollection( )
    {
        var (session, bytes) = Images( 5 );
        using var source = new SessionStore( Path.Combine( _root, "Source.wayscriber" ) );
        using var state = source.Save( session, 0, bytes ).Value!;

        var created = new SessionOperations( ).Create( Path.Combine( _root, "Other.wayscriber" ) );
        created.Active!.Value.Dispose( );
        var switched = new SessionOperations( ).Switch( source, state, created.Active.Path );
        Assert.True( switched.Success );
        switched.Active!.Value.Dispose( );
        state.Dispose( );
        source.Dispose( );
        Assert.Equal( 0, AssetDescriptors( ) );
    }

    [Fact]
    [Trait( "Category", "Linux" )]
    public void LoadDoesNotKeepAssetsOnlyReferencedByAnUnusedBackup( )
    {
        var (session, bytes) = Images( 5 );
        var path = Path.Combine( _root, "Backup.wayscriber" );
        using ( var writer = new SessionStore( path ) )
        {
            using var first = writer.Save( session, 0, bytes ).Value!;

            using var second = writer
                .Save( first.Session with { Document = first.Session.Document with { Scenes = [first.Session.Document.Scenes[0] with { Shapes = [] }] } },
                    first.Revision ).Value!;
        }

        using var store = new SessionStore( path );
        using var loaded = store.Load( ).Value!;

        Assert.Empty( loaded.Session.Document.Scenes[0].Shapes );
        Assert.Equal( 0, AssetDescriptors( ) );
    }

    [Theory]
    [InlineData( "rename" )]
    [InlineData( "save" )]
    [Trait( "Category", "Linux" )]
    public void FailedBackupReadDoesNotLeakPrimaryDescriptors( string operation )
    {
        var (session, bytes) = Images( 5 );
        var path = Path.Combine( _root, "Source.wayscriber" );
        using var source = new SessionStore( path );
        using var state = source.Save( session, 0, bytes ).Value!;

        Directory.CreateDirectory( path + ".bak" );
        if ( operation == "save" )
        {
            Assert.False( source.Save( state.Session, state.Revision )
                .Success );
        }
        else
        {
            Assert.False( new SessionOperations( ).Rename( source, state, Path.Combine( _root, "Renamed.wayscriber" ) )
                .Success );
        }

        state.Dispose( );
        source.Dispose( );
        Assert.Equal( 0, AssetDescriptors( ) );
    }

    [Fact]
    [Trait( "Category", "Linux" )]
    public void FailedCreateDoesNotReserveTheNameForItsNextAttempt( )
    {
        var path = Path.Combine( _root, "Created.wayscriber" );
        var durable = FileOperations.Durable;
        var files = durable with
        {
            Move = ( from, to, replace ) =>
            {
                if ( to == path )
                {
                    throw new IOException( "root publication refused" );
                }

                durable.Move( from, to, replace );
            }
        };

        Assert.False( new SessionOperations( files ).Create( path )
            .Success );

        Assert.False( File.Exists( path + ".copy" ) );
        var retry = new SessionOperations( ).Create( path );
        Assert.True( retry.Success );
        retry.Active!.Value.Dispose( );
    }

    [Fact]
    [Trait( "Category", "Linux" )]
    public void CreateAdoptsARootPublishedBeforeItsDirectoryFlushFailed( )
    {
        var (session, bytes) = Images( 3 );
        var path = Path.Combine( _root, "Created.wayscriber" );

        var created = new SessionOperations( FlushFailsAfterPublishing( path ) ).Create( path, initial: session, newAssets: bytes );

        Assert.Equal( SessionOperationError.SavedNotFlushed, created.Error );
        Assert.Equal( SaveError.Io, created.SaveError );
        Assert.NotNull( created.Active );
        Assert.Equal( path, created.Active.Path );
        Assert.Equal( 1, created.Active.Value.Revision );
        Assert.Equal( bytes.Keys.ToHashSet( ), created.Active.Value.RetainedAssets.Keys.ToHashSet( ) );

        // The adopted session owns the only asset descriptors; nothing is left for a finalizer.
        Assert.Equal( 3, AssetDescriptors( ) );

        // Retrying saves the adopted session in place instead of colliding with its own published root.
        using ( var store = new SessionStore( path ) )
        {
            var retry = new SessionOperations( ).SaveOrConflict( store, created.Active.Value );
            Assert.True( retry.Success, retry.Error + " " + retry.SaveError );
            Assert.False( retry.ConflictCopy );
            Assert.Equal( path, retry.Active!.Path );
            Assert.Equal( 2, retry.Active.Value.Revision );
            retry.Active.Value.Dispose( );
        }

        created.Active.Value.Dispose( );
        Assert.Equal( 0, AssetDescriptors( ) );
    }

    [Fact]
    [Trait( "Category", "Linux" )]
    public void CreateThatFailsBeforePublicationReleasesItsAssetsImmediately( )
    {
        var (session, bytes) = Images( 3 );
        var path = Path.Combine( _root, "Refused.wayscriber" );
        var durable = FileOperations.Durable;
        var files = durable with
        {
            Move = ( from, to, replace ) =>
            {
                if ( to == path )
                {
                    throw new IOException( "root publication refused" );
                }

                durable.Move( from, to, replace );
            }
        };

        var created = new SessionOperations( files ).Create( path, initial: session, newAssets: bytes );

        Assert.Null( created.Active );
        Assert.Equal( SessionOperationError.SaveFailed, created.Error );
        Assert.Equal( 0, AssetDescriptors( ) );
    }

    [Fact]
    [Trait( "Category", "Linux" )]
    public void CreateReportsAnAdmissionRecordThatCouldNotBeRemoved( )
    {
        var path = Path.Combine( _root, "Journal.wayscriber" );
        var durable = FileOperations.Durable;
        var files = durable with
        {
            Delete = target =>
            {
                if ( target == path + ".copy" )
                {
                    throw new IOException( "journal removal refused" );
                }

                durable.Delete( target );
            }
        };

        var created = new SessionOperations( files ).Create( path );

        Assert.True( created.Success );
        Assert.True( created.CleanupPending );
        Assert.True( File.Exists( path + ".copy" ) );
        created.Active!.Value.Dispose( );
    }

    private static FileOperations FlushFailsAfterPublishing( string root )
    {
        var durable = FileOperations.Durable;
        var published = false;

        return durable with
        {
            Move = ( from, to, replace ) =>
            {
                durable.Move( from, to, replace );
                if ( to == root )
                {
                    published = true;
                }
            },
            FlushDirectory = directory =>
            {
                if ( published )
                {
                    throw new IOException( "EIO on directory fsync after the root rename" );
                }

                durable.FlushDirectory( directory );
            }
        };
    }

    [Fact]
    [Trait( "Category", "Linux" )]
    public void CacheChurnStaysBoundedAndEverySavedImageReopens( )
    {
        var (initial, initialBytes) = Images( SessionStore.MaximumRetainedAssets );
        using var store = new SessionStore( Path.Combine( _root, "Full.wayscriber" ) );
        var admitted = store.Save( initial, 0, initialBytes );
        Assert.True( admitted.Success, $"Save {store.Path}: {admitted.Error}; HResult={admitted.Failure?.Exception.HResult}; {admitted.Failure?.Exception}" );
        using var first = admitted.Value!;
        var (replacement, replacementBytes) = Images( SessionStore.MaximumRetainedAssets + 1 );
        var shapes = initial
            .Document.Scenes[0]
            .Shapes.RemoveAt( initial.Document.Scenes[0].Shapes.Length - 1 )
            .Add( replacement
                .Document.Scenes[0]
                .Shapes[^1] );

        var ids = shapes
            .Cast<ImageShape>( )
            .Select( shape => shape.Asset )
            .ToHashSet( );

        var next = initial with
        {
            Document = initial.Document with
            {
                Scenes = [initial.Document.Scenes[0] with { Shapes = shapes }],
                Assets = replacement
                    .Document.Assets.Where( pair => ids.Contains( pair.Key ) )
                    .ToImmutableDictionary( )
            }
        };

        // The existing cache has 256 entries; preparing the new file evicts one already gathered for this save.
        first.Dispose( );
        var saved = store.Save( next, 1, replacementBytes
            .Where( pair => !initialBytes.ContainsKey( pair.Key ) )
            .ToDictionary( ) );

        Assert.True( saved.Success, $"Save {store.Path}: {saved.Error}; HResult={saved.Failure?.Exception.HResult}; {saved.Failure?.Exception}" );
        using var second = saved.Value!;
        Assert.Equal( 256, second.RetainedAssets.Count );
        second.Dispose( );
        Assert.InRange( AssetDescriptors( ), 0, SessionStore.MaximumRetainedAssets );
        using var reopened = new SessionStore( store.Path );
        var read = reopened.Load( );
        Assert.True( read.Success, $"Load {reopened.Path}: {read.Error}; HResult={read.Failure?.Exception.HResult}; {read.Failure?.Exception}" );
        using var loaded = read.Value!;

        Assert.Equal( 2, loaded.Revision );
        Assert.Equal( ids, loaded.RetainedAssets.Keys.ToHashSet( ) );
    }
}
