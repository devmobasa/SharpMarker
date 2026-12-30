using Wayscriber.Config;
using Wayscriber.Config.Storage;
using Wayscriber.Domain;
using Wayscriber.Interaction.Names;
using Wayscriber.Interaction.Operations;
using Wayscriber.Interaction.Runtime.Core;
using Wayscriber.Interaction.Runtime.Host;
using Wayscriber.Services.Persistence;
using Wayscriber.TestSupport;

namespace Wayscriber.Hosting.Tests;

public sealed partial class SessionPersistenceTests
{
    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void ConflictCopiesReserveOwnershipBeforePublicationAndKeepItThroughCompletion( bool held )
    {
        using var directory = new TestDirectory( );
        var time = new ManualTimeProvider( timestamp: 0, frequency: 1, utcNow: ClockOrigin );
        using var source = new SessionStore( directory.Path );
        using var initial = source.Save( Session.Create( ), 0 ).Value!;

        using var queue = new CompletionQueue<OwnerResult>( result => result.Dispose( ) );
        using var owner = new SessionPersistence( directory.Path, time, result => queue.Post( result ) ) { Files = FastLocks.Operations };
        owner.Restore( load: false );
        Assert.True( owner.Restore( )
            .Success );

        owner.Start( initial.Session );
        using var external = source.Save( initial.Session, initial.Revision ).Value!;

        var destination = Path.Combine( Path.GetDirectoryName( directory.Path )!, "session (conflict 2026-10-21 000000).wayscriber" );
        using var candidate = new SessionStore( destination );
        using var otherOwner = held ? candidate.TryAcquireOwnership( ) : null;
        var edited = initial.Session with { Info = initial.Session.Info with { Name = "Pending edits" } };
        owner.Observe( edited );
        owner.Save( edited );
        owner.Wait( );
        var completed = false;
        queue.Drain( result =>
        {
            using ( result )
            {
                var saved = Assert.IsType<SaveCompleted>( result );
                Assert.Equal( !held, saved.Result.Success );
                Assert.Null( SessionStore.TryAcquireOwnership( candidate.Path, FastLocks.Operations ) );
                Assert.NotNull( owner.Accept( saved ) );
                completed = true;
            }
        } );

        Assert.True( completed );
        Assert.Equal( !held, File.Exists( destination ) );
        Assert.Equal( !held, Directory.Exists( Path.ChangeExtension( destination, ".assets" ) ) );
        using var preserved = source.Load( ).Value!;

        Assert.Equal( external.Revision, preserved.Revision );
        if ( !held )
        {
            Assert.Equal( destination, owner.ActivePath );
            Assert.Null( SessionStore.TryAcquireOwnership( candidate.Path, FastLocks.Operations ) );
            owner.Dispose( );
            using var released = candidate.TryAcquireOwnership( );
            Assert.NotNull( released );
        }
    }

    [Fact]
    public void ALazyExplicitSaveRefusesAnOwnedTargetWithoutWriting( )
    {
        using var directory = new TestDirectory( );
        var path = directory.Path;
        using var target = new SessionStore( path );
        using var held = target.TryAcquireOwnership( );
        using var queue = new CompletionQueue<OwnerResult>( result => result.Dispose( ) );
        using var owner = new SessionPersistence( path, TimeProvider.System, result => queue.Post( result ) ) { Files = FastLocks.Operations };
        var session = Scenario
            .Start( )
            .Press( 600, 500 )
            .Move( 700, 530 )
            .Release( ).Session;

        owner.Start( session );

        owner.Save( session, force: true );
        owner.Wait( );
        var completed = false;
        queue.Drain( result =>
        {
            using ( result )
            {
                var saved = Assert.IsType<SaveCompleted>( result );
                Assert.False( saved.Result.Success );
                Assert.Equal( SessionOperationError.Locked, saved.Result.Error );
                Assert.NotNull( owner.Accept( saved ) );
                completed = true;
            }
        } );

        Assert.True( completed );
        Assert.False( File.Exists( path ) );
        Assert.False( Directory.Exists( Path.ChangeExtension( path, ".assets" ) ) );
    }

    [Fact]
    public void NamedResumeRecordsTheRecentSessionAndCatalogueFailureCannotDiscardTheRestoredDrawing( )
    {
        using var directory = new TestDirectory( );
        using var store = new SessionStore( directory.Path );
        var drawn = Scenario
            .Start( )
            .Press( 600, 500 )
            .Move( 700, 530 )
            .Release( ).Session;

        var session = drawn with { Info = drawn.Info with { Name = "Named drawing" } };
        using var saved = store.Save( session, 0 ).Value!;

        var catalogue = new SessionCatalogue( directory.Path + ".catalogue" );
        using var queue = new CompletionQueue<OwnerResult>( result => result.Dispose( ) );
        using ( var owner = new SessionPersistence( directory.Path, TimeProvider.System, result => queue.Post( result ), catalogue ) )
        {
            Assert.True( owner.Restore( )
                .Success );

            var recent = Assert.Single( catalogue.Load( )
                    .Entries ).Entry;

            Assert.Equal( directory.Path, recent.Path );
            Assert.NotNull( recent.LastOpenedUtc );
        }

        var unavailable = new SessionCatalogue( System.IO.Path.Combine( directory.Path, "catalogue.json" ) );
        using var retained = new SessionPersistence( directory.Path, TimeProvider.System, result => queue.Post( result ), unavailable );
        Assert.True( retained.Restore( )
            .Success );

        using var reopened = store.Load( ).Value!;

        Assert.Equal( "Named drawing", reopened.Session.Info.Name );
        Assert.Single( reopened.Session.Document.Active.Shapes );
        Assert.Single( reopened.Session.Histories[reopened.Session.Document.ActiveScene].Undo );
    }

    [Fact]
    public void SessionOwnershipTransfersOnlyOnAdoptionAndReleasesOnDispose( )
    {
        using var first = new TestDirectory( );
        using var second = new TestDirectory( );
        using var queue = new CompletionQueue<OwnerResult>( result => result.Dispose( ) );
        var owner = new SessionPersistence( first.Path, TimeProvider.System, result => queue.Post( result ) );
        using var cleanup = owner;
        owner.Restore( load: false );
        using var initial = new SessionStore( first.Path );
        using var destination = new SessionStore( second.Path );
        using var stored = destination.Save( Session.Create( ), 0 ).Value!;

        Assert.Null( SessionStore.TryAcquireOwnership( initial.Path, FastLocks.Operations ) );
        using var reservations = new SessionReservations( owner.OwnedPath );
        Assert.True( reservations.Reserve( destination.Path ) );
        owner.PrepareAdoption( destination.Path, reservations.Take( destination.Path ) );
        Assert.Null( SessionStore.TryAcquireOwnership( destination.Path, FastLocks.Operations ) );
        owner.CancelAdoption( );
        using ( var released = destination.TryAcquireOwnership( ) )
        {
            Assert.NotNull( released );
        }

        Assert.True( reservations.Reserve( destination.Path ) );
        owner.PrepareAdoption( destination.Path, reservations.Take( destination.Path ) );
        owner.Adopt( new( destination.Path, stored ) );
        Assert.Null( SessionStore.TryAcquireOwnership( destination.Path, FastLocks.Operations ) );
        using var old = initial.TryAcquireOwnership( );
        Assert.NotNull( old );
        owner.Dispose( );
        using var ended = destination.TryAcquireOwnership( );
        Assert.NotNull( ended );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void AShutdownCompletionErrorDoesNotCreateARecoveryForUnusedOrAlreadyPublishedWork( bool published )
    {
        using var directory = new TestDirectory( );
        using var queue = new CompletionQueue<OwnerResult>( result => result.Dispose( ) );
        using var owner = new SessionPersistence( directory.Path, TimeProvider.System, result => queue.Post( result ) );
        var session = Session.Create( );
        owner.Start( session );
        if ( published )
        {
            session = session with { Info = session.Info with { Name = "Published" } };
            owner.Observe( session );
            owner.Save( session );
            owner.Wait( );
        }
        else
        {
            queue.Post( new UnrelatedResult( ) );
        }

        var recovery = owner.Finish( session, ( ) => queue.Drain( result =>
        {
            using ( result )
            {
                if ( result is SaveCompleted saved )
                {
                    owner.Accept( saved );
                }

                throw new IOException( "A different completion failed after the save was published" );
            }
        } ), TimeSpan.FromSeconds( 1 ) );

        Assert.Null( recovery );
        Assert.Empty( Directory.GetFiles( System.IO.Path.GetDirectoryName( directory.Path )!, "*.recovery-*" ) );
        Assert.Equal( published, File.Exists( directory.Path ) );
    }

    [Fact]
    public void PublishedButNotFlushedLatestRevisionDoesNotProduceADuplicateRecovery( )
    {
        using var directory = new TestDirectory( );
        using var queue = new CompletionQueue<OwnerResult>( result => result.Dispose( ) );
        using var owner = new SessionPersistence( directory.Path, TimeProvider.System, result => queue.Post( result ) );
        var original = Session.Create( );
        owner.Start( original );
        var session = original with { Info = original.Info with { Name = "Published latest edit" } };
        owner.Observe( session );
        owner.Save( session );
        owner.Wait( );
        queue.Drain( result =>
        {
            using ( result )
            {
                var saved = Assert.IsType<SaveCompleted>( result );
                Assert.NotNull( saved.Result.Active );
                owner.Accept( saved with { Result = saved.Result with { Error = SessionOperationError.SavedNotFlushed } } );
            }
        } );

        var recovery = owner.Finish( session, ( ) => queue.Drain( result => throw new IOException( "Final completion delivery failed" ) ), TimeSpan.Zero );
        Assert.Null( recovery );

        // A zero shutdown budget can return while the last save is still writing; let it finish before reading and cleanup.
        owner.Wait( );
        using var store = new SessionStore( directory.Path );
        using var restored = store.Load( ).Value;

        Assert.Equal( session.Info.Name, restored!.Session.Info.Name );
        Assert.Empty( Directory.GetFiles( System.IO.Path.GetDirectoryName( directory.Path )!, "*.recovery-*" ) );
    }

    [Fact]
    public void RegionObjectsRefuseTheNextUniqueAssetAtTheRetainedLimitAndTheSessionStillSaves( )
    {
        using var directory = new TestDirectory( );
        var scenario = Scenario.Start( );
        scenario.App.DirectCapture = true;
        var bytes = new Dictionary<AssetId, byte[]>( );
        for ( var index = 0; index < 257; index++ )
        {
            // Each capture picks its region over a freeze of its own, which ends with the picker.
            scenario.Effects.Clear( );
            scenario.Command( CommandNames.CaptureRegionObject );
            scenario.Complete( Assert.Single( scenario.Effects.OfType<CaptureBackground>( ) ), new FrozenCaptured( scenario.Scene.Id, new( new( Convert
                .ToHexStringLower( BitConverter.GetBytes( index ) )
                .PadLeft( 64, 'f' ) ), true ), new byte[] { 1 } ) );

            scenario
                .Press( 10, 10 )
                .Move( 30, 30 )
                .Move( 50, 50 )
                .Release( );

            var capture = Assert.Single( scenario.Effects.OfType<CaptureRegionObject>( ) );
            var png = ScenePngBuilder.Padded( 200, index );
            var id = new AssetId( Convert.ToHexStringLower( System.Security.Cryptography.SHA256.HashData( png ) ) );
            var metadata = new AssetInfo( id, "image/png", 1, 1, png.Length );
            var image = new ImageShape
            {
                Id = ShapeId.New( ),
                Asset = id,
                Size = new( 10, 10 ),
                Style = scenario.Session.Tools.StyleFor( Tool.Image ),
                Placement = new( new( 200, 200 ), 0 )
            };

            scenario.Complete( capture,
                new PastedShapes( scenario.Scene.Id, [image], [new( metadata, png )], "region-" + index, "Capture region", ObjectPlacement.Exact ) );

            if ( index < 256 )
            {
                Assert.Equal( index + 1, scenario.Scene.Shapes.Length );
                bytes.Add( id, png );
                if ( index == 255 )
                {
                    // The removed image still counts because undo can restore its original bytes.
                    scenario.Command( CommandNames.DeleteSelected );
                }
            }
        }

        Assert.Equal( 255, scenario.Scene.Shapes.Length );
        Assert.Equal( "Image limit reached", scenario.App.State.Notices.Text );
        Assert.DoesNotContain( scenario.Effects, effect => effect is InstallImageAsset );
        using var store = new SessionStore( directory.Path );
        var save = store.Save( scenario.Session, 0, bytes );
        using var published = save.Value;
        Assert.True( save.Success, save.Error?.ToString( ) );
        using var restored = store.Load( ).Value;

        Assert.Equal( 256, restored!.Session.Document.Assets.Count );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void AFailedFinalSaveWritesARecoveryCopyWithTheLatestEdits( bool named )
    {
        using var directory = new TestDirectory( );
        using var queue = new CompletionQueue<OwnerResult>( result => result.Dispose( ) );
        var folder = Path.GetDirectoryName( directory.Path )!;
        var stem = new string( 'r', 19 );
        var path = named ? Path.Combine( folder, $"{stem}😀.wayscriber" ) : directory.Path;
        var destination = named ? Path.Combine( folder, "recovery" ) : folder;
        using var owner = new SessionPersistence( path, TimeProvider.System, result => queue.Post( result ), recoveryDirectory: destination );
        var session = Session.Create( );
        owner.Start( session );
        var latest = session with { Info = session.Info with { Name = "Unsaved final edit" } };
        owner.Observe( latest );
        Directory.CreateDirectory( path );

        var recovery = owner.Finish( latest, ( ) => queue.Drain( result =>
        {
            using ( result )
            {
                owner.Accept( Assert.IsType<SaveCompleted>( result ) );
            }
        } ), TimeSpan.FromSeconds( 5 ) );

        Assert.NotNull( recovery );
        Assert.Equal( destination, Path.GetDirectoryName( recovery ) );
        if ( named )
        {
            Assert.StartsWith( $"{stem}.recovery-", Path.GetFileName( recovery ), StringComparison.Ordinal );
        }

        using var reader = new SessionStore( recovery );
        using var restored = reader.Load( ).Value;

        Assert.Equal( "Unsaved final edit", restored!.Session.Info.Name );
        Assert.True( owner.Dirty );
    }

    private sealed record UnrelatedResult : OwnerResult;
}
