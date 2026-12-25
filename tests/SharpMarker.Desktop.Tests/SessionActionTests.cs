using Avalonia.Headless.XUnit;
using SharpMarker.Config;
using SharpMarker.Config.Storage;
using SharpMarker.Domain;
using SharpMarker.Interaction;
using SharpMarker.Services.Persistence;

namespace SharpMarker.Desktop.Tests;

public sealed class SessionActionTests
{
    [AvaloniaTheory]
    [InlineData( SessionFileAction.Rename, "Renamed" )]
    [InlineData( SessionFileAction.Home, null )]
    [InlineData( SessionFileAction.Clear, null )]
    [InlineData( SessionFileAction.Info, null )]
    [InlineData( SessionFileAction.Sanitized, "Sanitized" )]
    public async Task RemainingSessionActionsUseSharedStorage( SessionFileAction action, string? target )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var path = directory.File( "Named.wayscriber" );
        var session = new PreviewSession( );
        using var panel = PanelTestFactory.Create( true, ( ) => { }, session,
            new SessionFeatureTests.SessionDialogs { SavePath = path }, directory.File( "settings.json" ) );
        panel.Show( );
        await panel.InitializeRecoveryAsync( );
        session.Execute( CommandNames.ClearCanvas );
        session.AddTestScene( );
        await panel.SaveDrawingAsync( );
        var before = session.Snapshot.Document;

        var admission = session.Controller.State.Operations.Admit( OperationSlot.SessionFile, UiText.English.Operations );
        session.Apply( Outcome.With( new SessionFileRequest( admission.Id, action, target, session.Snapshot ) ) );
        await SessionFeatureTests.WaitForSessionOperation( session );
        await panel.SessionWork;

        if ( action is SessionFileAction.Info or SessionFileAction.Sanitized )
        {
            Assert.Same( before, session.Snapshot.Document );
            Assert.Contains( "Named.wayscriber", panel.DrawingStatus );
        }
        else if ( action is SessionFileAction.Home or SessionFileAction.Clear )
        {
            Assert.Empty( session.Snapshot.Document.Active.Shapes );
        }
        else
        {
            Assert.Contains( "Renamed.wayscriber", panel.DrawingStatus );
            Assert.False( File.Exists( path ) );
        }

        if ( action == SessionFileAction.Sanitized )
        {
            using var store = new SessionStore( directory.File( "sessions/Sanitized.wayscriber" ) );
            var result = store.Load( );
            using var stored = result.Value;
            Assert.True( result.Success );
            Assert.All( stored!.Session.Histories.Values, history => Assert.Empty( history.Undo ) );
        }

        await panel.CloseRecoveryAsync( );
    }

    [AvaloniaFact]
    public async Task ClearRefusesAnActiveFileThatDoesNotMatchTheDisplayedDrawing( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var active = directory.File( "Active.wayscriber" );
        var dialogs = new SessionFeatureTests.SessionDialogs { SavePath = active };
        using var session = new PreviewSession( );
        using var panel = PanelTestFactory.Create( true, ( ) => { }, session, dialogs, directory.File( "settings.json" ), windowedSample: false );
        await panel.InitializeRecoveryAsync( );
        session.AddTestScene( );
        await panel.SaveDrawingAsync( );
        var bytes = File.ReadAllBytes( active );

        IPreviewRecoveryHost host = panel;
        host.DrawingPath = directory.File( "Displayed.wayscriber" );
        host.UpdateDrawingStatus( );
        Assert.Contains( "Displayed.wayscriber", panel.DrawingStatus, StringComparison.Ordinal );

        await Request( session, panel, SessionFileAction.Clear, null );

        Assert.Contains( "displayed drawing", session.Controller.State.Notices.Text, StringComparison.Ordinal );
        Assert.Single( session.Snapshot.Document.Active.Shapes );
        Assert.Equal( bytes, File.ReadAllBytes( active ) );
        Assert.False( File.Exists( host.DrawingPath ) );
        Assert.Empty( Directory.GetFiles( directory.Root, "*.recovery-*.wayscriber" ) );
        await panel.CloseRecoveryAsync( );
    }

    [AvaloniaFact]
    public async Task RecentOpenAndForgetUpdateTheCatalogueWithoutDeletingTheFile( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var path = directory.File( "Recent.wayscriber" );
        var session = new PreviewSession( );
        using var panel = PanelTestFactory.Create( true, ( ) => { }, session,
            new SessionFeatureTests.SessionDialogs { SavePath = path }, directory.File( "settings.json" ) );
        panel.Show( );
        await panel.InitializeRecoveryAsync( );
        session.Execute( CommandNames.ClearCanvas );
        session.AddTestScene( );
        await panel.SaveDrawingAsync( );

        await Request( session, panel, SessionFileAction.New, "Other" );
        await Request( session, panel, SessionFileAction.Open, path );
        Assert.Single( session.Snapshot.Document.Active.Shapes );
        await Request( session, panel, SessionFileAction.ForgetRecent, path );

        Assert.True( File.Exists( path ) );
        Assert.DoesNotContain( new SessionCatalogue( AppPaths.ForProfile( directory.Root ).Catalogue ).Load( ).Entries, item => item.Entry.Path == path );
        Assert.Contains( "Recent.wayscriber", panel.DrawingStatus );
        await panel.CloseRecoveryAsync( );
    }

    [AvaloniaFact]
    public async Task NewWithSaveKeepsItsOperationAliveWhileTheOriginalDrawingIsSaved( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var original = directory.File( "Original.wayscriber" );
        var session = new PreviewSession( );
        using var panel = PanelTestFactory.Create( true, ( ) => { }, session,
            new SessionFeatureTests.SessionDialogs { SavePath = original }, directory.File( "settings.json" ) );
        panel.Show( );
        await panel.InitializeRecoveryAsync( );

        await Request( session, panel, SessionFileAction.New, "Next" );

        Assert.Contains( "Next.wayscriber", panel.DrawingStatus, StringComparison.Ordinal );
        Assert.Empty( session.Snapshot.Document.Active.Shapes );
        using var store = new SessionStore( original );
        var loaded = store.Load( );
        using var saved = loaded.Value;
        Assert.Single( saved!.Session.Document.Active.Shapes );
        await panel.CloseRecoveryAsync( );
    }

    internal static void AssertActiveDrawing( PreviewPanel panel, PreviewSession session, string path, int shapes )
    {
        IPreviewRecoveryHost host = panel;
        using var store = new SessionStore( path );
        using var loaded = store.Load( ).Value;

        Assert.Equal( path, host.SessionFiles.ActivePath );
        Assert.Equal( path, host.DrawingPath );
        Assert.Contains( Path.GetFileName( path ), panel.DrawingStatus, StringComparison.Ordinal );
        Assert.False( session.HasChanges );
        Assert.NotNull( loaded );
        Assert.Equal( loaded.Session.Info, session.Snapshot.Info );
        Assert.Equal( shapes, loaded.Session.Document.Active.Shapes.Length );
        Assert.Equal( shapes, session.Snapshot.Document.Active.Shapes.Length );
    }

    internal static async Task Request( PreviewSession session, PreviewPanel panel, SessionFileAction action, string? target )
    {
        var admission = session.Controller.State.Operations.Admit( OperationSlot.SessionFile, UiText.English.Operations );
        Assert.True( admission.Accepted );
        session.Apply( Outcome.With( new SessionFileRequest( admission.Id, action, target, session.Snapshot ) ) );
        await SessionFeatureTests.WaitForSessionOperation( session );
        await panel.SessionWork;
    }
}
