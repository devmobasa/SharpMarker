using SharpMarker.App;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.Platform.Wayland;
using SharpMarker.Services.Persistence;
using SharpMarker.TestSupport;

namespace SharpMarker.App.Tests;

public sealed partial class SessionPersistenceTests
{
    private static readonly TimeSpan CheckGuard = TimeSpan.FromSeconds( 10 );

    [Fact]
    public void PendingImagesAreNotLookedUpOnTheOwnerAsALongSessionChanges( )
    {
        using var directory = new TestDirectory( );
        using var queue = new OwnerCompletionQueue<OwnerResult>( result => result.Dispose( ) );
        using var owner = new SessionPersistence( directory.Path, TimeProvider.System, result => queue.Post( result ) ) { Settings = new( ) { Save = false } };
        var kinds = KindCatalog.Create( );
        var session = LargeSessions.Build( kinds, pages: 4, shapes: 1_000, steps: 50, images: true );
        var edits = new List<Session>( );
        for ( var index = 0; index < 50; index++ )
        {
            session = LargeSessions.Commit( session, session.Document.Scenes[0].Id, LargeSessions.Stroke( 5_000 + index ), kinds );
            edits.Add( session );
        }

        owner.Start( edits[0] );
        owner.InstallAsset( LargeSessions.Asset( 0 ).Id, ScenePngBuilder.Padded( 200, 1 ) );
        owner.Observe( edits[1] );

        var before = GC.GetAllocatedBytesForCurrentThread( );
        foreach ( var edit in edits.Skip( 2 ) )
        {
            owner.Observe( edit );
        }

        var allocated = GC.GetAllocatedBytesForCurrentThread( ) - before;
        Assert.True( allocated < 65_536, $"{allocated} bytes on the owner for 48 edits" );
    }

    [Fact]
    public void ASaveDropsThePendingImagesItsSessionNoLongerReachesUnlessInstalledAgain( )
    {
        using var directory = new TestDirectory( );
        using var queue = new OwnerCompletionQueue<OwnerResult>( result => result.Dispose( ) );
        using var owner = new SessionPersistence( directory.Path, TimeProvider.System, result => queue.Post( result ) );
        var (session, shown, shownBytes) = Imported( Session.Create( ), 1 );
        var (_, dropped, droppedBytes) = Imported( Session.Create( ), 2 );
        var (_, again, againBytes) = Imported( Session.Create( ), 3 );

        owner.Start( Session.Create( ) );
        owner.InstallAsset( shown, shownBytes );
        owner.InstallAsset( dropped, droppedBytes );
        owner.InstallAsset( again, againBytes );
        owner.Observe( session );
        owner.Save( session );
        owner.Wait( );
        owner.InstallAsset( again, againBytes );
        queue.Drain( result =>
        {
            using ( result )
            {
                Assert.Null( owner.Accept( Assert.IsType<SaveCompleted>( result ) ) );
            }
        } );

        Assert.Equal( [again], owner.PendingAssets.Keys );
    }

    [Fact]
    public void WithoutAutosaveAWorkerDropsPendingImagesTheSessionNoLongerReaches( )
    {
        using var directory = new TestDirectory( );
        using var queue = new OwnerCompletionQueue<OwnerResult>( result => result.Dispose( ) );
        var clock = new ManualTimeProvider( timestamp: 0, frequency: 1, utcNow: ClockOrigin );
        using var owner = new SessionPersistence( directory.Path, clock, result => queue.Post( result ) ) { Settings = new( ) { AutosaveSeconds = 0 } };
        var (session, shown, shownBytes) = Imported( Session.Create( ), 1 );
        var (_, dropped, droppedBytes) = Imported( Session.Create( ), 2 );

        owner.Start( Session.Create( ) );
        owner.InstallAsset( shown, shownBytes );
        owner.InstallAsset( dropped, droppedBytes );
        clock.Advance( TimeSpan.FromSeconds( 30 ) );
        owner.Observe( session );
        AcceptCheck( owner, queue );
        Assert.Equal( [shown], owner.PendingAssets.Keys );

        // A later check comes once the interval has passed, and drops what the edits since left behind.
        var page = session.Document.Scenes.Single( scene => scene.Background is ImageBackground );
        var cleared = session with
        {
            Document = session.Document with { Scenes = session.Document.Scenes.Replace( page, page with { Background = new InheritBackground( ) } ) }
        };

        clock.Advance( TimeSpan.FromSeconds( 30 ) );
        owner.Observe( cleared with { Histories = cleared.Histories.SetItem( page.Id, SceneHistory.Empty ) } );
        AcceptCheck( owner, queue );
        Assert.Empty( owner.PendingAssets );
    }

    [Fact]
    public void AnImageOnlyUndoReachesSurvivesASaveThatLeavesHistoryOut( )
    {
        using var directory = new TestDirectory( );
        using var queue = new OwnerCompletionQueue<OwnerResult>( result => result.Dispose( ) );
        using var owner = new SessionPersistence( directory.Path, TimeProvider.System, result => queue.Post( result ) )
        {
            Settings = new( ) { PersistHistory = false }
        };

        var kinds = KindCatalog.Create( );
        var (_, asset, png) = Imported( Session.Create( ), 1 );
        var start = Session.Create( );
        var page = start.Document.Scenes[0];
        var info = new AssetInfo( asset, "image/png", 1, 1, png.Length );
        var pasted = LargeSessions.Commit( start with { Document = start.Document with { Assets = start.Document.Assets.SetItem( asset, info ) } }, page.Id,
            LargeSessions.Image( asset ), kinds );

        var deleted = HistoryEdits.Commit( pasted, page.Id, page, "Delete", kinds ).Value;

        owner.Start( start );
        owner.InstallAsset( asset, png );
        owner.Observe( deleted );
        SaveAndAccept( owner, queue, deleted );
        Assert.Equal( png, owner.ReadAsset( asset )!.Value.ToArray( ) );

        var undone = HistoryEdits.Undo( deleted, page.Id, kinds ).Value;
        owner.Observe( undone );
        SaveAndAccept( owner, queue, undone );

        using var store = new SessionStore( directory.Path );
        using var restored = store.Load( ).Value;
        Assert.NotNull( restored );
        var written = System.IO.Path.Combine( System.IO.Path.GetDirectoryName( directory.Path )!, restored.AssetsDir, asset.Sha256Hex );
        Assert.Equal( png, File.ReadAllBytes( written ) );
    }

    [Fact]
    public void ACheckStartedBeforeASwitchOfSessionDropsNothingFromTheNextOne( )
    {
        using var first = new TestDirectory( );
        using var second = new TestDirectory( );
        using var queue = new OwnerCompletionQueue<OwnerResult>( result => result.Dispose( ) );
        var clock = new ManualTimeProvider( timestamp: 0, frequency: 1, utcNow: ClockOrigin );
        using var owner = new SessionPersistence( first.Path, clock, result => queue.Post( result ) ) { Settings = new( ) { AutosaveSeconds = 0 } };
        var (_, dropped, droppedBytes) = Imported( Session.Create( ), 2 );
        owner.Restore( load: false );
        owner.Start( Session.Create( ) );
        owner.InstallAsset( dropped, droppedBytes );
        clock.Advance( TimeSpan.FromSeconds( 30 ) );
        owner.Observe( Session.Create( ) );

        using var destination = new SessionStore( second.Path );
        using var stored = destination.Save( Session.Create( ), 0 ).Value!;
        using var reservations = new SessionReservations( owner.OwnedPath );
        Assert.True( reservations.Reserve( destination.Path ) );
        owner.PrepareAdoption( destination.Path, reservations.Take( destination.Path ) );
        owner.Adopt( new( destination.Path, stored ) );
        owner.InstallAsset( dropped, droppedBytes );
        AcceptCheck( owner, queue );
        Assert.Equal( [dropped], owner.PendingAssets.Keys );

        // The adopted session gets checks of its own, and they still drop what it does not reach.
        clock.Advance( TimeSpan.FromSeconds( 30 ) );
        owner.Observe( Session.Create( ) );
        AcceptCheck( owner, queue );
        Assert.Empty( owner.PendingAssets );
    }

    [Fact]
    public void WhileEverySaveFailsAWorkerStillDropsImagesTheSessionLeftBehind( )
    {
        var home = Directory.CreateTempSubdirectory( "sm-failing-saves-" );
        try
        {
            // A session folder that does not exist refuses every save, with autosave on.
            var path = System.IO.Path.Combine( home.FullName, "missing", "Drawing.wayscriber" );
            using var queue = new OwnerCompletionQueue<OwnerResult>( result => result.Dispose( ) );
            var clock = new ManualTimeProvider( timestamp: 0, frequency: 1, utcNow: ClockOrigin );
            using var owner = new SessionPersistence( path, clock, result => queue.Post( result ) );
            var (session, kept, keptPng) = Imported( Session.Create( ), 1 );
            owner.Start( session );
            owner.InstallAsset( kept, keptPng );
            for ( var index = 0; index < 20; index++ )
            {
                var (_, discarded, bytes) = Imported( Session.Create( ), index + 2 );
                var edited = session with { Info = session.Info with { Name = "Edit " + index } };
                owner.InstallAsset( discarded, bytes );
                clock.Advance( TimeSpan.FromSeconds( 30 ) );
                owner.Observe( edited );
                AcceptCheck( owner, queue );
                FailSave( owner, queue, edited );
            }

            Assert.Equal( [kept], owner.PendingAssets.Keys );
        }
        finally
        {
            home.Delete( true );
        }
    }

    [Fact]
    public void AnImageDiscardedJustBeforeEditingStopsGoesOnceTheIntervalPasses( )
    {
        using var directory = new TestDirectory( );
        using var queue = new OwnerCompletionQueue<OwnerResult>( result => result.Dispose( ) );
        var clock = new ManualTimeProvider( timestamp: 0, frequency: 1, utcNow: ClockOrigin );
        using var owner = new SessionPersistence( directory.Path, clock, result => queue.Post( result ) ) { Settings = new( ) { Save = false } };
        var (session, shown, png) = Imported( Session.Create( ), 1 );
        owner.Start( Session.Create( ) );
        owner.InstallAsset( shown, png );
        owner.Observe( session );

        clock.Advance( TimeSpan.FromSeconds( 5 ) );
        var page = session.Document.Scenes.Single( scene => scene.Background is ImageBackground );
        var discarded = session with
        {
            Document = session.Document with { Scenes = session.Document.Scenes.Replace( page, page with { Background = new InheritBackground( ) } ) }
        };

        owner.Observe( discarded );
        Assert.Equal( [shown], owner.PendingAssets.Keys );

        // Editing has stopped: the owner's next steps see the same session, and the interval passes.
        clock.Advance( TimeSpan.FromSeconds( 25 ) );
        owner.Observe( discarded );
        AcceptCheck( owner, queue );
        Assert.Empty( owner.PendingAssets );
    }

    [Fact]
    public void PendingImagesAskTheOwnerToWakeWhenTheirCheckFallsDue( )
    {
        using var directory = new TestDirectory( );
        using var queue = new OwnerCompletionQueue<OwnerResult>( result => result.Dispose( ) );
        var clock = new ManualTimeProvider( timestamp: 0, frequency: 1, utcNow: ClockOrigin );
        using var owner = new SessionPersistence( directory.Path, clock, result => queue.Post( result ) ) { Settings = new( ) { Save = false } };
        var (keeping, kept, keptPng) = Imported( Session.Create( ), 1 );
        var (_, dropped, droppedPng) = Imported( Session.Create( ), 2 );
        owner.Start( Session.Create( ) );
        Assert.Null( owner.PendingImagesDelay( keeping ) );

        owner.InstallAsset( kept, keptPng );
        owner.InstallAsset( dropped, droppedPng );
        owner.Observe( keeping );
        Assert.Equal( TimeSpan.FromSeconds( 30 ), owner.PendingImagesDelay( keeping ) );
        clock.Advance( TimeSpan.FromSeconds( 20 ) );
        Assert.Equal( TimeSpan.FromSeconds( 10 ), owner.PendingImagesDelay( keeping ) );
        clock.Advance( TimeSpan.FromSeconds( 10 ) );
        Assert.Equal( TimeSpan.Zero, owner.PendingImagesDelay( keeping ) );

        // The owner step of a hidden overlay starts the check; while it runs, and once it has covered this session, nothing more is due.
        owner.CheckPendingAssets( keeping );
        Assert.Null( owner.PendingImagesDelay( keeping ) );
        AcceptCheck( owner, queue );
        Assert.Equal( [kept], owner.PendingAssets.Keys );
        clock.Advance( TimeSpan.FromSeconds( 60 ) );
        Assert.Null( owner.PendingImagesDelay( keeping ) );
        Assert.Equal( TimeSpan.Zero, owner.PendingImagesDelay( keeping with { Info = keeping.Info with { Name = "Edited" } } ) );
    }

    private static void FailSave( SessionPersistence owner, OwnerCompletionQueue<OwnerResult> queue, Session session )
    {
        owner.Save( session );
        owner.Wait( );
        queue.Drain( result =>
        {
            using ( result )
            {
                var saved = Assert.IsType<SaveCompleted>( result );
                Assert.False( saved.Result.Success );
                owner.Accept( saved );
            }
        } );
    }

    private static void SaveAndAccept( SessionPersistence owner, OwnerCompletionQueue<OwnerResult> queue, Session session )
    {
        owner.Save( session );
        owner.Wait( );
        queue.Drain( result =>
        {
            using ( result )
            {
                Assert.Null( owner.Accept( Assert.IsType<SaveCompleted>( result ) ) );
            }
        } );
    }

    [Fact]
    public void AnInstalledImageKeepsTheArrayItFills( )
    {
        using var directory = new TestDirectory( );
        using var queue = new OwnerCompletionQueue<OwnerResult>( result => result.Dispose( ) );
        using var owner = new SessionPersistence( directory.Path, TimeProvider.System, result => queue.Post( result ) );
        var (_, whole, png) = Imported( Session.Create( ), 1 );
        var (_, part, other) = Imported( Session.Create( ), 2 );

        owner.InstallAsset( whole, png );
        owner.InstallAsset( part, new ReadOnlyMemory<byte>( [0, .. other] )[1..] );

        Assert.Same( png, owner.PendingAssets[whole] );
        Assert.Equal( other, owner.PendingAssets[part] );
    }

    private static (Session Session, AssetId Asset, byte[] Png) Imported( Session initial, int variant )
    {
        var png = ScenePngBuilder.Padded( 200, variant );
        var id = new AssetId( Convert.ToHexStringLower( System.Security.Cryptography.SHA256.HashData( png ) ) );
        var imported = ImageSceneEdits.Import( initial, new( id, "image/png", 1, 1, png.Length ), "Image", KindCatalog.Create( ) );

        return (imported.Value, id, png);
    }

    /// <summary>Accepts the check a worker posts. A wake that an earlier drain left on the queue may come first, so it waits once more.</summary>
    private static void AcceptCheck( SessionPersistence owner, OwnerCompletionQueue<OwnerResult> queue )
    {
        var accepted = 0;
        for ( var wake = 0; accepted == 0 && wake < 2; wake++ )
        {
            Assert.True( queue.Wait( CheckGuard ) );
            queue.Drain( result =>
            {
                using ( result )
                {
                    var checkedAssets = Assert.IsType<PendingAssetsChecked>( result );
                    owner.Accept( checkedAssets, checkedAssets.Observed );
                    accepted++;
                }
            } );
        }

        Assert.Equal( 1, accepted );
    }
}
