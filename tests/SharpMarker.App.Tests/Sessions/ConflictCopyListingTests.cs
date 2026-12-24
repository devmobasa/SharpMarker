using SharpMarker.Domain;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Sessions;
using SharpMarker.Platform.Wayland;
using SharpMarker.Services.Persistence;

namespace SharpMarker.App.Tests;

/// <summary>
/// A conflict copy has a name the user never chose. Each way to make one tells that name and lists the copy among the recent sessions, also
/// for the default session, which is not listed itself.
/// </summary>
public sealed class ConflictCopyListingTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory( "sm-conflict-listing-" );

    private string SessionPath => Path.Combine( _root.FullName, "default.wayscriber" );

    private SessionCatalogue Catalogue => new( Path.Combine( _root.FullName, "catalogue.json" ) );

    [Fact]
    public void AnAutosaveThatConflictsListsAndNamesTheCopy( )
    {
        var opened = SaveTwiceElsewhere( );
        using var queue = new OwnerCompletionQueue<OwnerResult>( result => result.Dispose( ) );
        using var owner = new SessionPersistence( SessionPath, TimeProvider.System, result => queue.Post( result ) ) { Recent = Catalogue };
        owner.Start( opened.Session );
        owner.Save( opened.Session, force: true );
        owner.Wait( );

        WorkerNotice? notice = null;
        var recent = 0;
        queue.Drain( result =>
        {
            using var saved = Assert.IsType<SaveCompleted>( result );
            recent = saved.Recent.Length;
            notice = owner.Accept( saved );
        } );

        var copy = AssertListed( );
        Assert.Equal( 1, recent );
        Assert.Equal( copy, owner.ActivePath );
        Assert.StartsWith( Path.GetFileName( copy ), notice?.Format( UiText.English ) );
        Assert.StartsWith( Path.GetFileName( copy ), notice?.Format( UiText.SimplifiedChinese ) );
    }

    [Theory]
    [InlineData( SessionFileAction.Home )]
    [InlineData( SessionFileAction.Clear )]
    [InlineData( SessionFileAction.New )]
    public void ASessionActionThatConflictsListsAndNamesTheCopy( SessionFileAction action )
    {
        using var opened = SaveTwiceElsewhere( );
        var home = new SessionHome( SessionPath, Named: false, Catalogued: false );
        var input = SessionFileWorkTests.Input( _root, action, SessionPath, opened, Session.Create( "Next" ), home );

        using var delivery = SessionFileWork.Run( input with { Request = input.Request with { Target = "Next" } }, TestContext.Current.CancellationToken );

        var copy = AssertListed( );
        var english = SessionFailureText.FormatOperation( delivery, UiText.English, new EnglishSessionFailureText( ) );
        var chinese = SessionFailureText.FormatOperation( delivery, UiText.SimplifiedChinese, new SimplifiedChineseSessionFailureText( ) );
        Assert.Equal( copy, delivery.Result.ConflictPath );
        Assert.Contains( Path.GetFileName( copy ), english );
        Assert.Contains( Path.GetFileName( copy ), chinese );
    }

    public void Dispose( ) => _root.Delete( true );

    /// <summary>The state another program's save has overtaken.</summary>
    private StoredSession SaveTwiceElsewhere( )
    {
        using var store = new SessionStore( SessionPath );
        var opened = store.Save( Session.Create( ), 0 ).Value;
        Assert.NotNull( opened );
        using var elsewhere = store.Save( opened.Session, opened.Revision ).Value;
        Assert.NotNull( elsewhere );

        return opened;
    }

    private string AssertListed( )
    {
        var copy = Assert.Single( _root.GetFiles( "default (conflict *.wayscriber" ) );
        Assert.Contains( copy.FullName, Catalogue.Load( ).Entries.Select( item => item.Entry.Path ) );

        return copy.FullName;
    }
}
