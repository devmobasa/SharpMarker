using System.Diagnostics;
using System.Text.Json;
using Avalonia.Headless.XUnit;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Services.Persistence;
using static SharpMarker.Desktop.Tests.WindowsSessionFixture;

namespace SharpMarker.Desktop.Tests;

/// <summary>The Windows start: restore, the profile it waits for, and the default session file its settings name.</summary>
public sealed class WindowsSessionStartupTests
{
    [AvaloniaFact]
    [Trait( "Category", "Windows" )]
    public async Task ExplicitSavePublishesAConflictCopyForNamedRecoveryWhileTheTimerLeavesBothPathsAlone( )
    {
        Assert.SkipUnless( OperatingSystem.IsWindows( ), "This test exercises Windows behaviour." );

        using var directory = new PreviewTemporaryDirectory( );
        var path = directory.File( "Drawing.wayscriber" );
        using ( var previous = new PreviewSession( ) )
        {
            previous.AddTestScene( );
            using var original = new SessionStore( path );
            using var saved = original.Save( previous.Snapshot, 0 ).Value;
            Assert.NotNull( saved );
            previous.AddTestScene( );
            await using var recovery = PreviewRecoveryStore.Open( directory.Root );
            recovery.Load( );
            await recovery.SaveAsync( new( 1, previous.Snapshot, path, true ) );
        }

        var originalBytes = File.ReadAllBytes( path );
        var time = new ReadinessTestTime( );
        using var session = new PreviewSession( new PreviewSessionServices { Time = time } );
        using var panel = Panel( directory, session );
        try
        {
            await panel.InitializeRecoveryAsync( );
            Assert.True( session.HasChanges );
            session.SetPassthrough( false );
            session.AddTestScene( );
            Assert.Equal( 3, session.Snapshot.Document.Active.Shapes.Length );
            time.Advance( 60_000 );
            Assert.False( panel.CheckSessionAutosave( ) );
            Assert.False( File.Exists( AppPaths.ForProfile( directory.Root ).DefaultSession ) );
            Assert.Equal( originalBytes, File.ReadAllBytes( path ) );

            session.Execute( CommandNames.SaveSession );
            await panel.SessionWork;

            Assert.False( session.HasChanges );
            Assert.Equal( originalBytes, File.ReadAllBytes( path ) );
            var conflict = Assert.Single( Directory.GetFiles( directory.Root, "Drawing (conflict*.wayscriber" ) );
            using var saved = new SessionStore( conflict );
            using var current = saved.ReadVerified( ).Value;
            Assert.NotNull( current );
            Assert.Equal( 3, current.Session.Document.Active.Shapes.Length );
        }
        finally
        {
            await panel.CloseRecoveryAsync( );
        }
    }

    [AvaloniaTheory]
    [InlineData( false, false )]
    [InlineData( true, false )]
    [InlineData( true, true )]
    [Trait( "Category", "Windows" )]
    public async Task RecoveryResumesWhenTheProfileSharingLockClears( bool outlastStartup, bool drawWhileWaiting )
    {
        Assert.SkipUnless( OperatingSystem.IsWindows( ), "This test exercises Windows behaviour." );

        using var directory = new PreviewTemporaryDirectory( );
        SaveConfiguration( directory, new( ) );
        using ( var old = new PreviewSession( ) )
        {
            old.AddTestScene( );
            await using var recovery = PreviewRecoveryStore.Open( directory.Root );
            recovery.Load( );
            await recovery.SaveAsync( new( 1, old.Snapshot, null, true ) );
        }

        using var session = new PreviewSession( );
        using var panel = Panel( directory, session );
        try
        {
            var currentId = session.Snapshot.Info.Id;
            var configPath = AppPaths.ForProfile( directory.Root ).Config;
            Task startup;
            using ( var lockFile = new FileStream( configPath, FileMode.Open, FileAccess.ReadWrite, FileShare.None ) )
            {
                startup = panel.InitializeRecoveryAsync( );
                if ( outlastStartup )
                {
                    await startup;
                }
                else
                {
                    await Task.Delay( 250, TestContext.Current.CancellationToken );
                    Assert.False( startup.IsCompleted );
                }

                Assert.Empty( session.Snapshot.Document.Active.Shapes );
                if ( drawWhileWaiting )
                {
                    session.AddTestScene( );
                }
            }

            await startup;
            if ( outlastStartup )
            {
                await panel.ReloadProfileAsync( );
                await WaitForRecoveryAsync( panel, session );
            }

            Assert.Single( session.Snapshot.Document.Active.Shapes );
            Assert.Equal( drawWhileWaiting, session.Snapshot.Info.Id == currentId );
            if ( drawWhileWaiting )
            {
                Assert.True( await panel.FlushRecoveryAsync( ) );
                Assert.Single( Directory.GetFiles( directory.Root, "*.recovery-*.wayscriber" ) );
            }
        }
        finally
        {
            await panel.CloseRecoveryAsync( );
        }
    }

    [AvaloniaFact]
    [Trait( "Category", "Windows" )]
    public async Task ProfileRecoveryLeavesTextBeingEditedIntact( )
    {
        Assert.SkipUnless( OperatingSystem.IsWindows( ), "This test exercises Windows behaviour." );

        using var directory = new PreviewTemporaryDirectory( );
        SaveConfiguration( directory, new( ) );
        using ( var old = new PreviewSession( ) )
        {
            old.AddTestScene( );
            await using var recovery = PreviewRecoveryStore.Open( directory.Root );
            recovery.Load( );
            await recovery.SaveAsync( new( 1, old.Snapshot, null, HasChanges: true ) );
        }

        using var session = new PreviewSession( );
        // Match the saved preferences so a reload can resume recovery during the text gesture.
        session.Profile.Preferences = new PreviewProfile( directory.Root ).Load( );

        using var panel = Panel( directory, session );
        const string typed = "Text entered while loading settings";
        try
        {
            var path = AppPaths.ForProfile( directory.Root ).Config;
            using ( var locked = new FileStream( path, FileMode.Open, FileAccess.ReadWrite, FileShare.None ) )
            {
                await panel.InitializeRecoveryAsync( );

                Assert.False( (( IPreviewRecoveryHost ) panel).HasProfile );

                session.Execute( CommandNames.EnterTextMode );
                session.Handle( new PointerButton( session.Now, new( 160, 450 ), MouseButton.Left, true, Modifiers.None ) );
                session.Handle( new PointerButton( session.Now, new( 160, 450 ), MouseButton.Left, false, Modifiers.None ) );
                session.Handle( new TextCommit( session.Now, typed, 0, 0 ) );

                Assert.True( session.Controller.Router.AcceptsText );
                Assert.Empty( session.Snapshot.Document.Active.Shapes );
            }

            await panel.ReloadProfileAsync( );
            await WaitForRecoveryAsync( panel, session );

            Assert.True( session.Controller.Router.AcceptsText );
            Assert.Empty( session.Snapshot.Document.Active.Shapes );

            session.Handle( new KeyEvent( session.Now, KeyCode.Enter, "", true, false, Modifiers.None ) );

            var text = Assert.IsType<TextShape>( Assert.Single( session.Snapshot.Document.Active.Shapes ) );
            Assert.Equal( typed, text.Text );

            await panel.ReloadProfileAsync( );

            Assert.True( await panel.FlushRecoveryAsync( ) );
            Assert.Single( Directory.GetFiles( directory.Root, "*.recovery-*.wayscriber" ) );
        }
        finally
        {
            await panel.CloseRecoveryAsync( );
        }
    }

    [AvaloniaFact]
    [Trait( "Category", "Windows" )]
    public async Task ProfileRecoveryDefersChangedSettingsUntilTheActiveStrokeFinishes( )
    {
        Assert.SkipUnless( OperatingSystem.IsWindows( ), "This test exercises Windows behaviour." );

        using var directory = new PreviewTemporaryDirectory( );
        const int configuredInterval = 17;
        SaveConfiguration( directory, new( ) { AutosaveSeconds = configuredInterval } );
        using ( var old = new PreviewSession( ) )
        {
            old.AddTestScene( );
            await using var recovery = PreviewRecoveryStore.Open( directory.Root );
            recovery.Load( );
            await recovery.SaveAsync( new( 1, old.Snapshot, null, HasChanges: true ) );
        }

        using var session = new PreviewSession( );
        using var panel = Panel( directory, session );
        try
        {
            var currentId = session.Snapshot.Info.Id;
            var path = AppPaths.ForProfile( directory.Root ).Config;
            using ( var locked = new FileStream( path, FileMode.Open, FileAccess.ReadWrite, FileShare.None ) )
            {
                await panel.InitializeRecoveryAsync( );
                session.Execute( CommandNames.EnterPenMode );
                session.Handle( new PointerButton( session.Now, new( 160, 450 ), MouseButton.Left, true, Modifiers.None ) );
                session.Handle( new PointerMoved( session.Now, new( 220, 510 ), PointerButtons.Left, Modifiers.None ) );
                Assert.True( session.Controller.HasGesture );
                Assert.Empty( session.Snapshot.Document.Active.Shapes );
            }

            // The reload must read the changed settings and put them off for the held stroke: a slow read times out here, within one
            // deadline that starts before the reload, rather than letting the checks below pass unchecked.
            var limit = TimeSpan.FromSeconds( DeferralTimeoutSeconds );
            var waited = Stopwatch.StartNew( );
            PreviewPreferences? deferred = null;
            TimeSpan? deferredAfter = null;

            panel.ProfileReloadDeferred += preferences =>
            {
                deferred ??= preferences;
                deferredAfter ??= waited.Elapsed;
            };

            await panel
                .ReloadProfileAsync( )
                .WaitAsync( limit, TestContext.Current.CancellationToken );

            await PreviewTestDispatcher.RunAsync( limit - waited.Elapsed, ( ) => deferred is not null );

            Assert.NotNull( deferred );
            Assert.InRange( deferredAfter!.Value, TimeSpan.Zero, limit );
            Assert.Equal( configuredInterval, deferred.Authored.Session.AutosaveSeconds );
            Assert.True( session.Controller.HasGesture );
            Assert.NotEqual( configuredInterval, session.Controller.State.Config.Session.AutosaveSeconds );

            session.Handle( new PointerButton( session.Now, new( 220, 510 ), MouseButton.Left, false, Modifiers.None ) );

            using var deadline = new CancellationTokenSource( TimeSpan.FromSeconds( 6 ) );
            while ( session.Controller.State.Config.Session.AutosaveSeconds != configuredInterval )
            {
                await Task.Delay( 25, deadline.Token );
            }

            await panel
                .InitializeRecoveryAsync( )
                .WaitAsync( limit, TestContext.Current.CancellationToken );

            Assert.Equal( currentId, session.Snapshot.Info.Id );
            Assert.IsType<StrokeShape>( Assert.Single( session.Snapshot.Document.Active.Shapes ) );

            Assert.True( await panel
                .FlushRecoveryAsync( )
                .WaitAsync( limit, TestContext.Current.CancellationToken ) );

            Assert.Single( Directory.GetFiles( directory.Root, "*.recovery-*.wayscriber" ) );
        }
        finally
        {
            await panel
                .CloseRecoveryAsync( )
                .WaitAsync( TimeSpan.FromSeconds( DeferralTimeoutSeconds ), TestContext.Current.CancellationToken );
        }
    }

    [AvaloniaFact]
    [Trait( "Category", "Windows" )]
    public async Task TheProfileAutosaveUsesConfiguredIdleTimeHistoryAndCompressionAndReopens( )
    {
        Assert.SkipUnless( OperatingSystem.IsWindows( ), "This test exercises Windows behaviour." );

        using var directory = new PreviewTemporaryDirectory( );
        var paths = AppPaths.ForProfile( directory.Root );
        SaveConfiguration( directory, new( ) { AutosaveIdleMs = 1500, PersistHistory = false, Compress = SessionCompression.On } );
        var time = new ReadinessTestTime( );
        using ( var session = new PreviewSession( new PreviewSessionServices { Time = time } ) )
        {
            using var panel = Panel( directory, session );
            try
            {
                await panel.InitializeRecoveryAsync( );
                session.AddTestScene( );
                time.Advance( 1499 );
                panel.CheckSessionAutosave( );
                Assert.False( File.Exists( paths.DefaultSession ) );

                time.Advance( 1 );
                panel.CheckSessionAutosave( );
                await panel.SessionWork;
                Assert.Equal( new byte[] { 0x1f, 0x8b }, File.ReadAllBytes( paths.DefaultSession )[..2] );
            }
            finally
            {
                await panel.CloseRecoveryAsync( );
            }
        }

        // Exercise the saved default independently of the faster crash-checkpoint timer.
        using var savedProfile = new PreviewTemporaryDirectory( );
        var savedPaths = AppPaths.ForProfile( savedProfile.Root );
        File.Copy( paths.DefaultSession, savedPaths.DefaultSession );
        using ( var source = new SessionStore( paths.DefaultSession ) )
        {
            Directory.CreateDirectory( savedProfile.File( source.DefaultAssetsDir ) );
            var marker = Path.Combine( source.DefaultAssetsDir, PathNames.Owner );
            File.Copy( directory.File( marker ), savedProfile.File( marker ) );
        }

        using var reopened = new PreviewSession( );
        using var reader = Panel( savedProfile, reopened );
        try
        {
            await reader.InitializeRecoveryAsync( );
            Assert.Single( reopened.Snapshot.Document.Active.Shapes );
            Assert.False( reopened.HasChanges );
            Assert.False( reader.IsInkVisible );
            using var store = new SessionStore( savedPaths.DefaultSession );
            using var persisted = store.ReadVerified( ).Value;
            Assert.NotNull( persisted );
            Assert.All( persisted.Session.Histories.Values, history => Assert.Empty( history.Undo ) );
        }
        finally
        {
            await reader.CloseRecoveryAsync( );
        }
    }

    [AvaloniaFact]
    [Trait( "Category", "Windows" )]
    public async Task RepairingUnreadableSettingsResolvesAnUnchangedBuiltInDefault( )
    {
        Assert.SkipUnless( OperatingSystem.IsWindows( ), "This test exercises Windows behaviour." );

        using var directory = new PreviewTemporaryDirectory( );
        var paths = AppPaths.ForProfile( directory.Root );
        SaveConfiguration( directory, new( ) );
        using var original = new PreviewSession( );
        original.AddTestScene( );
        SaveDrawing( paths.DefaultSession, original.Snapshot );
        File.WriteAllText( paths.Config, "{broken" );

        using var session = new PreviewSession( );
        using var panel = Panel( directory, session );
        try
        {
            await panel.InitializeRecoveryAsync( );
            Assert.Empty( session.Snapshot.Document.Active.Shapes );

            File.Delete( paths.Config );
            SaveConfiguration( directory, new( ) );
            await panel.ReloadProfileAsync( );

            await WaitForRecoveryAsync( panel, session );

            Assert.Equal( original.Snapshot.Info.Id, session.Snapshot.Info.Id );
            Assert.Single( session.Snapshot.Document.Active.Shapes );
        }
        finally
        {
            await panel.CloseRecoveryAsync( );
        }
    }

    [AvaloniaTheory]
    [InlineData( false )]
    [InlineData( true )]
    [Trait( "Category", "Windows" )]
    public async Task DuplicateSessionSectionsOnlyBlockRecoveryWhenThePathIsAmbiguous( bool twoPaths )
    {
        Assert.SkipUnless( OperatingSystem.IsWindows( ), "This test exercises Windows behaviour." );

        using var directory = new PreviewTemporaryDirectory( );
        var paths = AppPaths.ForProfile( directory.Root );
        var custom = directory.File( "Working.wayscriber" );
        var path = JsonSerializer.Serialize( custom );
        var first = twoPaths ? $"\"path\":{JsonSerializer.Serialize( directory.File( "Other.wayscriber" ) )}" : "\"restoreOnStart\":true";
        File.WriteAllText( paths.Config, $$"""
            {
              "session": { {{first}} },
              "session": { "path": {{path}} }
            }
            """ );
        using var previous = new PreviewSession( );
        previous.AddTestScene( );
        SaveDrawing( custom, previous.Snapshot );

        using var session = new PreviewSession( );
        using var panel = Panel( directory, session );
        try
        {
            await panel.InitializeRecoveryAsync( );

            Assert.Equal( twoPaths ? 0 : 1, session.Snapshot.Document.Active.Shapes.Length );
            Assert.Equal( !twoPaths, session.Snapshot.Info.Id == previous.Snapshot.Info.Id );
        }
        finally
        {
            await panel.CloseRecoveryAsync( );
        }
    }

    /// <summary>How long the held-stroke test waits at each step: for its reload to put the changed settings off, then for recovery.</summary>
    private const int DeferralTimeoutSeconds = 20;
}
