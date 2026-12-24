using SharpMarker.App;
using SharpMarker.Domain;
using SharpMarker.Interaction.Sessions;
using SharpMarker.Platform.Wayland;
using SharpMarker.Services.Persistence;

namespace SharpMarker.App.Tests;

public sealed class DamagedSessionCopyFlowTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory( "sm-copy-flow-" );

    private string SessionPath => Path.Combine( _root.FullName, "default.wayscriber" );

    [Fact]
    public void StartupReportsAQuarantinedCopyWithoutACatalogueEntry( )
    {
        using var store = new SessionStore( SessionPath );
        using var first = store.Save( Session.Create( ), 0 ).Value!;
        using var second = store.Save( first.Session, first.Revision ).Value!;
        File.WriteAllText( store.Path, "damaged root" );
        using var queue = new OwnerCompletionQueue<OwnerResult>( result => result.Dispose( ) );
        using var persistence = new SessionPersistence( SessionPath, TimeProvider.System, result => queue.Post( result ) );

        var restored = persistence.Restore( );

        Assert.True( restored.Success );
        var copy = Assert.Single( persistence.DamagedCopies.Copies );
        Assert.Equal( "damaged root", File.ReadAllText( copy.Path ) );
        Assert.False( File.Exists( Path.Combine( _root.FullName, "catalogue.json" ) ) );
    }

    [Fact]
    public void SavePublishesCopyFactsOnlyWhenTheOwnerAcceptsItsCompletion( )
    {
        using var store = new SessionStore( SessionPath );
        using var first = store.Save( Session.Create( ), 0 ).Value!;
        using var queue = new OwnerCompletionQueue<OwnerResult>( result => result.Dispose( ) );
        using var persistence = new SessionPersistence( SessionPath, TimeProvider.System, result => queue.Post( result ) );
        var restored = persistence.Restore( );
        persistence.Start( restored.Value!.Session );
        File.WriteAllText( SessionPath + ".bak", "damaged backup" );

        persistence.Save( restored.Value.Session, force: true );
        persistence.Wait( );
        Assert.False( persistence.DamagedCopies.NeedsAttention );
        queue.Drain( result =>
        {
            using ( result )
            {
                persistence.Accept( Assert.IsType<SaveCompleted>( result ) );
            }
        } );

        var copy = Assert.Single( persistence.DamagedCopies.Copies );
        Assert.Equal( "damaged backup", File.ReadAllText( copy.Path ) );
    }

    [Fact]
    public void TheDefaultSessionWorkerForwardsConsentWithoutAddingItToSavedSessions( )
    {
        using var store = new SessionStore( SessionPath );
        using var saved = store.Save( Session.Create( ), 0 ).Value!;
        var path = SessionPath + ".damaged-0123456789abcdef0123456789abcdef";
        File.WriteAllText( path, "damaged root" );
        var copies = store.InspectDamagedCopies( );
        var request = new SessionFileRequest( new( 1 ), SessionFileAction.RemoveDamagedCopies, null, saved.Session ) { DamagedCopies = copies };
        var catalogue = new SessionCatalogue( Path.Combine( _root.FullName, "catalogue.json" ) );
        var input = new SessionFileInput( request, store.Path, saved, new Dictionary<AssetId, byte[]>( ), _root.FullName, catalogue );

        using var result = SessionFileWork.Run( input, TestContext.Current.CancellationToken );

        Assert.True( result.Result.Success, result.Result.Error?.ToString( ) );
        Assert.False( File.Exists( path ) );
        Assert.False( result.DamagedCopies.NeedsAttention );
        Assert.Empty( catalogue.Load( ).Entries );
    }

    public void Dispose( ) => _root.Delete( true );
}
