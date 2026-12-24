using SharpMarker.Domain;
using SharpMarker.Platform.Wayland;
using SharpMarker.Services.Persistence;

namespace SharpMarker.App.Tests;

/// <summary>
/// A save can give the file a new id while the drawing on screen keeps the one it was opened with. The saves after it must still belong to
/// that file, not be taken for changes made elsewhere.
/// </summary>
public sealed class SessionIdentityTests
{
    [Fact]
    public void ASessionRenamedByHandKeepsSavingToItsFile( )
    {
        using var directory = new SessionPersistenceTests.TestDirectory( );
        var renamed = Path.Combine( Path.GetDirectoryName( directory.Path )!, "renamed.wayscriber" );
        using ( var source = new SessionStore( directory.Path ) )
        {
            using var saved = source.Save( Session.Create( ), 0 ).Value!;
        }

        File.Move( directory.Path, renamed );
        using var queue = new OwnerCompletionQueue<OwnerResult>( result => result.Dispose( ) );
        using var owner = new SessionPersistence( renamed, TimeProvider.System, result => queue.Post( result ) );
        var opened = owner.Restore( );
        Assert.True( opened.Success, opened.Error?.ToString( ) );

        SaveEdits( owner, queue, opened.Value!.Session, "first", "second", "third" );

        Assert.Equal( renamed, owner.ActivePath );
        Assert.Equal( ["renamed.wayscriber"], Sessions( directory ) );
    }

    [Fact]
    public void OneChangeMadeElsewhereMakesOneConflictCopy( )
    {
        using var directory = new SessionPersistenceTests.TestDirectory( );
        using var source = new SessionStore( directory.Path );
        using var initial = source.Save( Session.Create( ), 0 ).Value!;

        using var queue = new OwnerCompletionQueue<OwnerResult>( result => result.Dispose( ) );
        using var owner = new SessionPersistence( directory.Path, TimeProvider.System, result => queue.Post( result ) );
        var opened = owner.Restore( );
        using var elsewhere = source.Save( initial.Session, initial.Revision ).Value!;

        SaveEdits( owner, queue, opened.Value!.Session, "first", "second", "third" );

        Assert.Equal( [Path.GetFileName( owner.ActivePath )], Sessions( directory ) );
        Assert.Contains( "(conflict", owner.ActivePath );
    }

    /// <summary>Edits and saves the drawing on screen once for each page name, taking every completed save as the overlay does.</summary>
    private static void SaveEdits( SessionPersistence owner, OwnerCompletionQueue<OwnerResult> queue, Session live, params string[] names )
    {
        foreach ( var name in names )
        {
            var document = live.Document;
            live = live with { Document = document with { Scenes = document.Scenes.SetItem( 0, document.Scenes[0] with { Name = name } ) } };
            owner.Observe( live );
            owner.Save( live );
            owner.Wait( );
            queue.Drain( result =>
            {
                using ( result )
                {
                    var saved = Assert.IsType<SaveCompleted>( result );
                    Assert.True( saved.Result.Success, saved.Result.Error?.ToString( ) );
                    owner.Accept( saved );
                }
            } );
        }

        Assert.False( owner.Dirty );
    }

    private static string[] Sessions( SessionPersistenceTests.TestDirectory directory ) =>
        [.. new FileInfo( directory.Path ).Directory!.GetFiles( "*.wayscriber" ).Select( file => file.Name )];
}
