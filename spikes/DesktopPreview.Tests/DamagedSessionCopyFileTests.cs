using SharpMarker.Domain;
using SharpMarker.Interaction;
using SharpMarker.Services.Persistence;

namespace SharpMarker.DesktopPreview.Tests;

public sealed class DamagedSessionCopyFileTests
{
    [Fact]
    public void TheHostForwardsTheReviewedCopiesAndAdoptsTheCleanupRevision( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        using var files = new PreviewSessionFiles( directory.Root );
        var path = files.Paths.DefaultSession;
        using var initial = new StoredSession( Session.Create( ), 0, "session.assets", DateTimeOffset.UnixEpoch );
        using var first = files.Save( initial, path, SessionStorePolicy.Default, TestContext.Current.CancellationToken );
        Assert.True( first.Result.Success );
        files.Adopt( first );
        var copy = path + ".damaged-0123456789abcdef0123456789abcdef";
        File.WriteAllText( copy, "damaged session" );
        using var captured = files.Capture( first.Result.Active!.Value.Session );
        using var inspected = files.Run( captured, SessionFileAction.Info, null, null, SessionStorePolicy.Default, TestContext.Current.CancellationToken );
        Assert.Equal( copy, Assert.Single( inspected.DamagedCopies.Copies ).Path );

        using var cleaned = files.Run( captured, SessionFileAction.RemoveDamagedCopies, null, null, SessionStorePolicy.Default,
            TestContext.Current.CancellationToken, damagedCopies: inspected.DamagedCopies );
        Assert.True( cleaned.Result.Success, cleaned.Result.Error?.ToString( ) );
        files.Adopt( cleaned );
        using var current = files.Capture( cleaned.Result.Active!.Value.Session );

        Assert.False( File.Exists( copy ) );
        Assert.False( cleaned.DamagedCopies.NeedsAttention );
        Assert.Equal( cleaned.Result.Active.Value.Revision, current.Revision );
        Assert.Empty( new SessionCatalogue( files.Paths.Catalogue ).Load( ).Entries );
    }
}
