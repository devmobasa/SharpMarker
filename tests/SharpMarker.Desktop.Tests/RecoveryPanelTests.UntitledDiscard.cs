using Avalonia.Headless.XUnit;
using SharpMarker.Config;
using SharpMarker.Interaction;
using SharpMarker.Services.Persistence;

namespace SharpMarker.Desktop.Tests;

public sealed partial class RecoveryPanelTests
{
    [AvaloniaFact]
    public async Task DiscardedUntitledDrawingDoesNotReopenFromAutosave( )
    {
        Assert.SkipWhen( OperatingSystem.IsWindows( ), "This test exercises non-Windows recovery." );

        using var directory = new PreviewTemporaryDirectory( );
        var settings = directory.File( "settings.json" );

        await DiscardUntitledAutosaveAsync( settings );

        await AssertUntitledAfterRelaunchAsync( settings, replaceAutosaves: false );
        await AssertUntitledAfterRelaunchAsync( settings, replaceAutosaves: true );
        await AssertUntitledAfterRelaunchAsync( settings, replaceAutosaves: false );
    }

    [AvaloniaFact]
    public async Task RestoreOffAfterDiscardPreservesTheMarkerAndSavedFiles( )
    {
        Assert.SkipWhen( OperatingSystem.IsWindows( ), "This test exercises non-Windows recovery." );

        using var directory = new PreviewTemporaryDirectory( );
        var settings = directory.File( "settings.json" );
        var defaultPath = await DiscardUntitledAutosaveAsync( settings );
        var saved = File.ReadAllBytes( defaultPath );
        var backupPath = defaultPath + SharpMarker.Services.StorageNames.BackupSuffix;
        var damagedBackup = "{interrupted"u8.ToArray( );
        File.WriteAllBytes( backupPath, damagedBackup );

        var config = PreviewProfile.DefaultConfig;
        var profile = new PreviewProfile( directory.Root );
        profile.PrepareConfig( config with { Session = config.Session with { RestoreOnStart = false } } )( );

        var quits = 0;
        using var restored = new PreviewSession( );
        var reopened = PanelTestFactory.Create( windowed: true, ( ) => quits++, restored, settingsPath: settings, windowedSample: false );
        IPreviewRecoveryHost host = reopened;

        try
        {
            await reopened.InitializeRecoveryAsync( );

            Assert.Empty( restored.Snapshot.Document.Active.Shapes );
            Assert.False( restored.HasChanges );
            Assert.Null( host.DrawingPath );
            Assert.StartsWith( "Untitled drawing", reopened.DrawingStatus );
            Assert.Equal( "Automatic recovery is ready.", host.RecoveryStatus );

            using ( var lease = SessionStore.TryAcquireOwnership( defaultPath ) )
            {
                Assert.NotNull( lease );
            }

            await reopened.RequestQuitAsync( );

            Assert.Equal( 1, quits );
            Assert.Equal( saved, File.ReadAllBytes( defaultPath ) );
            Assert.Equal( damagedBackup, File.ReadAllBytes( backupPath ) );
        }
        finally
        {
            await reopened.CloseRecoveryAsync( );
            reopened.Dispose( );
            reopened.Close( );
        }

        new PreviewProfile( directory.Root ).PrepareConfig( config )( );

        await AssertUntitledAfterRelaunchAsync( settings, replaceAutosaves: false );
    }

    private static async Task<string> DiscardUntitledAutosaveAsync( string settings )
    {
        var time = new ReadinessTestTime( );
        using var session = new PreviewSession( new PreviewSessionServices { Time = time } );
        var dialogs = new RecoveryDialogs { Decision = UnsavedDecision.Discard };
        var quits = 0;
        var panel = PanelTestFactory.Create( windowed: true, ( ) => quits++, session, dialogs, settings, windowedSample: false );

        try
        {
            await panel.InitializeRecoveryAsync( );
            session.AddTestScene( );

            await RunSessionAutosaveAsync( panel, time );

            AssertUntitledAutosave( panel, session, expectedShapes: 1 );
            var defaultPath = (( IPreviewRecoveryHost ) panel).SessionFiles.DefaultPath;

            await panel.RequestQuitAsync( );

            Assert.Equal( 1, quits );

            return defaultPath;
        }
        finally
        {
            await panel.CloseRecoveryAsync( );
            panel.Dispose( );
            await panel.SettingsSaved;
            panel.Close( );
        }
    }

    private static async Task AssertUntitledAfterRelaunchAsync( string settings, bool replaceAutosaves )
    {
        var quits = 0;
        var time = new ReadinessTestTime( );
        using var restored = new PreviewSession( new PreviewSessionServices { Time = time } );
        var dialogs = new RecoveryDialogs { Decision = UnsavedDecision.Discard };
        var reopened = PanelTestFactory.Create( windowed: true, ( ) => quits++, restored, dialogs, settings, windowedSample: false );

        try
        {
            await reopened.InitializeRecoveryAsync( );

            Assert.Empty( restored.Snapshot.Document.Active.Shapes );
            Assert.False( restored.HasChanges );
            Assert.Null( (( IPreviewRecoveryHost ) reopened).DrawingPath );
            Assert.StartsWith( "Untitled drawing", reopened.DrawingStatus );
            Assert.Equal( "Automatic recovery is ready.", (( IPreviewRecoveryHost ) reopened).RecoveryStatus );

            if ( replaceAutosaves )
            {
                await AssertReplacementAutosavesAsync( reopened, restored, time );
            }

            await reopened.RequestQuitAsync( );

            Assert.Equal( 1, quits );
        }
        finally
        {
            await reopened.CloseRecoveryAsync( );
            reopened.Dispose( );
            await reopened.SettingsSaved;
            reopened.Close( );
        }
    }

    private static async Task AssertReplacementAutosavesAsync( PreviewPanel panel, PreviewSession session, ReadinessTestTime time )
    {
        session.AddTestScene( );

        await RunSessionAutosaveAsync( panel, time );

        AssertUntitledAutosave( panel, session, expectedShapes: 1 );

        session.AddTestScene( );

        await RunSessionAutosaveAsync( panel, time );

        AssertUntitledAutosave( panel, session, expectedShapes: 2 );
    }

    private static async Task RunSessionAutosaveAsync( PreviewPanel panel, ReadinessTestTime time )
    {
        time.Advance( ( int ) TimeSpan.FromSeconds( SessionLimits.DefaultAutosaveSeconds ).TotalMilliseconds );
        panel.CheckSessionAutosave( );

        await panel.SessionWork;
    }

    private static void AssertUntitledAutosave( PreviewPanel panel, PreviewSession session, int expectedShapes )
    {
        var host = ( IPreviewRecoveryHost ) panel;
        var defaultPath = host.SessionFiles.DefaultPath;
        var drawings = Directory.GetFiles( Path.GetDirectoryName( defaultPath )!, $"*{PathNames.SessionExtension}" );
        var shapes = SavedDrawings.Load( defaultPath ).Document.Active.Shapes;

        Assert.Equal( defaultPath, Assert.Single( drawings ) );
        Assert.Equal( expectedShapes, shapes.Length );
        Assert.Equal( session.Snapshot.Document.Active.Shapes, shapes );
        Assert.Null( host.DrawingPath );
        Assert.True( session.HasChanges );
    }

    [AvaloniaFact]
    public async Task DiscardingAnUntitledDrawingLeavesNoInkInEitherRecoveryCopy( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        using var session = new PreviewSession( );
        var dialogs = new RecoveryDialogs { Decision = UnsavedDecision.Discard };
        var panel = PanelTestFactory.Create( windowed: true, ( ) => { }, session, dialogs, directory.File( "settings.json" ) );

        try
        {
            panel.Show( );
            EditingTestHost.Pump( );
            await panel.InitializeRecoveryAsync( );
            var defaultPath = (( IPreviewRecoveryHost ) panel).SessionFiles.DefaultPath;

            Assert.True( await panel.FlushRecoveryAsync( ) );

            await panel.RequestQuitAsync( );

            foreach ( var name in new[] { "recovery.json", "recovery.backup.json" } )
            {
                var recovered = PreviewRecoveryCodec.Decode( File.ReadAllBytes( directory.File( name ) ) );
                Assert.Empty( recovered.Drawing.Document.Active.Shapes );
                Assert.False( recovered.HasChanges );
                Assert.Equal( defaultPath, recovered.FilePath, ignoreCase: OperatingSystem.IsWindows( ) );
                Assert.True( recovered.IsDefault );
                Assert.True( recovered.Discarded );
            }
        }
        finally
        {
            await panel.CloseRecoveryAsync( );
            panel.Dispose( );
            panel.Close( );
        }
    }
}
