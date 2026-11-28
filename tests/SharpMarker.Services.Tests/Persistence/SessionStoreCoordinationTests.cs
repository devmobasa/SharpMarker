using System.Diagnostics;
using SharpMarker.Config.Storage;
using SharpMarker.Domain;
using SharpMarker.Services.Persistence;

namespace SharpMarker.Services.Tests;

public sealed class SessionStoreCoordinationTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory( "sharp-review-" ).FullName;

    private string PathFor( string name ) => Path.Combine( _root, name + ".wayscriber" );

    [Fact]
    public async Task LockHeldBrieflyIsRetriedWithinTwoSecondBudget( )
    {
        var path = PathFor( "Lock" );
        Assert.True( new SessionStore( path ).Save( Session.Create( ), 0 )
            .Success );

        using var held = NativeFiles.TryLock( path + ".lock" )!;
        using var ready = new ManualResetEventSlim( );
        using var begin = new ManualResetEventSlim( );

        // A blocking flock test must not depend on a queued ThreadPool release on a two-core runner.
        var release = Task.Factory.StartNew( ( ) =>
        {
            ready.Set( );
            begin.Wait( TestContext.Current.CancellationToken );
            Thread.Sleep( 300 );
            held.Dispose( );
        }, TestContext.Current.CancellationToken, TaskCreationOptions.LongRunning, TaskScheduler.Default );

        ready.Wait( TestContext.Current.CancellationToken );
        var watch = Stopwatch.StartNew( );
        begin.Set( );
        var loaded = new SessionStore( path ).Load( );
        watch.Stop( );
        Assert.True( loaded.Success );
        Assert.True( watch.ElapsedMilliseconds is >= 250 and < 2000, watch.ElapsedMilliseconds.ToString( ) );
        await release;
    }

    public void Dispose( ) => Directory.Delete( _root, recursive: true );

    [Fact]
    public void PinsAreSharedAcrossStoresOfSamePath( )
    {
        var (session, id, bytes) = SessionStoreTests.ImageSession( );
        var path = PathFor( "Pin" );
        var first = new SessionStore( path );
        Assert.True( first.Save( session, 0, new Dictionary<AssetId, byte[]> { [id] = bytes } )
            .Success );

        var cleared = session with
        {
            Document = session.Document with
            {
                Scenes = session.Document.Scenes.SetItem( 0, session.Document.Scenes[0] with { Background = new InheritBackground( ) } )
            }
        };

        using ( first.ProtectSnapshot( session ) )
        {
            var second = new SessionStore( path );
            Assert.True( second.Save( cleared, 1 )
                .Success );

            Assert.True( second.Save( cleared, 2 )
                .Success );

            Assert.True( File.Exists( Path.Combine( _root, "Pin.assets", id.Sha256Hex ) ) );
        }
    }
}
