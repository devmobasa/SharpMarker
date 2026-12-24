using SharpMarker.App;
using SharpMarker.Config.Storage;
using SharpMarker.Domain;
using SharpMarker.Platform.Wayland;
using SharpMarker.Services.Persistence;
using SharpMarker.TestSupport;

namespace SharpMarker.App.Tests;

public sealed partial class SessionPersistenceTests
{
    [Fact]
    public void NewlyImportedPixelsSurviveTheFirstSaveAndRestart( )
    {
        using var directory = new TestDirectory( );
        using var queue = new OwnerCompletionQueue<OwnerResult>( result => result.Dispose( ) );
        using var owner = new SessionPersistence( directory.Path, TimeProvider.System, result => queue.Post( result ) );
        var initial = Session.Create( );
        owner.Start( initial );
        var png = ScenePngBuilder.Padded( 200, 1 );
        var id = new AssetId( Convert.ToHexStringLower( System.Security.Cryptography.SHA256.HashData( png ) ) );
        var imported = ImageSceneEdits.Import( initial, new( id, "image/png", 1, 1, png.Length ), "Image", SharpMarker.Domain.Kinds.KindCatalog.Create( ) )
            .Value;

        owner.InstallAsset( id, png );
        var available = owner.ReadAsset( id );
        Assert.True( available.HasValue, "Fresh image bytes must be readable before the first save" );
        Assert.Equal( png, available.Value.ToArray( ) );
        owner.Observe( imported );
        owner.Save( imported );
        owner.Wait( );
        queue.Drain( result =>
        {
            using ( result )
            {
                Assert.Null( owner.Accept( Assert.IsType<SaveCompleted>( result ) ) );
            }
        } );

        using var store = new SessionStore( directory.Path );
        using var restored = store.Load( ).Value;

        Assert.NotNull( restored );
        Assert.Equal( imported.Document.ActiveScene, restored.Session.Document.ActiveScene );
        Assert.Equal( png,
            File.ReadAllBytes( System.IO.Path.Combine( System.IO.Path.GetDirectoryName( directory.Path )!, restored.AssetsDir, id.Sha256Hex ) ) );

        Assert.False( owner.Dirty );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task ShutdownTimeoutWritesTheLatestRecoveryWithoutWaitingForTheHungPrimaryPath( bool slowRecovery )
    {
        using var directory = new TestDirectory( );
        using var entered = new ManualResetEventSlim( );
        using var release = new ManualResetEventSlim( );
        var files = FileOperations.Durable with
        {
            WriteNewFile = ( path, write ) =>
            {
                if ( path.StartsWith( directory.Path + ".tmp-", StringComparison.Ordinal ) )
                {
                    entered.Set( );
                    Assert.True( release.Wait( TimeSpan.FromSeconds( 10 ), TestContext.Current.CancellationToken ) );
                }

                FileOperations.Durable.WriteNewFile( path, write );
            }
        };

        var initial = Session.Create( );
        var png = ScenePngBuilder.Padded( 200, 1 );
        var asset = new AssetId( Convert.ToHexStringLower( System.Security.Cryptography.SHA256.HashData( png ) ) );
        initial = (initial with
        {
            Document = initial.Document with { Assets = initial.Document.Assets.Add( asset, new( asset, "image/png", 1, 1, png.Length ) ) }
        }).WithPages( [initial.Document.Scenes[0] with { Background = new ImageBackground( asset ) { Frame = new( 0, 0, 10, 10 ) } }] );

        using ( var bootstrap = new SessionStore( directory.Path ) )
        {
            using var saved = bootstrap.Save( initial, 0, new Dictionary<AssetId, byte[]> { [asset] = png } ).Value;

            Assert.NotNull( saved );
        }

        using var queue = new OwnerCompletionQueue<OwnerResult>( result => result.Dispose( ) );
        using var owner = new SessionPersistence( directory.Path, TimeProvider.System, result => queue.Post( result ) );
        Assert.True( owner.Restore( )
            .Success );

        owner.Start( initial );
        if ( slowRecovery )
        {
            var recoveryFiles = FileOperations.Durable with
            {
                WriteNewFile = ( path, write ) =>
                {
                    if ( path.Contains( ".recovery-", StringComparison.Ordinal ) && path.Contains( ".wayscriber.tmp-", StringComparison.Ordinal ) )
                    {
                        Thread.Sleep( 700 );
                    }

                    FileOperations.Durable.WriteNewFile( path, write );
                }
            };

            typeof( SessionPersistence ).GetField( "_operations", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic )!
                .SetValue( owner, new SessionOperations( recoveryFiles ) );
        }

        var blocked = Task.Run( ( ) =>
        {
            using var store = new SessionStore( directory.Path, files );
            using var published = store.Save( initial, 1 ).Value;
        }, TestContext.Current.CancellationToken );

        Assert.True( entered.Wait( TimeSpan.FromSeconds( 5 ), TestContext.Current.CancellationToken ) );
        var older = initial with { Info = initial.Info with { Name = "Older" } };
        owner.Observe( older );
        owner.Save( older );
        var latest = older with { Info = older.Info with { Name = "Newest unsaved edit" } };
        owner.Observe( latest );
        try
        {
            var started = System.Diagnostics.Stopwatch.GetTimestamp( );
            var recovery = owner.Finish( latest, ( ) => queue.Drain( result =>
            {
                using ( result )
                {
                    owner.Accept( Assert.IsType<SaveCompleted>( result ) );
                }
            } ), TimeSpan.FromSeconds( 2 ) );

            Assert.True( System.Diagnostics.Stopwatch.GetElapsedTime( started ) < TimeSpan.FromSeconds( 2 ),
                "Primary and recovery waits must share the caller's total deadline" );

            Assert.NotNull( recovery );
            using var reader = new SessionStore( recovery );
            using var restored = reader.Load( ).Value;

            Assert.Equal( "Newest unsaved edit", restored!.Session.Info.Name );
            Assert.NotEqual( initial.Info.Id, restored.Session.Info.Id );
            Assert.Equal( png,
                File.ReadAllBytes( System.IO.Path.Combine( System.IO.Path.GetDirectoryName( recovery )!, restored.AssetsDir, asset.Sha256Hex ) ) );

            Assert.Equal( directory.Path, owner.ActivePath );
        }
        finally
        {
            release.Set( );
            await blocked;
            owner.Wait( );
        }
    }

    [Fact]
    public void ExplicitSaveQueuedBehindAFailureStillRunsWhenAutosaveIsOff( )
    {
        using var directory = new TestDirectory( );
        using var queue = new OwnerCompletionQueue<OwnerResult>( result => result.Dispose( ) );
        using var owner = new SessionPersistence( directory.Path, TimeProvider.System, result => queue.Post( result ) );
        var initial = Session.Create( );
        owner.Start( initial );
        var first = initial with { Info = initial.Info with { Name = "First" } };
        Directory.CreateDirectory( directory.Path );
        owner.Observe( first );
        owner.Save( first );
        owner.Wait( );
        var latest = first with { Info = first.Info with { Name = "Latest" } };
        owner.Observe( latest );
        owner.Save( latest, force: true );
        Directory.Delete( directory.Path );
        var failures = 0;
        var successes = 0;

        void Accept( OwnerResult result )
        {
            using ( result )
            {
                var completed = Assert.IsType<SaveCompleted>( result );
                var notice = owner.Accept( completed );
                if ( notice is not null )
                {
                    failures++;
                }
                else
                {
                    successes++;
                }
            }
        }

        queue.Drain( Accept );
        owner.Wait( );
        queue.Drain( Accept );
        Assert.Equal( 1, failures );
        Assert.Equal( 1, successes );
        using var reader = new SessionStore( directory.Path );
        using var restored = reader.Load( ).Value;

        Assert.NotNull( restored );
        Assert.Equal( "Latest", restored.Session.Info.Name );
        Assert.False( owner.Dirty );
    }

    [Fact]
    public void ExplicitSaveDuringAutosaveWritesTheLatestSnapshotWithoutAnotherRequest( )
    {
        using var directory = new TestDirectory( );
        using var queue = new OwnerCompletionQueue<OwnerResult>( result => result.Dispose( ) );
        using var owner = new SessionPersistence( directory.Path, TimeProvider.System, result => queue.Post( result ) );
        var initial = Session.Create( );
        owner.Start( initial );
        var first = initial with { Info = initial.Info with { Name = "First" } };
        owner.Observe( first );
        owner.Save( first );
        owner.Wait( ); // Completion publication is still pending on the owner thread.
        var latest = initial with { Info = initial.Info with { Name = "Latest" } };
        owner.Observe( latest );
        owner.Save( latest, force: true );
        queue.Drain( result =>
        {
            using ( result )
            {
                owner.Accept( Assert.IsType<SaveCompleted>( result ) );
            }
        } );

        owner.Wait( );
        queue.Drain( result =>
        {
            using ( result )
            {
                owner.Accept( Assert.IsType<SaveCompleted>( result ) );
            }
        } );

        using var reader = new SessionStore( directory.Path );
        using var restored = reader.Load( ).Value;

        Assert.Equal( "Latest", restored!.Session.Info.Name );
        Assert.False( owner.Dirty );
    }

    [Fact]
    public void IdleMaximumZeroAndGestureRulesUseTheModelClock( )
    {
        using var directory = new TestDirectory( );
        var time = new ManualTimeProvider( timestamp: 0, frequency: 1, utcNow: ClockOrigin );
        using var queue = new OwnerCompletionQueue<OwnerResult>( result => result.Dispose( ) );
        using var owner = new SessionPersistence( directory.Path, time, result => queue.Post( result ) );
        var session = Session.Create( );
        owner.Settings = new( ) { AutosaveSeconds = 10 };
        owner.Start( session );
        Assert.False( owner.Due( false ) );
        owner.Observe( session with { Info = session.Info with { Name = "Edited" } } );
        time.Advance( TimeSpan.FromSeconds( 4 ) );
        Assert.False( owner.Due( false ) );
        time.Advance( TimeSpan.FromSeconds( 1 ) );
        Assert.True( owner.Due( false ) );
        Assert.False( owner.Due( true ) );
        owner.Settings = new( ) { AutosaveSeconds = 0 };
        Assert.False( owner.Due( false ) );
        Assert.False( File.Exists( directory.Path ) );
    }

    [Fact]
    public void CompletingAnOlderSaveKeepsNewEditsDirtyAndTheNextSaveRestoresThem( )
    {
        using var directory = new TestDirectory( );
        using var queue = new OwnerCompletionQueue<OwnerResult>( result => result.Dispose( ) );
        using var owner = new SessionPersistence( directory.Path, TimeProvider.System, result => queue.Post( result ) );
        var session = Session.Create( );
        owner.Start( session );
        var first = session with { Info = session.Info with { Name = "First" } };
        var latest = first with { Info = session.Info with { Name = "Latest" } };
        owner.Observe( first );
        owner.Save( first );
        owner.Observe( latest );
        owner.Save( latest ); // One flight; the next version remains dirty.
        owner.Wait( );
        queue.Drain( result =>
        {
            using ( result )
            {
                Assert.Null( owner.Accept( Assert.IsType<SaveCompleted>( result ) ) );
            }
        } );

        Assert.True( owner.Dirty );
        owner.Save( latest );
        owner.Wait( );
        queue.Drain( result =>
        {
            using ( result )
            {
                Assert.Null( owner.Accept( Assert.IsType<SaveCompleted>( result ) ) );
            }
        } );

        Assert.False( owner.Dirty );
        using var reader = new SessionStore( directory.Path );
        var restored = reader.Load( );
        using var stored = restored.Value;
        Assert.True( restored.Success );
        Assert.Equal( "Latest", stored!.Session.Info.Name );
    }

    [Fact]
    public void ContinualEditsReachTheMaximumAndAnUnwritableSaveRemainsDirty( )
    {
        using var directory = new TestDirectory( );
        var time = new ManualTimeProvider( timestamp: 0, frequency: 1, utcNow: ClockOrigin );
        using var queue = new OwnerCompletionQueue<OwnerResult>( result => result.Dispose( ) );
        using var owner = new SessionPersistence( directory.Path, time, result => queue.Post( result ) );
        var session = Session.Create( );
        owner.Start( session );
        for ( var edit = 0; edit < 4; edit++ )
        {
            session = session with { Info = session.Info with { Name = "Edit " + edit } };
            owner.Observe( session );
            time.Advance( TimeSpan.FromSeconds( 3 ) );
        }

        owner.Settings = new( ) { AutosaveSeconds = 10 };
        Assert.True( owner.Due( false ) );
        Directory.CreateDirectory( directory.Path );
        owner.Save( session );
        owner.Wait( );
        queue.Drain( result =>
        {
            using ( result )
            {
                Assert.StartsWith( "Session save failed:", owner.Accept( Assert.IsType<SaveCompleted>( result ) )?.Format( UiText.English ) );
            }
        } );

        Assert.True( owner.Dirty );
        Assert.False( owner.Saving );
    }
}
