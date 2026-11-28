using Avalonia.Headless.XUnit;
using SharpMarker.Config;
using SharpMarker.Interaction;
using SharpMarker.Services.Persistence;

namespace SharpMarker.DesktopPreview.Tests;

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
    public async Task NewWithDiscardReplacesBothRecoveryCopiesAfterAcceptance( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var session = new PreviewSession( );
        using var panel = PanelTestFactory.Create( true, ( ) => { }, session,
            new SessionFeatureTests.SessionDialogs { Decision = UnsavedDecision.Discard }, directory.File( "settings.json" ) );
        panel.Show( );
        await panel.InitializeRecoveryAsync( );
        await panel.FlushRecoveryAsync( );

        await Request( session, panel, SessionFileAction.New, "Empty" );
        await panel.FlushRecoveryAsync( );
        await panel.CloseRecoveryAsync( );
        File.WriteAllText( directory.File( "recovery.json" ), "{broken" );
        await using var recovery = PreviewRecoveryStore.Open( directory.Root );
        var snapshot = recovery.Load( ).Snapshot;

        Assert.NotNull( snapshot );
        Assert.Empty( snapshot.Drawing.Document.Active.Shapes );
        Assert.Contains( "Empty.wayscriber", snapshot.FilePath, StringComparison.Ordinal );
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

    private static async Task Request( PreviewSession session, PreviewPanel panel, SessionFileAction action, string? target )
    {
        var admission = session.Controller.State.Operations.Admit( OperationSlot.SessionFile, UiText.English.Operations );
        Assert.True( admission.Accepted );
        session.Apply( Outcome.With( new SessionFileRequest( admission.Id, action, target, session.Snapshot ) ) );
        await SessionFeatureTests.WaitForSessionOperation( session );
        await panel.SessionWork;
    }
}
