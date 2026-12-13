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

    [AvaloniaTheory]
    [InlineData( true )]
    [InlineData( false )]
    public async Task HomeAutosaveAfterRestartAdoptsTheConflictCopyForSaveAndClear( bool automatic )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var settings = directory.File( "settings.json" );

        using ( var original = new PreviewSession( ) )
        {
            using var first = PanelTestFactory.Create( true, ( ) => { }, original, settingsPath: settings, windowedSample: false );
            await first.InitializeRecoveryAsync( );
            await Request( original, first, SessionFileAction.Home, null );
            original.AddTestScene( );
            await first.FlushRecoveryAsync( );
            await first.CloseRecoveryAsync( );
        }

        var time = new ReadinessTestTime( );
        using var session = new PreviewSession( time );
        using var panel = PanelTestFactory.Create( true, ( ) => { }, session, settingsPath: settings, windowedSample: false );
        await panel.InitializeRecoveryAsync( );
        IPreviewRecoveryHost host = panel;
        Assert.False( host.SessionFiles.IsRecoveredNamed );
        Assert.Single( session.Snapshot.Document.Active.Shapes );

        var home = host.SessionFiles.DefaultPath;
        var bytes = File.ReadAllBytes( home );
        var before = panel.SessionWork;

        session.SetPassthrough( false );
        session.AddTestScene( );
        Assert.Equal( 2, session.Snapshot.Document.Active.Shapes.Length );

        await AutosaveAsync( time, panel );

        Assert.NotSame( before, panel.SessionWork );

        var copy = Assert.Single( Directory.GetFiles( directory.Root, "default (conflict *.wayscriber" ) );
        AssertActiveDrawing( panel, session, copy, 2 );

        session.AddTestScene( );
        if ( automatic )
        {
            await AutosaveAsync( time, panel );
        }
        else
        {
            await panel.SaveDrawingAsync( );
        }

        AssertActiveDrawing( panel, session, copy, 3 );

        await Request( session, panel, SessionFileAction.Clear, null );

        AssertActiveDrawing( panel, session, copy, 0 );
        Assert.Equal( bytes, File.ReadAllBytes( home ) );
        await panel.CloseRecoveryAsync( );
    }

    private static async Task AutosaveAsync( ReadinessTestTime time, PreviewPanel panel )
    {
        const int BeyondAutosaveIntervalMilliseconds = 31_000;

        time.Advance( BeyondAutosaveIntervalMilliseconds );
        Assert.True( panel.CheckSessionAutosave( ) );
        await panel.SessionWork;
    }

    private static void AssertActiveDrawing( PreviewPanel panel, PreviewSession session, string path, int shapes )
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

    internal static async Task Request( PreviewSession session, PreviewPanel panel, SessionFileAction action, string? target )
    {
        var admission = session.Controller.State.Operations.Admit( OperationSlot.SessionFile, UiText.English.Operations );
        Assert.True( admission.Accepted );
        session.Apply( Outcome.With( new SessionFileRequest( admission.Id, action, target, session.Snapshot ) ) );
        await SessionFeatureTests.WaitForSessionOperation( session );
        await panel.SessionWork;
    }
}
