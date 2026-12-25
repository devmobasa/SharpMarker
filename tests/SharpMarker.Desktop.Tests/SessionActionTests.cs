using Avalonia.Headless.XUnit;
using SharpMarker.Config;
using SharpMarker.Config.Storage;
using SharpMarker.Domain;
using SharpMarker.Interaction;
using SharpMarker.Services.Persistence;

namespace SharpMarker.Desktop.Tests;

public sealed class SessionActionTests
{
    private const string ChosenDrawing = "Chosen.wayscriber";

    private const string HomeConflictPattern = "default (conflict *.wayscriber";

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

        await SaveHomeCheckpointAsync( settings );

        var time = new ReadinessTestTime( );
        using var session = new PreviewSession( new PreviewSessionServices { Time = time } );
        using var panel = PanelTestFactory.Create( true, ( ) => { }, session, settingsPath: settings, windowedSample: false );
        await panel.InitializeRecoveryAsync( );
        IPreviewRecoveryHost host = panel;
        Assert.False( host.SessionFiles.IsRecoveredNamed );
        Assert.Single( session.Snapshot.Document.Active.Shapes );

        var home = host.SessionFiles.DefaultPath;
        var bytes = File.ReadAllBytes( home );

        session.SetPassthrough( false );
        session.AddTestScene( );
        Assert.True( session.HasChanges );
        Assert.Equal( 2, session.Snapshot.Document.Active.Shapes.Length );

        await AutosaveAsync( time, panel );

        var copy = Assert.Single( Directory.GetFiles( directory.Root, HomeConflictPattern ) );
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

    private static async Task SaveHomeCheckpointAsync( string settings )
    {
        using var original = new PreviewSession( );
        using var first = PanelTestFactory.Create( true, ( ) => { }, original, settingsPath: settings, windowedSample: false );
        await first.InitializeRecoveryAsync( );
        await Request( original, first, SessionFileAction.Home, null );
        original.AddTestScene( );
        await first.FlushRecoveryAsync( );
        await first.CloseRecoveryAsync( );
    }

    [AvaloniaTheory]
    [InlineData( true )]
    [InlineData( false )]
    public async Task SaveQueuedBehindHomeAutosaveUpdatesTheConflictCopyAndRestartsCleanly( bool saveSession )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var settings = directory.File( "settings.json" );

        await SaveHomeCheckpointAsync( settings );

        var home = directory.File( "default.wayscriber" );
        var bytes = File.ReadAllBytes( home );

        var destination = directory.File( ChosenDrawing );
        var dialogs = new SessionFeatureTests.SessionDialogs { SavePath = destination };
        var time = new ReadinessTestTime( );

        string savedPath;
        Session edited;
        using ( var session = new PreviewSession( new PreviewSessionServices { Time = time } ) )
        {
            using var panel = PanelTestFactory.Create( true, ( ) => { }, session, dialogs, settings, windowedSample: false );

            try
            {
                await panel.InitializeRecoveryAsync( );
                session.SetPassthrough( false );
                session.AddTestScene( );

                var saving = QueueSaveDuringHomeAutosave( time, panel, session, ( ) => SaveAsync( panel, session, saveSession ) );

                edited = session.Snapshot;
                Assert.Equal( 3, edited.Document.Active.Shapes.Length );

                await saving;

                // Windows restores Home as untitled. Save drawing asks for a filename before the autosave publishes its conflict copy.
                var copy = Assert.Single( Directory.GetFiles( directory.Root, HomeConflictPattern ) );
                savedPath = copy;
                if ( !saveSession && OperatingSystem.IsWindows( ) )
                {
                    AssertAutosavedCopy( copy );
                    savedPath = destination;
                }

                AssertActiveDrawing( panel, session, savedPath, 3 );
                Assert.Equal( bytes, File.ReadAllBytes( home ) );

                await panel.FlushRecoveryAsync( );
            }
            finally
            {
                // Drain the pending writer even after a failed assertion. On Windows a locked file can mask the failure during cleanup.
                await panel.CloseRecoveryAsync( );
            }
        }

        await AssertReopenedDrawingAsync( settings, savedPath, edited );
    }

    private static async Task AssertReopenedDrawingAsync( string settings, string savedPath, Session edited )
    {
        using var reopened = new PreviewSession( );
        using var restart = PanelTestFactory.Create( true, ( ) => { }, reopened, settingsPath: settings, windowedSample: false );

        try
        {
            await restart.InitializeRecoveryAsync( );

            AssertActiveDrawing( restart, reopened, savedPath, 3 );
            Assert.Equal( edited.Document.Active.Shapes.Select( shape => shape.Id ), reopened.Snapshot.Document.Active.Shapes.Select( shape => shape.Id ) );
        }
        finally
        {
            await restart.CloseRecoveryAsync( );
        }
    }

    [AvaloniaTheory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task QueuedSaveAsKeepsTheChosenPathOnlyForTheSameDrawing( bool replaceDrawing )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var settings = directory.File( "settings.json" );

        await SaveHomeCheckpointAsync( settings );

        var destination = directory.File( ChosenDrawing );
        var dialogs = new SessionFeatureTests.SessionDialogs { SavePath = destination };
        var time = new ReadinessTestTime( );

        using var session = new PreviewSession( new PreviewSessionServices { Time = time } );
        using var panel = PanelTestFactory.Create( true, ( ) => { }, session, dialogs, settings, windowedSample: false );

        try
        {
            await panel.InitializeRecoveryAsync( );
            session.SetPassthrough( false );
            session.AddTestScene( );

            var saving = QueueSaveDuringHomeAutosave( time, panel, session, ( ) => panel.SaveDrawingAsync( saveAs: true ) );
            if ( replaceDrawing )
            {
                session.Restore( Session.Create( "Replacement" ), hasChanges: true );
            }

            await saving;

            if ( replaceDrawing )
            {
                Assert.False( File.Exists( destination ) );
                Assert.True( session.HasChanges );
                Assert.Equal( "Replacement", session.Snapshot.Info.Name );
                Assert.Empty( session.Snapshot.Document.Active.Shapes );
            }
            else
            {
                AssertActiveDrawing( panel, session, destination, 3 );
            }

            var copy = Assert.Single( Directory.GetFiles( directory.Root, HomeConflictPattern ) );
            AssertAutosavedCopy( copy );
        }
        finally
        {
            await panel.CloseRecoveryAsync( );
        }
    }

    private static void AssertAutosavedCopy( string path )
    {
        using var store = new SessionStore( path );
        using var saved = store.Load( ).Value;

        Assert.NotNull( saved );
        Assert.Equal( 2, saved.Session.Document.Active.Shapes.Length );
    }

    private static Task QueueSaveDuringHomeAutosave( ReadinessTestTime time, PreviewPanel panel, PreviewSession session, Func<Task> save )
    {
        // Keep the first write pending until the second request has joined the queue.
        IPreviewRecoveryHost host = panel;
        using var lease = NativeFiles.TryLock( host.SessionFiles.DefaultPath + PathNames.Lock );
        Assert.NotNull( lease );

        var autosave = AutosaveAsync( time, panel );
        Assert.False( autosave.IsCompleted );
        session.AddTestScene( );
        var queued = save( );
        Assert.False( queued.IsCompleted, QueueState( host, queued, autosave ) );

        return Task.WhenAll( autosave, queued );
    }

    // A save that finished first was not queued: on Windows the default drawing has no file name, so Save drawing asks for one.
    private static string QueueState( IPreviewRecoveryHost host, Task queued, Task autosave ) =>
        $"The save finished first: drawing path {host.DrawingPath ?? "none"}, save {queued.Status}, autosave {autosave.Status}.";

    internal static Task SaveAsync( PreviewPanel panel, PreviewSession session, bool saveSession )
    {
        if ( !saveSession )
        {
            return panel.SaveDrawingAsync( );
        }

        session.Execute( CommandNames.SaveSession );

        return panel.SessionWork;
    }

    private static Task AutosaveAsync( ReadinessTestTime time, PreviewPanel panel )
    {
        const int BeyondAutosaveIntervalMilliseconds = 31_000;

        time.Advance( BeyondAutosaveIntervalMilliseconds );
        Assert.True( panel.CheckSessionAutosave( ) );

        return panel.SessionWork;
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
