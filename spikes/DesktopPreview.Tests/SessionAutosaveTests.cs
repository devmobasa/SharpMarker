using System.Diagnostics;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using SharpMarker.Config;
using SharpMarker.Config.Storage;
using SharpMarker.Interaction;
using SharpMarker.Services.Persistence;

namespace SharpMarker.DesktopPreview.Tests;

public sealed class SessionAutosaveTests
{
    [AvaloniaTheory]
    [InlineData( false, 2 )]
    [InlineData( true, 0 )]
    public async Task DisabledAutomaticSavingDoesNotUpdateTheNamedFile( bool save, int seconds )
    {
        using var host = new AutosaveHost( );
        await host.InitializeAsync( );
        host.Configure( save, seconds );
        var before = File.ReadAllBytes( host.Path );
        host.Session.AddTestScene( );
        host.Time.Advance( 30_000 );
        host.Panel.CheckSessionAutosave( );
        await host.Panel.SessionWork;

        Assert.Equal( before, File.ReadAllBytes( host.Path ) );
        await host.Panel.CloseRecoveryAsync( );
    }

    [AvaloniaFact]
    public async Task IntervalAutosaveDefersDuringContactThenPersistsTheCommittedSnapshot( )
    {
        using var host = new AutosaveHost( );
        await host.InitializeAsync( );
        host.Configure( true, 2 );
        host.Session.AddTestScene( );
        host.Session.Execute( CommandNames.EnterRectangleMode );
        host.Session.Handle( new PointerButton( host.Session.Now, new( 400, 350 ), MouseButton.Left, true, Modifiers.None ) );
        host.Time.Advance( 2000 );
        host.Panel.CheckSessionAutosave( );
        await host.Panel.SessionWork;
        Assert.True( host.Session.HasChanges );

        host.Session.CancelInput( );
        host.Panel.CheckSessionAutosave( );
        await host.Panel.SessionWork;
        Assert.False( host.Session.HasChanges );
        using var store = new SessionStore( host.Path );
        var loaded = store.Load( );
        using var value = loaded.Value;
        Assert.Equal( 2, value!.Session.Document.Active.Shapes.Length );
        await host.Panel.CloseRecoveryAsync( );
    }

    [AvaloniaFact]
    public async Task ADueSaveHeldBackByAGestureRunsOnItsOwnOnceTheGestureEndsWithoutAnEdit( )
    {
        using var host = new AutosaveHost( );
        await host.InitializeAsync( );
        host.Configure( true, 2, SessionLimits.MinimumAutosaveTimingMs );
        var before = File.ReadAllBytes( host.Path );
        var work = host.Panel.SessionWork;

        host.Session.AddTestScene( );
        host.Session.Execute( CommandNames.EnterRectangleMode );
        host.Session.Handle( new PointerButton( host.Session.Now, new( 400, 350 ), MouseButton.Left, true, Modifiers.None ) );
        host.Time.Advance( 2000 );

        // Check the due save while the press still holds it back, even if the timer has yet to run.
        await RunDispatcherAsync( TimeSpan.FromMilliseconds( SessionLimits.MinimumAutosaveTimingMs + 300 ), ( ) => false );
        var pending = host.Panel.CheckSessionAutosave( );

        Assert.True( pending );
        Assert.True( host.Session.HasChanges );
        Assert.Same( work, host.Panel.SessionWork );
        Assert.Equal( before, File.ReadAllBytes( host.Path ) );

        host.Session.CancelInput( );
        await RunDispatcherAsync( TimeSpan.FromSeconds( 5 ), ( ) => !host.Session.HasChanges );
        await host.Panel.SessionWork;
        Assert.False( host.Session.HasChanges );
        using var store = new SessionStore( host.Path );
        var loaded = store.Load( );
        using var value = loaded.Value;
        Assert.Equal( 2, value!.Session.Document.Active.Shapes.Length );
        await host.Panel.CloseRecoveryAsync( );
    }

    [AvaloniaFact]
    public async Task FailedAutomaticSaveWaitsForTheConfiguredBackoff( )
    {
        using var host = new AutosaveHost( );
        await host.InitializeAsync( );
        host.Configure( true, 2 );
        host.Session.AddTestScene( );
        using ( var lease = NativeFiles.TryLock( host.Path + ".lock" ) )
        {
            Assert.NotNull( lease );
            host.Time.Advance( 2000 );
            host.Panel.CheckSessionAutosave( );
            await host.Panel.SessionWork;
        }

        Assert.True( host.Session.HasChanges );
        host.Time.Advance( 2000 );
        host.Panel.CheckSessionAutosave( );
        await host.Panel.SessionWork;
        Assert.True( host.Session.HasChanges );
        host.Time.Advance( 3000 );
        host.Panel.CheckSessionAutosave( );
        await host.Panel.SessionWork;
        Assert.False( host.Session.HasChanges );
        await host.Panel.CloseRecoveryAsync( );
    }

    [AvaloniaFact]
    public async Task AnUnchangedUntitledDrawingIsNotSavedAgainOnEveryTimerTick( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var time = new ReadinessTestTime( );
        var session = new PreviewSession( time );
        using var panel = PanelTestFactory.Create( true, ( ) => { }, session, settingsPath: directory.File( "settings.json" ) );
        panel.Show( );
        await panel.InitializeRecoveryAsync( );
        var config = PreviewProfile.DefaultConfig;
        session.ApplyPreferences( PreviewPreferences.Defaults with { Authored = config with { Session = config.Session with { AutosaveSeconds = 2 } } } );
        time.Advance( 2000 );
        panel.CheckSessionAutosave( );
        await panel.SessionWork;
        var path = directory.File( "default.wayscriber" );
        var first = File.ReadAllBytes( path );

        time.Advance( 2000 );
        panel.CheckSessionAutosave( );
        await panel.SessionWork;

        Assert.True( session.HasChanges );
        Assert.Equal( first, File.ReadAllBytes( path ) );
        await panel.CloseRecoveryAsync( );
    }

    /// <summary>Runs the dispatcher, its timers included, until the condition holds or the time is up.</summary>
    private static async Task RunDispatcherAsync( TimeSpan limit, Func<bool> done )
    {
        var started = Stopwatch.GetTimestamp( );
        while ( !done( ) && Stopwatch.GetElapsedTime( started ) < limit )
        {
            Dispatcher.UIThread.RunJobs( );
            await Task.Delay( 25, TestContext.Current.CancellationToken );
        }
    }

    private sealed class AutosaveHost : IDisposable
    {
        private readonly PreviewTemporaryDirectory _directory = new( );

        internal ReadinessTestTime Time { get; } = new( );

        internal PreviewSession Session { get; }

        internal PreviewPanel Panel { get; }

        internal string Path => _directory.File( "Auto.wayscriber" );

        internal AutosaveHost( )
        {
            Session = new( Time );
            Panel = PanelTestFactory.Create( true, ( ) => { }, Session,
                new SessionFeatureTests.SessionDialogs { SavePath = Path }, _directory.File( "settings.json" ) );
        }

        internal async Task InitializeAsync( )
        {
            Panel.Show( );
            await Panel.InitializeRecoveryAsync( );

            // Recovery hides the sample overlay. Deliver its queued deactivation before a test can start a gesture.
            Dispatcher.UIThread.RunJobs( );

            Session.Execute( CommandNames.ClearCanvas );
            Session.AddTestScene( );
            await Panel.SaveDrawingAsync( );
        }

        internal void Configure( bool save, int seconds, int idleMs = SessionLimits.DefaultAutosaveIdleMs )
        {
            var config = PreviewProfile.DefaultConfig;
            var preferences = config with { Session = config.Session with { Save = save, AutosaveSeconds = seconds, AutosaveIdleMs = idleMs } };
            Session.ApplyPreferences( PreviewPreferences.Defaults with { Authored = preferences } );
        }

        public void Dispose( )
        {
            Panel.Dispose( );
            Panel.Close( );
            _directory.Dispose( );
        }
    }
}
