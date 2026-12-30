using Wayscriber.Domain;
using Wayscriber.Services.Persistence;
using Wayscriber.TestSupport;

namespace Wayscriber.Desktop.Tests;

public sealed class SessionStorageSafetyTests
{
    [Fact]
    public void AConcurrentRevisionCreatesAConflictCopyAndPreservesTheOtherWritersRoot( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        using var files = new PreviewSessionFiles( directory.Root );
        var path = directory.File( "Named.wayscriber" );
        using var initial = files.Capture( Session.Create( ) );
        using ( var created = files.Save( initial, path, SessionStorePolicy.Default, TestContext.Current.CancellationToken ) )
        {
            Assert.True( created.Result.Success );
            files.Adopt( created );
        }

        using var stale = files.Capture( initial.Session );
        using var other = new SessionStore( path );
        var external = other.Save( stale.Session, stale.Revision );
        using var externalValue = external.Value;
        Assert.True( external.Success );
        var original = File.ReadAllBytes( path );

        using var conflict = files.Save( stale, path, SessionStorePolicy.Default, TestContext.Current.CancellationToken );

        Assert.True( conflict.Result.Success );
        Assert.True( conflict.Result.ConflictCopy );
        Assert.NotEqual( path, conflict.Result.Active!.Path );
        Assert.Equal( original, File.ReadAllBytes( path ) );
    }

    [Fact]
    public void RefusedSaveAsKeepsBothTheDestinationAndActiveOwnership( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        using var files = new PreviewSessionFiles( directory.Root );
        using var initial = files.Capture( Session.Create( ) );
        var first = directory.File( "First.wayscriber" );
        using ( var created = files.Save( initial, first, SessionStorePolicy.Default, TestContext.Current.CancellationToken ) )
        {
            files.Adopt( created );
        }

        var second = directory.File( "Second.wayscriber" );
        using var occupied = new SessionStore( second );
        using var value = occupied.Save( Session.Create( ), 0 ).Value;
        var before = File.ReadAllBytes( second );
        using var snapshot = files.Capture( initial.Session );
        using var refused = files.Save( snapshot, second, SessionStorePolicy.Default, TestContext.Current.CancellationToken );

        Assert.Equal( SessionOperationError.DestinationExists, refused.Result.Error );
        Assert.Equal( SessionStore.ResolvePath( first ), files.ActivePath );
        Assert.Equal( before, File.ReadAllBytes( second ) );
        Assert.Null( SessionStore.TryAcquireOwnership( first, FastLocks.Operations ) );
    }

    [Fact]
    public void SharedSaveAsKeepsAssetsAfterTheSourceFolderIsRemoved( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var (drawing, assets) = SessionAssetTests.ImageDrawing( );
        var sourcePath = directory.File( "Source.wayscriber" );
        using var source = new SessionStore( sourcePath );
        var saved = source.Save( drawing, 0, assets );
        using var value = saved.Value;
        Assert.True( saved.Success );
        using var files = new PreviewSessionFiles( directory.Root );
        files.SyncActive( new( sourcePath, value! ), replacesDrawing: true );
        Directory.Delete( directory.File( "Source.assets" ), recursive: true );
        File.Delete( sourcePath );
        using var snapshot = files.Capture( drawing );
        var destination = directory.File( "Retained.wayscriber" );
        using var copied = files.Save( snapshot, destination, SessionStorePolicy.Default, TestContext.Current.CancellationToken );

        Assert.True( copied.Result.Success, copied.Result.Error?.ToString( ) );
        using var reopened = new SessionStore( destination );
        var loaded = reopened.Load( );
        using var retained = loaded.Value;
        Assert.True( loaded.Success );
        Assert.Single( retained!.RetainedAssets );
    }
}
