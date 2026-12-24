using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.Platform.Wayland;
using SharpMarker.TestSupport;

namespace SharpMarker.App.Tests;

public sealed class MissingImageReferenceTests
{
    private const int CollectionAttempts = 3;

    private static readonly TimeSpan WorkerGuard = TimeSpan.FromSeconds( 10 );

    [Fact]
    public void LosingATemporarySessionWrapperDoesNotRepeatAnUnchangedImageCheck( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-missing-reference-memo-" );
        try
        {
            using var queue = new OwnerCompletionQueue<OwnerResult>( result => result.Dispose( ) );
            var sessionPath = Path.Combine( root.FullName, "drawing.wayscriber" );
            using var owner = new SessionPersistence( sessionPath, new ManualTimeProvider( ), result => queue.Post( result ) );
            var original = Session.Create( );
            owner.Start( original );
            ImmutableArray<AssetId> missing = [new( new string( 'a', 64 ) )];
            var (current, wrapper) = CheckTemporaryWrapper( owner, queue, original, missing );
            for ( var attempt = 0; attempt < CollectionAttempts; attempt++ )
            {
                GC.Collect( );
                GC.WaitForPendingFinalizers( );
            }

            Assert.False( wrapper.TryGetTarget( out _ ) );
            Assert.Null( owner.PendingImagesDelay( current, missing ) );
        }
        finally
        {
            root.Delete( true );
        }
    }

    [Fact]
    public void AReferenceWorkerChecksMissingImagesWithoutPendingPixelsAndRejectsAnOlderSnapshot( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-missing-references-" );
        try
        {
            using var queue = new OwnerCompletionQueue<OwnerResult>( result => result.Dispose( ) );
            var sessionPath = Path.Combine( root.FullName, "drawing.wayscriber" );
            using var owner = new SessionPersistence( sessionPath, new ManualTimeProvider( ), result => queue.Post( result ) );
            var original = Session.Create( );
            owner.Start( original );
            AssetId asset = new( new string( 'a', 64 ) );
            ImmutableArray<AssetId> missing = [asset];
            owner.CheckPendingAssets( original, missing );
            var earlier = Receive( queue );
            Assert.Same( original, earlier.Observed );
            Assert.Contains( asset, earlier.Unreached );

            var current = ImageSceneEdits.Import( original, new( asset, "image/png", 1, 1, 1 ), "Restored", KindCatalog.Create( ) ).Value;
            Assert.False( owner.Accept( earlier, current ) );
            Assert.Equal( TimeSpan.Zero, owner.PendingImagesDelay( current, missing ) );
            owner.CheckPendingAssets( current, missing );
            var latest = Receive( queue );

            Assert.Same( current, latest.Observed );
            Assert.DoesNotContain( asset, latest.Unreached );
            Assert.True( owner.Accept( latest, current ) );
            Assert.Null( owner.PendingImagesDelay( current, missing ) );
        }
        finally
        {
            root.Delete( true );
        }
    }

    [Fact]
    public void ACheckedSessionIsNotKeptAliveOnceTheOwnerMovesOn( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-checked-session-" );
        try
        {
            using var queue = new OwnerCompletionQueue<OwnerResult>( result => result.Dispose( ) );
            var clock = new ManualTimeProvider( timestamp: 0, frequency: 1 );
            using var owner = new SessionPersistence( Path.Combine( root.FullName, "session.json" ), clock, result => queue.Post( result ) )
            {
                Settings = new( ) { Save = false }
            };

            owner.Start( Session.Create( ) );
            var large = CheckLargePage( owner, queue, clock );
            Assert.Empty( owner.PendingAssets );

            // The page is cleared and its history is past the undo limit: only the check's memo could still hold it.
            owner.Observe( Session.Create( ) );
            for ( var attempt = 0; attempt < CollectionAttempts; attempt++ )
            {
                GC.Collect( );
                GC.WaitForPendingFinalizers( );
            }

            Assert.False( large.TryGetTarget( out _ ) );
        }
        finally
        {
            root.Delete( true );
        }
    }

    private static PendingAssetsChecked Receive( OwnerCompletionQueue<OwnerResult> queue )
    {
        PendingAssetsChecked? received = null;
        var deadline = DateTime.UtcNow + TimeSpan.FromSeconds( 10 );
        while ( received is null && DateTime.UtcNow < deadline )
        {
            var remaining = deadline - DateTime.UtcNow;
            if ( remaining <= TimeSpan.Zero )
            {
                break;
            }

            queue.Wait( remaining );
            queue.Drain( result => received = Assert.IsType<PendingAssetsChecked>( result ) );
        }

        Assert.NotNull( received );

        return received;
    }

    [MethodImpl( MethodImplOptions.NoInlining )]
    private static (Session Current, WeakReference<Session> Wrapper) CheckTemporaryWrapper( SessionPersistence owner,
        OwnerCompletionQueue<OwnerResult> queue, Session original, ImmutableArray<AssetId> missing )
    {
        var wrapper = original with { Info = original.Info with { Name = "Temporary" } };
        owner.Observe( wrapper, missing );
        var worker = owner.Checking;
        var checkedAssets = Receive( queue );
        Assert.True( owner.Accept( checkedAssets, wrapper ) );

        // The result is posted before the worker returns; until then its stack still holds the wrapper.
        Assert.NotNull( worker );
        Assert.True( worker.Wait( WorkerGuard ) );

        var current = wrapper with { Info = wrapper.Info with { Name = "Current" } };
        owner.Observe( current );

        return (current, new( wrapper ));
    }

    /// <summary>Shows a session with a large page while a check drops an image it never showed, and keeps only a weak hold on the page.</summary>
    [MethodImpl( MethodImplOptions.NoInlining )]
    private static WeakReference<Scene> CheckLargePage( SessionPersistence owner, OwnerCompletionQueue<OwnerResult> queue, ManualTimeProvider clock )
    {
        var session = LargeSessions.Build( KindCatalog.Create( ), pages: 1, shapes: 2_000, steps: 0 );
        var page = session.Document.Active;
        var png = ScenePngBuilder.Padded( 200, 2 );
        var dropped = new AssetId( Convert.ToHexStringLower( System.Security.Cryptography.SHA256.HashData( png ) ) );
        owner.InstallAsset( dropped, png );
        clock.Advance( TimeSpan.FromSeconds( 30 ) );

        owner.Observe( session );
        var worker = owner.Checking;
        var checkedAssets = Receive( queue );
        Assert.True( owner.Accept( checkedAssets, checkedAssets.Observed ) );

        // The result is posted before the worker returns; until then its stack still holds the session.
        Assert.NotNull( worker );
        Assert.True( worker.Wait( WorkerGuard ) );

        return new( page );
    }
}
