using SharpMarker.Domain;
using SharpMarker.Interaction.Sessions;
using SharpMarker.Services.Persistence;

namespace SharpMarker.App.Tests;

/// <summary>Clearing a session beside a damaged copy of it, which keeps its name and every image it may still need.</summary>
public sealed class ClearWithDamagedCopiesTests : IDisposable
{
    private const string DamagedText = "{ damaged";

    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory( "sm-clear-damaged-" );

    private string SessionPath => Path.Combine( _root.FullName, "Lecture.wayscriber" );

    private string DamagedPath => SessionPath + ".damaged-0123456789abcdef0123456789abcdef";

    [Fact]
    public void ClearingLeavesTheDamagedCopyAndItsImagesAndStartsEmpty( )
    {
        var (image, snapshot) = SaveDrawing( );
        using var owned = snapshot;
        var input = SessionFileWorkTests.Input( _root, SessionFileAction.Clear, SessionPath, snapshot, Session.Create( "Lecture" ) );

        using var delivered = SessionFileWork.Run( input, TestContext.Current.CancellationToken );

        Assert.True( delivered.Result.Success, delivered.Result.Error?.ToString( ) );
        Assert.Equal( SessionPath, delivered.Result.Active!.Path );
        Assert.Empty( delivered.Result.Active.Value.Session.Document.Scenes.SelectMany( scene => scene.Shapes ) );
        AssertKept( image );
        AssertRecovered( Assert.Single( _root.GetFiles( "*.recovery-*.wayscriber" ) ) );
        AssertSaves( delivered.Result.Active.Value );
    }

    /// <summary>The empty session could not be saved, so the drawing stays in its file, or goes back when the empty one had taken it.</summary>
    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void AClearThatCannotStartEmptyKeepsTheDrawing( bool published )
    {
        var (image, snapshot) = SaveDrawing( );
        using var owned = snapshot;
        var faults = new SessionFileWorkTests.ClearFaults( SessionPath, failSaveBack: false, published );
        var input = SessionFileWorkTests.Input( _root, SessionFileAction.Clear, SessionPath, snapshot, Session.Create( "Lecture" ) );

        using var delivered = SessionFileWork.Run( input with { Files = faults.Files }, TestContext.Current.CancellationToken );

        Assert.True( faults.EmptySaveFailed );
        Assert.False( delivered.Result.Success );
        Assert.Equal( SessionPath, delivered.Result.Active!.Path );
        Assert.Single( delivered.Result.Active.Value.RetainedAssets );
        Assert.Equal( !published, faults.OriginalBytes.AsSpan( ).SequenceEqual( File.ReadAllBytes( SessionPath ) ) );
        Assert.Empty( _root.GetFiles( "*.recovery-*.wayscriber" ) );
        AssertKept( image );
        AssertSaves( delivered.Result.Active.Value );
    }

    public void Dispose( ) => _root.Delete( true );

    private (AssetId Image, StoredSession Snapshot) SaveDrawing( )
    {
        var (drawing, images) = SessionPathFixture.Drawing( );
        using var store = new SessionStore( SessionPath );
        var snapshot = store.Save( drawing, 0, images ).Value;
        Assert.NotNull( snapshot );
        File.WriteAllText( DamagedPath, DamagedText );

        return (images.Keys.Single( ), snapshot);
    }

    private void AssertKept( AssetId image )
    {
        Assert.Equal( DamagedText, File.ReadAllText( DamagedPath ) );
        Assert.True( File.Exists( Path.Combine( _root.FullName, "Lecture.assets", image.Sha256Hex ) ) );
    }

    private static void AssertRecovered( FileInfo file )
    {
        using var store = new SessionStore( file.FullName );
        using var recovered = store.Load( ).Value;
        Assert.NotNull( recovered );
        Assert.Single( recovered.Session.Document.Scenes.SelectMany( scene => scene.Shapes ) );
        Assert.Single( recovered.RetainedAssets );
    }

    private void AssertSaves( StoredSession active )
    {
        using var store = new SessionStore( SessionPath );
        var saved = store.Save( active.Session, active.Revision );
        using var owned = saved.Value;
        Assert.True( saved.Success, saved.Error?.ToString( ) );
    }
}
