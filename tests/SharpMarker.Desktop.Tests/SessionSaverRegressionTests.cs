using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using SharpMarker.Config;
using SharpMarker.Config.Storage;
using SharpMarker.Domain;
using SharpMarker.Interaction;
using SharpMarker.Services.Persistence;

namespace SharpMarker.Desktop.Tests;

/// <summary>Regression tests for shared session saving, recovery asset retention, failure feedback, and named-session ownership.</summary>
public sealed class SessionSaverRegressionTests
{
    private static async Task ShutdownWithUntitledImageAsync( string settings )
    {
        var time = new ReadinessTestTime( );
        using var session = new PreviewSession( new PreviewSessionServices { Time = time } );
        using var panel = PanelTestFactory.Create( true, ( ) => { }, session, settingsPath: settings, windowedSample: false );
        await panel.InitializeRecoveryAsync( );
        ImageFeatureTests.ImportScene( session );
        await panel.RequestQuitAsync( );
    }

    private static (bool Success, int RetainedAssets, int MissingAssets) ReadStoredAssets( string path )
    {
        using var store = new SessionStore( path );
        var loaded = store.Load( allowMissingImages: true );
        using var value = loaded.Value;

        return (loaded.Success, value?.RetainedAssets.Count ?? 0, value?.MissingAssets.Count ?? 0);
    }

    [AvaloniaFact]
    public async Task RecoveredUntitledImageRemainsReadableAndSurvivesAutosave( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var settings = directory.File( "settings.json" );
        var defaultPath = directory.File( "default.wayscriber" );
        await ShutdownWithUntitledImageAsync( settings );

        var time = new ReadinessTestTime( );
        using var session = new PreviewSession( new PreviewSessionServices { Time = time } );
        using var panel = PanelTestFactory.Create( true, ( ) => { }, session, settingsPath: settings, windowedSample: false );
        try
        {
            await panel.InitializeRecoveryAsync( );
            var assetId = Assert.Single( session.Snapshot.Document.Assets ).Key;
            using ( var assets = session.CaptureAssets( session.Snapshot ) )
            {
                var bytes = assets.Read( assetId, CancellationToken.None );
                Assert.NotNull( bytes );
                Assert.True( bytes.Value.Length > 0 );
            }

            session.AddTestScene( );
            time.Advance( 120_000 );
            Assert.True( panel.CheckSessionAutosave( ) );
            await PreviewTestDispatcher.RunAsync( TimeSpan.FromSeconds( 5 ), ( ) => File.Exists( defaultPath ) && panel.SessionWork.IsCompleted );

            var details = $"exists={File.Exists( defaultPath )} hasChanges={session.HasChanges} " +
                $"notice='{session.Controller.State.Notices.Text}' " +
                $"files={string.Join( ",", Directory.GetFiles( directory.Root ).Select( Path.GetFileName ) )}";

            Assert.True( File.Exists( defaultPath ), details );
            var stored = ReadStoredAssets( defaultPath );
            Assert.True( stored.Success );
            Assert.Equal( 1, stored.RetainedAssets );
            Assert.Equal( 0, stored.MissingAssets );
        }
        finally
        {
            await panel.CloseRecoveryAsync( );
        }
    }

    [AvaloniaFact]
    public async Task RecoveredUntitledImageSurvivesSaveAs( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var settings = directory.File( "settings.json" );
        var named = directory.File( "Named.wayscriber" );
        await ShutdownWithUntitledImageAsync( settings );

        var time = new ReadinessTestTime( );
        using var session = new PreviewSession( new PreviewSessionServices { Time = time } );
        var dialogs = new SessionFeatureTests.SessionDialogs { SavePath = named };
        using var panel = PanelTestFactory.Create( true, ( ) => { }, session, dialogs, settings, windowedSample: false );
        try
        {
            await panel.InitializeRecoveryAsync( );
            await panel.SaveDrawingAsync( );

            Assert.True( File.Exists( named ) );
            Assert.False( session.HasChanges );
            var stored = ReadStoredAssets( named );
            Assert.True( stored.Success );
            Assert.Equal( 1, stored.RetainedAssets );
            Assert.Equal( 0, stored.MissingAssets );
        }
        finally
        {
            await panel.CloseRecoveryAsync( );
        }
    }

    [AvaloniaFact]
    public async Task SavedUntitledImageSurvivesSilentQuit( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var settings = directory.File( "settings.json" );
        var defaultPath = directory.File( "default.wayscriber" );
        await ShutdownWithUntitledImageAsync( settings );

        Assert.True( File.Exists( defaultPath ) );
        var stored = ReadStoredAssets( defaultPath );
        Assert.True( stored.Success );
        Assert.Equal( 1, stored.RetainedAssets );
        Assert.Equal( 0, stored.MissingAssets );
    }

    [AvaloniaFact]
    public async Task ThreeBackToBackExplicitSavesCompleteAndSubsequentAutosaveRuns( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var path = directory.File( "Auto.wayscriber" );
        var time = new ReadinessTestTime( );
        using var session = new PreviewSession( new PreviewSessionServices { Time = time } );
        var dialogs = new SessionFeatureTests.SessionDialogs { SavePath = path };
        using var panel = PanelTestFactory.Create( true, ( ) => { }, session, dialogs, directory.File( "settings.json" ) );
        try
        {
            panel.Show( );
            await panel.InitializeRecoveryAsync( );
            Dispatcher.UIThread.RunJobs( );
            session.Execute( CommandNames.ClearCanvas );
            session.AddTestScene( );
            await panel.SaveDrawingAsync( );

            session.AddTestScene( );
            session.Execute( CommandNames.SaveSession );
            session.Execute( CommandNames.SaveSession );
            session.Execute( CommandNames.SaveSession );
            await PreviewTestDispatcher.RunAsync( TimeSpan.FromSeconds( 8 ), ( ) => panel.SessionWork.IsCompleted );

            Assert.True( panel.SessionWork.IsCompleted );
            Assert.False( session.HasChanges );

            var before = File.ReadAllBytes( path );
            session.AddTestScene( );
            time.Advance( 120_000 );
            Assert.True( panel.CheckSessionAutosave( ) );
            await PreviewTestDispatcher.RunAsync( TimeSpan.FromSeconds( 5 ), ( ) => !before.SequenceEqual( File.ReadAllBytes( path ) ) );

            Assert.False( session.HasChanges );
            Assert.True( panel.SessionWork.IsCompleted );
        }
        finally
        {
            await panel.CloseRecoveryAsync( );
        }
    }

    [AvaloniaFact]
    public async Task RepeatedFailedExplicitSavesAndQuitWithSaveShowFailureInPanelStatus( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var path = directory.File( "Auto.wayscriber" );
        var time = new ReadinessTestTime( );
        using var session = new PreviewSession( new PreviewSessionServices { Time = time } );
        var dialogs = new SessionFeatureTests.SessionDialogs { SavePath = path, Decision = UnsavedDecision.Save };
        var quits = 0;
        using var panel = PanelTestFactory.Create( true, ( ) => quits++, session, dialogs, directory.File( "settings.json" ) );
        try
        {
            panel.Show( );
            await panel.InitializeRecoveryAsync( );
            Dispatcher.UIThread.RunJobs( );
            session.Execute( CommandNames.ClearCanvas );
            session.AddTestScene( );
            await panel.SaveDrawingAsync( );
            Assert.Equal( session.Controller.UiText.HostFiles.DrawingSaved, panel.DisplayStatus );

            using ( var lease = NativeFiles.TryLock( path + PathNames.Lock ) )
            {
                Assert.NotNull( lease );

                session.AddTestScene( );
                await panel.SaveDrawingAsync( );
                Assert.NotEqual( session.Controller.UiText.HostFiles.DrawingSaved, panel.DisplayStatus );
                Assert.False( string.IsNullOrWhiteSpace( panel.DisplayStatus ) );

                var firstFailure = panel.DisplayStatus;
                (( IPreviewShortcutsHost ) panel).ReportStatus( "ready" );
                session.AddTestScene( );
                await panel.SaveDrawingAsync( );
                Assert.Equal( firstFailure, panel.DisplayStatus );

                (( IPreviewShortcutsHost ) panel).ReportStatus( "ready" );
                await panel.RequestQuitAsync( );
                Assert.Equal( 1, quits );
                Assert.Single( Directory.GetFiles( directory.Root, "*.recovery-*.wayscriber" ) );
            }
        }
        finally
        {
            await panel.CloseRecoveryAsync( );
        }
    }

    [Fact]
    public void IsOwnedNamedSessionIsTrueBeforeDefaultReadyAndFalseForDefaultOrUnowned( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var namedPath = SessionStore.ResolvePath( directory.File( "Named.wayscriber" ) );
        var defaultPath = SessionStore.ResolvePath( directory.File( "default.wayscriber" ) );
        using var files = new PreviewSessionFiles( directory.Root, deferredDefault: true );

        using ( var named = new StoredSession( Session.Create( ), 0, "Named.assets", DateTimeOffset.UtcNow ) )
        {
            files.SyncActive( new( namedPath, named ), replacesDrawing: true );
        }

        Assert.False( files.DefaultReady );
        Assert.True( files.IsOwnedNamedSession( path => SessionStore.PathComparer.Equals( path, namedPath ) ) );
        Assert.False( files.IsOwnedNamedSession( _ => false ) );

        files.SetDefaultPath( defaultPath );
        Assert.True( files.IsOwnedNamedSession( path => SessionStore.PathComparer.Equals( path, namedPath ) ) );

        using ( var home = new StoredSession( Session.Create( ), 0, "default.assets", DateTimeOffset.UtcNow ) )
        {
            files.SyncActive( new( defaultPath, home ), replacesDrawing: true );
        }

        Assert.False( files.IsOwnedNamedSession( path => SessionStore.PathComparer.Equals( path, defaultPath ) ) );
    }

    [AvaloniaFact]
    public async Task RestoreOnStartOffStartsANewSessionWithoutConflictingWithExistingDefault( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var paths = AppPaths.ForProfile( directory.Root );
        using ( var original = new PreviewSession( ) )
        {
            original.AddTestScene( );
            using var store = new SessionStore( paths.DefaultSession );
            using var saved = store.Save( original.Snapshot, 0 ).Value;
            Assert.NotNull( saved );
        }

        var originalBytes = File.ReadAllBytes( paths.DefaultSession );
        var config = PreviewProfile.DefaultConfig;
        new PreviewProfile( directory.Root ).PrepareConfig( config with { Session = config.Session with { RestoreOnStart = false } } )( );

        var quits = 0;
        using var session = new PreviewSession( );
        using var panel = PanelTestFactory.Create( true, ( ) => quits++, session, settingsPath: directory.File( "settings.json" ), windowedSample: false );
        await panel.InitializeRecoveryAsync( );
        Assert.Empty( session.Snapshot.Document.Active.Shapes );

        session.AddTestScene( );
        await panel.RequestQuitAsync( );

        Assert.Equal( 1, quits );
        Assert.Equal( originalBytes, File.ReadAllBytes( paths.DefaultSession ) );
        Assert.Empty( Directory.GetFiles( directory.Root, "*.recovery-*.wayscriber" ) );

        var created = Assert.Single( Directory.GetFiles( paths.SessionsDirectory, "*.wayscriber" ) );
        Assert.DoesNotContain( "conflict", Path.GetFileName( created ), StringComparison.OrdinalIgnoreCase );
        using var createdStore = new SessionStore( created );
        var loaded = createdStore.Load( allowMissingImages: true );
        using var stored = loaded.Value;
        Assert.True( loaded.Success );
        Assert.NotNull( stored );
        Assert.Single( stored.Session.Document.Active.Shapes );
    }

    [AvaloniaFact]
    public async Task SilentQuitFromMenuBarDoesNotShowHiddenControlsPanel( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var defaultPath = directory.File( "default.wayscriber" );
        var quits = 0;
        var showedDuringQuit = false;
        using var session = new PreviewSession( );
        using var panel = PanelTestFactory.Create( true, ( ) => quits++, session, settingsPath: directory.File( "settings.json" ), windowedSample: false );
        panel.EnableMenuBar( );
        panel.Opened += ( _, _ ) => showedDuringQuit = true;
        await panel.InitializeRecoveryAsync( );
        Assert.False( panel.IsVisible );

        session.AddTestScene( );
        await panel.RequestQuitAsync( );

        Assert.Equal( 1, quits );
        Assert.False( showedDuringQuit );
        Assert.False( panel.IsVisible );
        Assert.True( File.Exists( defaultPath ) );
    }
}
