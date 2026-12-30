using System.Globalization;
using System.Text.RegularExpressions;
using Avalonia.Headless.XUnit;
using Wayscriber.Config;
using Wayscriber.Config.Storage;
using Wayscriber.Domain;
using Wayscriber.Interaction;
using Wayscriber.Services.Persistence;
using Wayscriber.TestSupport;

namespace Wayscriber.Desktop.Tests;

/// <summary>
/// Cards shown when a session opens from its backup or cannot be opened, and recovery checkpoint retention when a save fails.
/// </summary>
public sealed class SessionPersistenceNoticeTests
{
    private static readonly DateTimeOffset FirstSaveUtc = new( 2026, 11, 14, 15, 30, 0, TimeSpan.Zero );

    [AvaloniaFact]
    public async Task StartingFromABackupShowsTheBackupCard( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        LoseNewerSave( directory.File( "default.wayscriber" ), damaged: true );
        using var session = new PreviewSession( );
        using var panel = PanelTestFactory.Create( true, ( ) => { }, session, settingsPath: directory.File( "settings.json" ), windowedSample: false );
        try
        {
            await panel.InitializeRecoveryAsync( );

            AssertBackupCard( session, damaged: true );
        }
        finally
        {
            await panel.CloseRecoveryAsync( );
        }
    }

    [AvaloniaFact]
    public async Task OpeningABackupShowsTheBackupCardAndOpeningASoundFileRemovesIt( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var damaged = directory.File( "Lecture.wayscriber" );
        var sound = directory.File( "Sound.wayscriber" );
        LoseNewerSave( damaged, damaged: true );
        using ( var store = new SessionStore( sound ) )
        {
            using var saved = store.Save( Session.Create( ), 0 ).Value;
            Assert.NotNull( saved );
        }

        var dialogs = new SessionFeatureTests.SessionDialogs { OpenPath = damaged };
        using var session = new PreviewSession( );
        using var panel = PanelTestFactory.Create( true, ( ) => { }, session, dialogs, directory.File( "settings.json" ), windowedSample: false );
        try
        {
            await panel.InitializeRecoveryAsync( );
            await panel.OpenDrawingAsync( );

            AssertBackupCard( session, damaged: true );

            dialogs.OpenPath = sound;
            await panel.OpenDrawingAsync( );

            Assert.DoesNotContain( "Opened the backup", RenderedText( session ), StringComparison.Ordinal );
        }
        finally
        {
            await panel.CloseRecoveryAsync( );
        }
    }

    [AvaloniaFact]
    public async Task StartingWithAnUnreadableDefaultFileShowsTheUnopenedCard( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var defaultPath = directory.File( "default.wayscriber" );
        WriteNewerSchema( defaultPath );
        var before = File.ReadAllBytes( defaultPath );
        using var session = new PreviewSession( );
        using var panel = PanelTestFactory.Create( true, ( ) => { }, session, settingsPath: directory.File( "settings.json" ), windowedSample: false );
        try
        {
            await panel.InitializeRecoveryAsync( );

            AssertUnopenedCard( session, "default.wayscriber" );
            Assert.Equal( before, File.ReadAllBytes( defaultPath ) );
        }
        finally
        {
            await panel.CloseRecoveryAsync( );
        }
    }

    [AvaloniaFact]
    public async Task StartingWithAnUnreadableDefaultStartsANewSessionThatSavesCleanlyOnQuit( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var defaultPath = directory.File( "default.wayscriber" );
        WriteNewerSchema( defaultPath );
        var before = File.ReadAllBytes( defaultPath );
        var quits = 0;
        using var session = new PreviewSession( );
        using var panel = PanelTestFactory.Create( true, ( ) => quits++, session, settingsPath: directory.File( "settings.json" ), windowedSample: false );
        await panel.InitializeRecoveryAsync( );
        AssertUnopenedCard( session, "default.wayscriber" );

        session.AddTestScene( );
        await panel.RequestQuitAsync( );

        Assert.Equal( 1, quits );
        Assert.Equal( before, File.ReadAllBytes( defaultPath ) );
        Assert.Empty( Directory.GetFiles( directory.Root, "*.recovery-*.wayscriber" ) );

        var paths = AppPaths.ForProfile( directory.Root );
        var created = Assert.Single( Directory.GetFiles( paths.SessionsDirectory, "*.wayscriber" ) );
        using var store = new SessionStore( created );
        var loaded = store.Load( allowMissingImages: true );
        using var stored = loaded.Value;
        Assert.True( loaded.Success );
        Assert.NotNull( stored );
        Assert.Single( stored.Session.Document.Active.Shapes );
    }

    [AvaloniaFact]
    public async Task OpeningAnUnreadableFileReportsFailureWithoutUnopenedCardAndKeepsTheCurrentDrawing( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var broken = directory.File( "Broken.wayscriber" );
        File.WriteAllText( broken, "not json" );
        var dialogs = new SessionFeatureTests.SessionDialogs { OpenPath = broken, Decision = UnsavedDecision.Discard };
        using var session = new PreviewSession( );
        using var panel = PanelTestFactory.Create( true, ( ) => { }, session, dialogs, directory.File( "settings.json" ), windowedSample: false );
        try
        {
            await panel.InitializeRecoveryAsync( );
            session.AddTestScene( );
            var expected = session.Snapshot.Document;

            await panel.OpenDrawingAsync( );

            Assert.DoesNotContain( "a new session was started", RenderedText( session ), StringComparison.Ordinal );
            Assert.DoesNotContain( "Not opened", RenderedText( session ), StringComparison.Ordinal );
            Assert.Contains( "failed", panel.DisplayStatus, StringComparison.OrdinalIgnoreCase );
            Assert.Same( expected, session.Snapshot.Document );
        }
        finally
        {
            await panel.CloseRecoveryAsync( );
        }
    }

    [AvaloniaFact]
    public async Task AFailedFinalSaveWritesARecoveryCopyHoldingTheLatestInk( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var path = directory.File( "Locked.wayscriber" );
        var dialogs = new SessionFeatureTests.SessionDialogs { SavePath = path };
        var time = new ReadinessTestTime( );
        var quits = 0;
        using var session = new PreviewSession( new PreviewSessionServices { Time = time } );
        using var panel = PanelTestFactory.Create( true, ( ) => quits++, session, dialogs, directory.File( "settings.json" ), windowedSample: false,
            files: FastLocks.Operations );
        await panel.InitializeRecoveryAsync( );
        session.AddTestScene( );
        await panel.SaveDrawingAsync( );
        Assert.False( session.HasChanges );

        session.AddTestScene( );
        var latestShapes = session.Snapshot.Document.Active.Shapes
            .Select( shape => shape.Id )
            .ToArray( );

        Assert.Equal( 2, latestShapes.Length );

        using ( var lease = NativeFiles.TryLock( path + PathNames.Lock ) )
        {
            Assert.NotNull( lease );
            await panel.RequestQuitAsync( );
        }

        Assert.Equal( 1, quits );
        var recoveryCopy = Assert.Single( Directory.GetFiles( directory.Root, "*.recovery-*.wayscriber" ) );
        using var store = new SessionStore( recoveryCopy );
        var loaded = store.Load( allowMissingImages: true );
        using var stored = loaded.Value;
        Assert.True( loaded.Success );
        Assert.NotNull( stored );
        Assert.Equal( latestShapes, stored.Session.Document.Active.Shapes
            .Select( shape => shape.Id )
            .ToArray( ) );
    }

    private static string RenderedText( PreviewSession session ) => string.Join( " ", session.Controller
        .Build( )
        .Where( node => node.Payload is WidgetVisual )
        .Select( node => (( WidgetVisual ) node.Payload).Label ) );

    private static void AssertBackupCard( PreviewSession session, bool damaged )
    {
        var text = RenderedText( session );
        var saved = FirstSaveUtc.ToLocalTime( ).ToString( "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture );

        Assert.Contains( $"Opened the backup saved {saved}", text, StringComparison.Ordinal );
        Assert.Contains( damaged ? "The newer file could not be read" : "The newer file was missing", text, StringComparison.Ordinal );
        Assert.Equal( damaged, text.Contains( ".wayscriber.damaged-", StringComparison.Ordinal ) );
    }

    private static void AssertUnopenedCard( PreviewSession session, string fileName )
    {
        var text = RenderedText( session );

        Assert.Contains( fileName, text, StringComparison.Ordinal );
        Assert.Contains( "Not opened", text, StringComparison.Ordinal );
    }

    private static void LoseNewerSave( string path, bool damaged )
    {
        var time = new ManualTimeProvider( utcNow: FirstSaveUtc );
        using ( var store = new SessionStore( path, time: time ) )
        {
            using var first = store.Save( Session.Create( ), 0 ).Value!;
            time.Advance( TimeSpan.FromHours( 1 ) );
            using var second = store.Save( first.Session, first.Revision ).Value;
            Assert.NotNull( second );
        }

        if ( damaged )
        {
            File.WriteAllText( path, "damaged" );
        }
        else
        {
            File.Delete( path );
        }
    }

    private static void WriteNewerSchema( string path )
    {
        using ( var store = new SessionStore( path ) )
        {
            Assert.True( store.Save( Session.Create( ), 0 ).Success );
        }

        var newer = Regex.Replace( File.ReadAllText( path ), "\"schemaVersion\"\\s*:\\s*\\d+", "\"schemaVersion\":99" );
        File.WriteAllText( path, newer );
    }
}
