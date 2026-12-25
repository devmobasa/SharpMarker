using System.Text.Json;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using SharpMarker.Config;

namespace SharpMarker.Desktop.Tests;

public sealed class PanelReviewTests
{
    [AvaloniaTheory]
    [InlineData( false )]
    [InlineData( true )]
    public void ControlsKeysLeaveHiddenAndPassThroughInkUntouched( bool passThrough )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var session = new PreviewSession( );
        using var panel = PanelTestFactory.Create( true, ( ) => { }, session, settingsPath: directory.File( "settings.json" ) );
        try
        {
            panel.Show( );
            EditingTestHost.Pump( );
            session.AddTestScene( );
            session.AddTestScene( );
            session.Execute( CommandNames.EnterSelectMode );
            session.Execute( CommandNames.SelectAllObjects );
            if ( passThrough )
            {
                panel.PassThrough( );
                EditingTestHost.Pump( );
            }
            else
            {
                panel.HideOverlay( );
            }

            panel.Activate( );
            panel.Focusable = true;
            panel.Focus( );
            Assert.False( panel.IsDrawing );
            var before = session.Snapshot;
            var selected = session.Controller.State.Selection;
            Press( panel, Key.Back );
            Press( panel, Key.Z, RawInputModifiers.Meta );
            Press( panel, Key.A, RawInputModifiers.Meta );
            Press( panel, Key.Escape );
            var after = session.Snapshot;
            var history = before.Histories[before.Document.ActiveScene];
            var afterHistory = after.Histories[after.Document.ActiveScene];
            Assert.Equal( before.Document.Active.Shapes, after.Document.Active.Shapes );
            Assert.Equal( history.Undo, afterHistory.Undo );
            Assert.Equal( history.Redo, afterHistory.Redo );
            Assert.Equal( before.Tools, session.Snapshot.Tools );
            Assert.Equal( selected, session.Controller.State.Selection );
            Assert.Equal( passThrough, panel.IsInkVisible );
        }
        finally
        {
            panel.Dispose( );
            panel.Close( );
        }
    }

    [AvaloniaTheory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task QuitWaitsForAnOpenDialogAndRepeatedRequestsShareTheResult( bool openFile )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var dialogs = new BlockingDialogs( );
        var quits = 0;
        using var source = new PreviewSession( );
        source.AddTestScene( );
        var path = directory.File( "drawing.wayscriber" );
        SavedDrawings.Save( path, source.Snapshot );
        using var panel = PanelTestFactory.Create( true, ( ) => quits++, dialogs: dialogs, settingsPath: directory.File( "settings.json" ) );
        var reveals = 0;
        panel.StateChanged += ( ) =>
        {
            if ( panel.IsInkVisible )
            {
                reveals++;
            }
        };

        try
        {
            panel.Show( );
            EditingTestHost.Pump( );
            reveals = 0;
            var opening = panel.OpenDrawingAsync( );
            var quitting = panel.RequestQuitAsync( );
            Assert.False( quitting.IsCompleted );
            Assert.Same( quitting, panel.RequestQuitAsync( ) );
            dialogs.Opened.SetResult( openFile ? path : null );
            await opening;
            await quitting;
            Assert.Equal( 1, quits );
            Assert.Equal( 0, reveals );
            Assert.False( panel.IsInkVisible );
        }
        finally
        {
            panel.Dispose( );
            panel.Close( );
        }
    }

    [AvaloniaFact]
    public async Task DeferredQuitRunsSilentlyAfterOpenDialogCloses( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var dialogs = new BlockingDialogs { Decision = UnsavedDecision.Cancel };
        var quits = 0;
        var session = new PreviewSession( );
        using var panel = PanelTestFactory.Create( true, ( ) => quits++, session, dialogs, directory.File( "settings.json" ) );
        try
        {
            panel.Show( );
            EditingTestHost.Pump( );
            session.AddTestScene( );
            var opening = panel.OpenDrawingAsync( );
            var quitting = panel.RequestQuitAsync( );
            dialogs.Opened.SetResult( null );
            await opening;
            await quitting;
            Assert.Equal( 1, quits );
        }
        finally
        {
            panel.Dispose( );
            panel.Close( );
        }
    }

    [AvaloniaFact]
    public async Task QuitDuringRecoveryRunsAfterStartup( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var quits = 0;
        using var session = new PreviewSession( );
        using var panel = PanelTestFactory.Create( true, ( ) => quits++, session, new BlockingDialogs( ),
            settingsPath: directory.File( "settings.json" ) );
        try
        {
            panel.Show( );
            EditingTestHost.Pump( );
            Task? quitting = null;
            var completedDuringRecovery = true;
            session.DrawingChanged += RequestQuitWhileApplyingRecoveredProfile;

            await panel.InitializeRecoveryAsync( );
            Assert.NotNull( quitting );
            Assert.False( completedDuringRecovery );
            await quitting;
            Assert.Equal( 1, quits );
            Assert.False( panel.IsInkVisible );

            void RequestQuitWhileApplyingRecoveredProfile( )
            {
                session.DrawingChanged -= RequestQuitWhileApplyingRecoveredProfile;
                quitting = panel.RequestQuitAsync( );
                completedDuringRecovery = quitting.IsCompleted;
            }
        }
        finally
        {
            panel.Dispose( );
            panel.Close( );
        }
    }

    [AvaloniaFact]
    public async Task SystemShutdownDuringADialogKeepsUnsavedInkInRecoveryWithoutWaiting( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var dialogs = new BlockingDialogs( );
        var quits = 0;
        var session = new PreviewSession( );
        using var panel = PanelTestFactory.Create( true, ( ) => quits++, session, dialogs, directory.File( "settings.json" ) );
        try
        {
            panel.Show( );
            EditingTestHost.Pump( );
            await panel.InitializeRecoveryAsync( );
            session.AddTestScene( );
            var shapes = session.Snapshot.Document.Active.Shapes;
            var opening = panel.OpenDrawingAsync( );
            panel.CloseForSystemShutdown( );
            Assert.Equal( 0, quits );

            var defaultPath = AppPaths.ForProfile( directory.Root ).DefaultSession;
            using var store = new SharpMarker.Services.Persistence.SessionStore( defaultPath );
            var loaded = store.Load( allowMissingImages: true );
            using var stored = loaded.Value;
            Assert.True( loaded.Success );
            Assert.NotNull( stored );
            Assert.Equal( shapes, stored.Session.Document.Active.Shapes );
            Assert.False( File.Exists( directory.File( LegacyCheckpointImporter.PrimaryFile ) ) );

            dialogs.Opened.SetResult( null );
            await opening;
            Assert.False( panel.IsInkVisible );
        }
        finally
        {
            panel.Dispose( );
            panel.Close( );
        }
    }

    [Fact]
    public async Task FailedWritesDoNotPoisonLaterSettingsSavesOrTheQuitWait( )
    {
        var failures = new List<string>( );
        var written = new List<string>( );
        var queue = new PreviewSettingsQueue( ( notice, _ ) => failures.Add( notice( UiText.English ) ) );
        queue.Save( HostSetting.Toolbar, ( ) =>
        {
            throw new NotSupportedException( "Injected unsupported serialization" );
        } );

        queue.Save( HostSetting.Toolbar, ( ) =>
        {
            throw new IOException( "Injected write failure" );
        } );

        queue.Save( HostSetting.Toolbar, ( ) => written.Add( "third" ) );

        await queue.Saved;
        Assert.Equal( 2, failures.Count );
        Assert.Equal( "third", Assert.Single( written ) );
    }

    private static void Press( Window window, Key key, RawInputModifiers modifiers = RawInputModifiers.None )
    {
        window.KeyPress( key, modifiers, PhysicalKey.None, null );
        window.KeyRelease( key, modifiers, PhysicalKey.None, null );
    }

    private sealed class BlockingDialogs : IPreviewDialogs
    {
        internal UnsavedDecision Decision { get; set; } = UnsavedDecision.Discard;

        internal TaskCompletionSource<string?> Opened { get; } = new( TaskCreationOptions.RunContinuationsAsynchronously );

        public Task<string?> OpenDrawingAsync( Window owner ) => Opened.Task;

        public Task<string?> SaveFileAsync( Window owner, string title, string extension, string suggestedPath ) => Task.FromResult<string?>( null );

        public Task<UnsavedDecision> ConfirmUnsavedAsync( Window owner ) => Task.FromResult( Decision );
    }
}
