using Avalonia.Headless.XUnit;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction;
using SharpMarker.Services.Persistence;

namespace SharpMarker.DesktopPreview.Tests;

public sealed class RecoveryAcknowledgmentTests
{
    [AvaloniaTheory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task DismissAcknowledgesIndependentRecoveriesAndRetainsTheirDrawingsAndCatalogue( bool named )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var root = named ? AppPaths.ForProfile( directory.Root ).SessionsDirectory : directory.Root;
        Directory.CreateDirectory( root );
        var path = SessionStore.ResolvePath( SessionClearing.RecoveryPath( Path.Combine( root, "Board.wayscriber" ) ) );
        using ( var store = new SessionStore( path ) )
        {
            var saved = store.Save( Session.Create( ), 0 );
            Assert.True( saved.Success );
            saved.Value!.Dispose( );
        }

        var bytes = File.ReadAllBytes( path );
        var session = new PreviewSession( );
        using var panel = PanelTestFactory.Create( true, ( ) => { }, session, settingsPath: directory.File( "settings.json" ) );
        await panel.InitializeRecoveryAsync( );
        Assert.Contains( session.Controller.Build( ), node => node.Key.Owner == "recoveries:dismiss" );

        session.Restore( session.Snapshot );
        var notice = Assert.Single( session.Controller.Build( ).Where( node => node.Key.Owner == "recoveries:dismiss" ) );
        var snapshot = session.Snapshot;

        var point = notice.Bounds.Center;
        session.Handle( new PointerButton( session.Now, point, MouseButton.Left, true, Modifiers.None ) );
        session.Handle( new PointerButton( session.Now, point, MouseButton.Left, false, Modifiers.None ) );
        await panel.SettingsSaved;

        Assert.DoesNotContain( session.Controller.Build( ), node => node.Key.Owner == "recoveries:dismiss" );
        Assert.True( File.Exists( path + ".seen" ) );
        Assert.Equal( bytes, File.ReadAllBytes( path ) );
        Assert.Same( snapshot, session.Snapshot );
        var catalogue = new SessionCatalogue( AppPaths.ForProfile( directory.Root ).Catalogue );
        Assert.Contains( catalogue.Load( ).Entries, entry => entry.Entry.Path == path );
        Assert.Empty( RecoverySessions.Discover( root, catalogue ) );
        await panel.CloseRecoveryAsync( );
        await panel.SettingsSaved;

        var restarted = new PreviewSession( );
        using var reopened = PanelTestFactory.Create( true, ( ) => { }, restarted, settingsPath: directory.File( "settings.json" ) );
        panel.Dispose( );
        await reopened.InitializeRecoveryAsync( );
        Assert.DoesNotContain( restarted.Controller.Build( ), node => node.Key.Owner == "recoveries:dismiss" );
        await reopened.CloseRecoveryAsync( );
        await reopened.SettingsSaved;
    }

    [Fact]
    public void EmptyDismissIsIdempotentAndNeverReportsAFeatureFailure( )
    {
        using var session = new PreviewSession( );
        session.ShowRecoveryNotices( 1 );
        var failures = 0;
        session.FeatureUnavailable += _ => failures++;

        session.Apply( Outcome.With( new DismissRecoveries( ), new DismissRecoveries( ) ) );

        Assert.Equal( 0, failures );
        Assert.DoesNotContain( session.Controller.Build( ), node => node.Key.Owner == "recoveries:dismiss" );

        session.Restore( session.Snapshot );
        Assert.DoesNotContain( session.Controller.Build( ), node => node.Key.Owner == "recoveries:dismiss" );
    }

    [AvaloniaFact]
    public async Task ADirectoryAliasDoesNotDuplicateTheRecoveryCount( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var path = SessionClearing.RecoveryPath( directory.File( "Board.wayscriber" ) );
        using ( var store = new SessionStore( path ) )
        {
            var saved = store.Save( Session.Create( ), 0 );
            Assert.True( saved.Success );
            saved.Value!.Dispose( );
        }

        var alias = directory.File( "alias" );
        Directory.CreateSymbolicLink( alias, directory.Root );
        await using ( var recovery = PreviewRecoveryStore.Open( directory.Root ) )
        {
            recovery.Load( );
            await recovery.SaveAsync( new( 1, Session.Create( ), Path.Combine( alias, "Named.wayscriber" ), HasChanges: true ) );
        }

        var session = new PreviewSession( );
        using var panel = PanelTestFactory.Create( true, ( ) => { }, session, settingsPath: directory.File( "settings.json" ) );
        await panel.InitializeRecoveryAsync( );

        var node = Assert.Single( session.Controller.Build( ).Where( node => node.Key.Owner == "recoveries:dismiss" ) );
        var notice = Assert.IsType<WidgetVisual>( node.Payload );
        Assert.Equal( "Dismiss all", notice.Label );
        Assert.Contains( session.Controller.Build( ), node => node.Payload is WidgetVisual { Label: "1 recovery copies found" } );
        Assert.Contains( session.Controller.Build( ), node => node.Payload is WidgetVisual { Label: "Open sessions" } );
        await panel.CloseRecoveryAsync( );
        await panel.SettingsSaved;
    }
}
