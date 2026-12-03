using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using SharpMarker.Config;
using SharpMarker.Interaction;

namespace SharpMarker.DesktopPreview.Tests;

public sealed class RecoveryPanelTests
{
    [AvaloniaFact]
    public async Task ClosingRecoveryWaitsForAnOpeningStoreToReleaseItsLease( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        using var session = new PreviewSession( );
        using var panel = PanelTestFactory.Create( windowed: true, ( ) => { }, session, settingsPath: directory.File( "settings.json" ) );

        var opening = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );
        var resume = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );
        PanelTestFactory.RecoveryOf( panel ).OpeningStore = ( ) =>
        {
            opening.SetResult( );

            return resume.Task;
        };

        var startup = panel.InitializeRecoveryAsync( );

        try
        {
            var first = await Task
                .WhenAny( opening.Task, startup )
                .WaitAsync( TestContext.Current.CancellationToken );

            Assert.Same( opening.Task, first );

            var closing = panel.CloseRecoveryAsync( );

            Assert.False( closing.IsCompleted );

            resume.SetResult( );
            await closing;

            await using var reopened = PreviewRecoveryStore.Open( directory.Root );
        }
        finally
        {
            resume.TrySetResult( );
            await startup;
            await panel.CloseRecoveryAsync( );
        }
    }

    [AvaloniaFact]
    public async Task RecoveryReopensUnsavedDrawingAndHistoryWithoutClaimingTheNamedFileWasSaved( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var settings = directory.File( "settings.json" );
        var first = new PreviewSession( );
        var dialogs = new RecoveryDialogs( );
        using var panel = PanelTestFactory.Create( windowed: true, ( ) => { }, first, dialogs, settings );
        panel.Show( );
        EditingTestHost.Pump( );
        await panel.InitializeRecoveryAsync( );
        first.AddTestScene( );
        Assert.True( await panel.FlushRecoveryAsync( ) );
        await panel.CloseRecoveryAsync( );
        panel.Dispose( );
        await panel.SettingsSaved;
        panel.Close( );
        var restored = new PreviewSession( );
        using var reopened = PanelTestFactory.Create( windowed: true, ( ) => { }, restored, dialogs, settings );
        try
        {
            reopened.Show( );
            EditingTestHost.Pump( );
            await reopened.InitializeRecoveryAsync( );
            Assert.Equal( 2, restored.Controller.State.Scene.Shapes.Length );
            Assert.True( restored.HasChanges );
            Assert.True( reopened.IsInkVisible );
            Assert.False( reopened.IsDrawing );
            reopened.ToggleDrawing( );
            EditingTestHost.Pump( );
            Assert.True( reopened.IsDrawing );
            restored.Execute( CommandNames.Undo );
            Assert.Single( restored.Controller.State.Scene.Shapes );
        }
        finally
        {
            await reopened.CloseRecoveryAsync( );
            reopened.Dispose( );
            await reopened.SettingsSaved;
            reopened.Close( );
        }
    }

    [AvaloniaTheory]
    [InlineData( false, 1 )]
    [InlineData( true, 2 )]
    public async Task QuitRetainsTheSavedChoiceEvenIfThePrimaryRecoveryFileIsDamaged( bool saveOnQuit, int expectedShapes )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var settings = directory.File( "settings.json" );
        var session = new PreviewSession( );
        var savedPath = directory.File( "named.wayscriber" );
        var decision = saveOnQuit ? UnsavedDecision.Save : UnsavedDecision.Discard;
        var dialogs = new RecoveryDialogs { SavePath = savedPath, Decision = decision };
        var quits = 0;
        using var panel = PanelTestFactory.Create( windowed: true, ( ) => quits++, session, dialogs, settings );
        panel.Show( );
        EditingTestHost.Pump( );
        await panel.InitializeRecoveryAsync( );
        await panel.SaveDrawingAsync( );
        session.AddTestScene( );
        Assert.True( await panel.FlushRecoveryAsync( ) );
        await panel.RequestQuitAsync( );
        Assert.Equal( 1, quits );
        panel.Close( );
        File.WriteAllText( directory.File( "recovery.json" ), "{interrupted" );
        var restored = new PreviewSession( );
        using var reopened = PanelTestFactory.Create( windowed: true, ( ) => { }, restored, dialogs, settings );
        try
        {
            reopened.Show( );
            EditingTestHost.Pump( );
            await reopened.InitializeRecoveryAsync( );
            Assert.Equal( expectedShapes, restored.Controller.State.Scene.Shapes.Length );
            Assert.False( restored.HasChanges );
            Assert.Contains( "named.wayscriber", reopened.DrawingStatus );
            Assert.Equal( expectedShapes, SavedDrawings.Load( savedPath ).Document.Active.Shapes.Length );
        }
        finally
        {
            await reopened.CloseRecoveryAsync( );
            reopened.Dispose( );
            reopened.Close( );
        }
    }

    [AvaloniaFact]
    public async Task AutosaveRunsWithoutManualFlushAndKeepsOnlyCommittedInk( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var session = new PreviewSession( );
        using var panel = PanelTestFactory.Create( windowed: true, ( ) => { }, session, settingsPath: directory.File( "settings.json" ) );
        try
        {
            panel.Show( );
            EditingTestHost.Pump( );
            await panel.InitializeRecoveryAsync( );
            session.AddTestScene( );
            session.Execute( CommandNames.EnterRectangleMode );
            session.Handle( new PointerButton( session.Now, new( 20, 20 ), MouseButton.Left, true, Modifiers.None ) );
            session.Handle( new PointerMoved( session.Now, new( 80, 80 ), PointerButtons.Left, Modifiers.None ) );
            Assert.True( session.Controller.HasGesture );
            var path = directory.File( "recovery.json" );
            var timeout = DateTime.UtcNow + TimeSpan.FromSeconds( AutosaveTimeoutSeconds );
            while ( !File.Exists( path ) && DateTime.UtcNow < timeout )
            {
                await Task.Delay( PollMilliseconds, TestContext.Current.CancellationToken );
            }

            Assert.True( File.Exists( path ), "A committed edit should autosave without an explicit Save or Flush." );
            var recovery = PreviewRecoveryCodec.Decode( File.ReadAllBytes( path ) );
            Assert.Equal( 2, recovery.Drawing.Document.Active.Shapes.Length );
            Assert.True( recovery.HasChanges );
            Assert.True( session.HasChanges );
        }
        finally
        {
            await panel.CloseRecoveryAsync( );
            panel.Dispose( );
            panel.Close( );
        }
    }

    [AvaloniaFact]
    public async Task DiscardingAnUntitledDrawingLeavesNoInkInEitherRecoveryCopy( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var session = new PreviewSession( );
        var dialogs = new RecoveryDialogs { Decision = UnsavedDecision.Discard };
        using var panel = PanelTestFactory.Create( windowed: true, ( ) => { }, session, dialogs, directory.File( "settings.json" ) );
        panel.Show( );
        EditingTestHost.Pump( );
        await panel.InitializeRecoveryAsync( );
        Assert.True( await panel.FlushRecoveryAsync( ) );
        await panel.RequestQuitAsync( );
        panel.Close( );
        foreach ( var name in new[] { "recovery.json", "recovery.backup.json" } )
        {
            var recovered = PreviewRecoveryCodec.Decode( File.ReadAllBytes( directory.File( name ) ) );
            Assert.Empty( recovered.Drawing.Document.Active.Shapes );
            Assert.False( recovered.HasChanges );
            if ( OperatingSystem.IsWindows( ) )
            {
                Assert.Equal( AppPaths.ForProfile( directory.Root ).DefaultSession, recovered.FilePath, ignoreCase: true );
                Assert.True( recovered.IsDefault );
                Assert.True( recovered.Discarded );
            }
            else
            {
                Assert.Null( recovered.FilePath );
            }
        }
    }

    [AvaloniaFact]
    public async Task ReopenedSavedDrawingWaitsForDrawBeforeShowingItsInk( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var settings = directory.File( "settings.json" );
        var dialogs = new RecoveryDialogs { SavePath = directory.File( "named.wayscriber" ) };
        var session = new PreviewSession( );
        using var panel = PanelTestFactory.Create( windowed: true, ( ) => { }, session, dialogs, settings );
        panel.Show( );
        EditingTestHost.Pump( );
        await panel.InitializeRecoveryAsync( );
        session.AddTestScene( );
        await panel.SaveDrawingAsync( );
        await panel.CloseRecoveryAsync( );
        panel.Dispose( );
        panel.Close( );
        var restored = new PreviewSession( );
        using var reopened = PanelTestFactory.Create( windowed: true, ( ) => { }, restored, dialogs, settings );
        try
        {
            reopened.Show( );
            EditingTestHost.Pump( );
            await reopened.InitializeRecoveryAsync( );
            Assert.Equal( 2, restored.Controller.State.Scene.Shapes.Length );
            Assert.False( restored.HasChanges );
            Assert.False( reopened.IsInkVisible );
            reopened.ToggleDrawing( );
            EditingTestHost.Pump( );
            Assert.True( reopened.IsDrawing );
        }
        finally
        {
            await reopened.CloseRecoveryAsync( );
            reopened.Dispose( );
            reopened.Close( );
        }
    }

    /// <summary>
    /// Save session for a named drawing that the start reopened, as the Windows start records it, saves while ink stays drawing. A busy
    /// panel refuses it aloud.
    /// </summary>
    [AvaloniaTheory]
    [InlineData( false )]
    [InlineData( true )]
    [Trait( "Category", "MacKnownFailure" )]
    public async Task SaveSessionKeepsAReopenedNamedDrawingOnScreenAndRefusesItWhileBusy( bool busy )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var path = directory.File( "Named.wayscriber" );
        var session = new PreviewSession( );
        using var panel = PanelTestFactory.Create( windowed: true, ( ) => { }, session, new RecoveryDialogs( ), directory.File( "settings.json" ) );
        IPreviewRecoveryHost host = panel;
        try
        {
            panel.Show( );
            EditingTestHost.Pump( );
            await panel.InitializeRecoveryAsync( );
            session.AddTestScene( );
            host.DrawingPath = path;
            host.SessionFiles.RestoreAssets( null, session.Snapshot, path );
            panel.ToggleDrawing( );
            EditingTestHost.Pump( );
            Assert.True( panel.IsDrawing );
            if ( busy )
            {
                host.BeginBusy( );
            }

            session.Execute( CommandNames.SaveSession );
            await panel.SessionWork;
            EditingTestHost.Pump( );

            Assert.True( panel.IsDrawing );
            Assert.Equal( !busy, File.Exists( path ) );
            Assert.Equal( busy, session.HasChanges );
            Assert.Equal( busy, session.Controller.State.Notices.Text?.Contains( "Could not save the session", StringComparison.Ordinal ) == true );
        }
        finally
        {
            if ( busy )
            {
                host.EndBusy( );
            }

            await panel.CloseRecoveryAsync( );
            panel.Dispose( );
            panel.Close( );
        }
    }

    [AvaloniaTheory]
    [InlineData( true )]
    [InlineData( false )]
    public async Task QuitClosesEvenWhenTheRecoveryCopyCannotBeWritten( bool saveOnQuit )
    {
        using var directory = new PreviewTemporaryDirectory( );
        Directory.CreateDirectory( directory.File( "recovery.json" ) );
        var decision = saveOnQuit ? UnsavedDecision.Save : UnsavedDecision.Discard;
        var dialogs = new RecoveryDialogs { SavePath = directory.File( "named.wayscriber" ), Decision = decision };
        var session = new PreviewSession( );
        var quits = 0;
        using var panel = PanelTestFactory.Create( windowed: true, ( ) => quits++, session, dialogs, directory.File( "settings.json" ) );
        panel.Show( );
        EditingTestHost.Pump( );
        await panel.InitializeRecoveryAsync( );
        session.AddTestScene( );
        Assert.False( await panel.FlushRecoveryAsync( ) );
        await panel.RequestQuitAsync( );
        Assert.Equal( 1, quits );
        Assert.Equal( saveOnQuit, File.Exists( directory.File( "named.wayscriber" ) ) );
        panel.Close( );
    }

    private sealed class RecoveryDialogs : IPreviewDialogs
    {
        internal string? SavePath { get; init; }

        internal UnsavedDecision Decision { get; init; }

        public Task<string?> OpenDrawingAsync( Window owner ) => Task.FromResult<string?>( null );

        public Task<string?> SaveFileAsync( Window owner, string title, string extension, string suggestedPath ) => Task.FromResult( SavePath );

        public Task<UnsavedDecision> ConfirmUnsavedAsync( Window owner ) => Task.FromResult( Decision );
    }

    private const int AutosaveTimeoutSeconds = 5;

    private const int PollMilliseconds = 25;
}
