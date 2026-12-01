using System.Reflection;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Services.Persistence;
using static SharpMarker.DesktopPreview.Tests.WindowsSessionFixture;

namespace SharpMarker.DesktopPreview.Tests;

/// <summary>The Windows start while another instance owns the recovery lease or the default session file.</summary>
public sealed class WindowsRecoveryLeaseTests
{
    [AvaloniaFact]
    [Trait( "Category", "Windows" )]
    public async Task AReleasedRecoveryLeaseRestartsAutosaveWithoutReplacingTheCurrentDrawing( )
    {
        Assert.SkipUnless( OperatingSystem.IsWindows( ), "This test exercises Windows behaviour." );

        using var directory = new PreviewTemporaryDirectory( );
        SaveConfiguration( directory, new( ) { AutosaveIdleMs = 1000 } );
        using var previous = new PreviewSession( );
        previous.AddTestScene( );
        await using var lease = PreviewRecoveryStore.Open( directory.Root );
        lease.Load( );
        await lease.SaveAsync( new( 1, previous.Snapshot, null, HasChanges: true ) );

        var time = new ReadinessTestTime( );
        using var session = new PreviewSession( time );
        using var panel = Panel( directory, session );
        try
        {
            await panel.InitializeRecoveryAsync( );
            Assert.Empty( session.Snapshot.Document.Active.Shapes );
            session.AddTestScene( );
            var current = session.Snapshot;
            Assert.False( panel.CheckSessionAutosave( ) );
            await lease.DisposeAsync( );

            var path = AppPaths.ForProfile( directory.Root ).DefaultSession;
            using var deadline = new CancellationTokenSource( TimeSpan.FromSeconds( 8 ) );
            while ( !File.Exists( path ) )
            {
                time.Advance( 1000 );
                panel.CheckSessionAutosave( );
                await panel.SessionWork;
                await Task.Delay( 25, deadline.Token );
            }

            Assert.Equal( current.Info.Id, session.Snapshot.Info.Id );
            Assert.True( await panel.FlushRecoveryAsync( ) );
            var raw = PreviewRecoveryCodec.Decode( File.ReadAllBytes( directory.File( PreviewRecoveryStore.PrimaryFile ) ) );
            Assert.Equal( current.Info.Id, raw.Drawing.Info.Id );
            Assert.Single( Directory.GetFiles( directory.Root, "*.recovery-*.wayscriber" ) );
        }
        finally
        {
            await panel.CloseRecoveryAsync( );
        }
    }

    [AvaloniaFact]
    [Trait( "Category", "Windows" )]
    public async Task AnOwnedNamedDrawingCanAutosaveWhileRecoveryWaitsForTheLease( )
    {
        Assert.SkipUnless( OperatingSystem.IsWindows( ), "This test exercises Windows behaviour." );

        using var directory = new PreviewTemporaryDirectory( );
        SaveConfiguration( directory, new( ) { AutosaveIdleMs = 1000 } );
        await using var lease = PreviewRecoveryStore.Open( directory.Root );
        lease.Load( );

        var path = directory.File( "Named.wayscriber" );
        var dialogs = new SessionFeatureTests.SessionDialogs { SavePath = path };
        var time = new ReadinessTestTime( );
        var retries = new ReadinessTestTime( );
        using var session = new PreviewSession( time );
        using var panel = Panel( directory, session, dialogs, retries );
        await panel.InitializeRecoveryAsync( );
        Assert.Equal( 1, retries.ActiveTimers );
        var recovery = RecoveryOf( panel );
        var opens = 0;
        recovery.OpeningStore = ( ) => opens++;

        // The positive control: while the panel is live, a retry tick tries to open the store, which the held lease refuses.
        retries.Advance( FirstRetryMilliseconds );
        Dispatcher.UIThread.RunJobs( );
        await recovery.LeaseRetry;
        Assert.Equal( 1, opens );
        Assert.Equal( RecoveryStart.AwaitingLease, recovery.Start );
        Assert.Equal( 1, retries.ActiveTimers );
        var pendingRetry = retries.CaptureDeadlineCallback( );
        session.AddTestScene( );
        await panel.SaveDrawingAsync( );
        session.AddTestScene( );
        time.Advance( 1000 );
        panel.CheckSessionAutosave( );
        await panel.SessionWork;

        using var saved = new SessionStore( path );
        using var drawing = saved.ReadVerified( ).Value;
        Assert.NotNull( drawing );
        Assert.Equal( 2, drawing.Session.Document.Active.Shapes.Length );
        Assert.False( session.HasChanges );
        await panel.RequestQuitAsync( );
        Assert.Equal( 0, retries.ActiveTimers );
        await lease.DisposeAsync( );

        // The retry that was pending at Quit runs now, as a tick queued before its timer stopped would, while nobody holds the lease. Its
        // whole work is awaited, so an open it should not attempt cannot finish after the checks.
        opens = 0;
        pendingRetry( );
        Dispatcher.UIThread.RunJobs( );
        await recovery.LeaseRetry;
        Assert.Equal( 0, opens );
        Assert.Equal( 0, retries.ActiveTimers );
        using var released = SharpMarker.Config.Storage.NativeFiles.TryLockOnce( directory.File( "recovery.lock" ) );
        Assert.NotNull( released );
    }

    /// <summary>The panel's recovery, which the panel keeps private; its open attempts and lease retries are what these tests observe.</summary>
    private static PreviewRecovery RecoveryOf( PreviewPanel panel )
    {
        var field = typeof( PreviewPanel ).GetField( RecoveryField, BindingFlags.Instance | BindingFlags.NonPublic );
        Assert.NotNull( field );

        return Assert.IsType<PreviewRecovery>( field.GetValue( panel ) );
    }

    private const string RecoveryField = "_recovery";

    /// <summary>The first lease retry waits one second.</summary>
    private const int FirstRetryMilliseconds = 1000;

    [AvaloniaFact]
    [Trait( "Category", "WindowsKnownFailure" )]
    [Trait( "Category", "Windows" )]
    public async Task DefaultOwnershipWaitRejectsItsCaseAliasButAllowsADistinctNamedSave( )
    {
        Assert.SkipUnless( OperatingSystem.IsWindows( ), "This test exercises Windows behaviour." );

        using var directory = new PreviewTemporaryDirectory( );
        var custom = directory.File( "Working.wayscriber" );
        var named = directory.File( "Named.wayscriber" );
        SaveConfiguration( directory, new( ) { Path = custom, AutosaveIdleMs = 1000 } );
        SaveDrawing( custom, Session.Create( ) );
        var original = File.ReadAllBytes( custom );
        using var lease = SessionStore.TryAcquireOwnership( custom );
        Assert.NotNull( lease );

        var dialogs = new SessionFeatureTests.SessionDialogs { SavePath = directory.File( "working.WAYSCRIBER" ) };
        var time = new ReadinessTestTime( );
        using var session = new PreviewSession( time );
        using var panel = Panel( directory, session, dialogs );
        try
        {
            await panel.InitializeRecoveryAsync( );
            session.AddTestScene( );
            await panel.SaveDrawingAsync( saveAs: true );
            Assert.Equal( original, File.ReadAllBytes( custom ) );
            Assert.True( session.HasChanges );
            dialogs.SavePath = named;
            await panel.SaveDrawingAsync( saveAs: true );
            session.AddTestScene( );
            time.Advance( 1000 );
            panel.CheckSessionAutosave( );
            await panel.SessionWork;

            using var saved = new SessionStore( named );
            using var current = saved.ReadVerified( ).Value;
            Assert.NotNull( current );
            Assert.Equal( 2, current.Session.Document.Active.Shapes.Length );
            Assert.Equal( original, File.ReadAllBytes( custom ) );
        }
        finally
        {
            await panel.CloseRecoveryAsync( );
        }
    }
}
