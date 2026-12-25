using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction;
using SkiaSharp;

namespace SharpMarker.Desktop.Tests;

public sealed class PanelFilesTests
{
    [AvaloniaTheory]
    [InlineData( nameof( PreviewPanel.OpenDrawingAsync ), false )]
    [InlineData( nameof( PreviewPanel.SaveDrawingAsync ), false )]
    [InlineData( nameof( PreviewPanel.SaveDrawingAsync ), true )]
    [InlineData( nameof( PreviewPanel.ExportPngAsync ), false )]
    public async Task NativeFileActionsKeepPracticeVisibleUntilSkipped( string action, bool saveAs )
    {
        using var directory = new PreviewTemporaryDirectory( );
        using var session = new PreviewSession( );
        var exportsPng = action == nameof( PreviewPanel.ExportPngAsync );
        var selected = directory.File( exportsPng ? "export.png" : "saved.wayscriber" );
        var dialogs = new TestDialogs { SavePath = selected, OpenPath = directory.File( "open.wayscriber" ), Decision = UnsavedDecision.Discard };
        using var panel = PanelTestFactory.Create( true, ( ) => { }, session, dialogs, directory.File( "settings.json" ), windowedSample: false );
        PreviewTestSteps.ShowPanel( panel );
        await panel.InitializeRecoveryAsync( );
        panel.ToggleDrawing( );
        EditingTestHost.Pump( );
        session.AddTestScene( );
        SavedDrawings.Save( dialogs.OpenPath!, session.Snapshot );
        var original = session.Snapshot.Document;

        session.Execute( CommandNames.ReplayTour );
        DrawPracticeInk( session );
        var practice = session.Controller.State.Session.Document;
        Assert.NotSame( original, practice );
        Assert.Single( practice.Active.Shapes.OfType<StrokeShape>( ) );

        await RunNativeFileAction( panel, action, saveAs );

        Assert.False( File.Exists( selected ) );
        Assert.True( panel.IsDrawing );
        Assert.Same( practice, session.Controller.State.Session.Document );
        Assert.Contains( "Skip tour", session.Controller.State.Notices.Text );
        Assert.Null( dialogs.SuggestedPath );

        session.Handle( new KeyEvent( session.Now, KeyCode.Escape, "", true, false, Modifiers.Shift ) );
        await RunNativeFileAction( panel, action, saveAs );

        if ( action == nameof( PreviewPanel.OpenDrawingAsync ) )
        {
            Assert.NotSame( original, session.Snapshot.Document );
            Assert.Equal( Assert.Single( original.Active.Shapes ).Id, Assert.Single( session.Snapshot.Document.Active.Shapes ).Id );
        }
        else
        {
            Assert.True( File.Exists( selected ) );
        }

        if ( exportsPng )
        {
            using var png = SKBitmap.Decode( selected );
            Assert.True( png.GetPixel( 160, 200 ).Alpha > 0 );
            Assert.Equal( 0, png.GetPixel( 475, 400 ).Alpha );
        }

        await panel.CloseRecoveryAsync( );
        await panel.SettingsSaved;
    }

    /// <summary>A file action hides the overlay, which would cancel a running paste, so each one is refused until the paste ends.</summary>
    [AvaloniaTheory]
    [InlineData( nameof( PreviewPanel.OpenDrawingAsync ), false )]
    [InlineData( nameof( PreviewPanel.SaveDrawingAsync ), true )]
    [InlineData( nameof( PreviewPanel.SaveDrawingAsync ), false )]
    [InlineData( nameof( PreviewPanel.ExportPngAsync ), false )]
    public async Task FileActionsAreRefusedDuringAPaste( string action, bool saveAs )
    {
        using var directory = new PreviewTemporaryDirectory( );
        using var session = new PreviewSession( );
        var opens = action == nameof( PreviewPanel.OpenDrawingAsync );
        var selected = directory.File( action == nameof( PreviewPanel.ExportPngAsync ) ? "export.png" : "saved.wayscriber" );
        var dialogs = new TestDialogs { SavePath = selected, OpenPath = directory.File( "open.wayscriber" ), Decision = UnsavedDecision.Discard };
        using var panel = PanelTestFactory.Create( true, ( ) => { }, session, dialogs, directory.File( "settings.json" ), windowedSample: false );
        PreviewTestSteps.ShowPanel( panel );
        await panel.InitializeRecoveryAsync( );
        panel.ToggleDrawing( );
        EditingTestHost.Pump( );
        session.AddTestScene( );
        SavedDrawings.Save( dialogs.OpenPath!, session.Snapshot );
        var original = session.Snapshot.Document;
        var operations = session.Controller.State.Operations;
        Assert.True( operations.Admit( OperationSlot.ShapeClipboard, UiText.English.Operations ).Accepted );

        await RunNativeFileAction( panel, action, saveAs );

        Assert.Same( original, session.Snapshot.Document );
        Assert.False( File.Exists( selected ) );
        Assert.True( panel.IsDrawing );
        Assert.True( operations.IsBusy( OperationSlot.ShapeClipboard ) );
        Assert.Equal( UiText.English.SessionActions.FinishTheCurrentOperationFirst, session.Controller.State.Notices.Text );

        operations.Cancel( OperationSlot.ShapeClipboard );
        await RunNativeFileAction( panel, action, saveAs );

        Assert.Equal( !opens, File.Exists( selected ) );
        Assert.Equal( !opens, ReferenceEquals( original, session.Snapshot.Document ) );

        await panel.CloseRecoveryAsync( );
        await panel.SettingsSaved;
    }

    private static Task RunNativeFileAction( PreviewPanel panel, string action, bool saveAs ) => action switch
    {
        nameof( PreviewPanel.OpenDrawingAsync ) => panel.OpenDrawingAsync( ),
        nameof( PreviewPanel.SaveDrawingAsync ) => panel.SaveDrawingAsync( saveAs ),
        nameof( PreviewPanel.ExportPngAsync ) => panel.ExportPngAsync( ),
        _ => throw new ArgumentOutOfRangeException( nameof( action ) )
    };

    private static void DrawPracticeInk( PreviewSession session )
    {
        session.Handle( new PointerButton( session.Now, new( 450, 400 ), MouseButton.Left, true, Modifiers.None ) );
        session.Handle( new PointerMoved( session.Now, new( 500, 400 ), PointerButtons.Left, Modifiers.None ) );
        session.Handle( new PointerButton( session.Now, new( 500, 400 ), MouseButton.Left, false, Modifiers.None ) );
    }

    [AvaloniaFact]
    public async Task SaveAndOpenCancellationKeepTheLiveDrawingAndSuccessfulOpenRestoresUndo( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var session = new PreviewSession( );
        var dialogs = new TestDialogs( );
        using var panel = PanelTestFactory.Create( windowed: true, ( ) => { }, session, dialogs );
        try
        {
            if ( OperatingSystem.IsWindows( ) )
            {
                await panel.InitializeRecoveryAsync( );
            }

            panel.Show( );
            EditingTestHost.Pump( );
            await panel.SaveDrawingAsync( );
            Assert.True( session.HasChanges );
            Assert.Contains( "Unsaved changes", panel.DrawingStatus );
            var path = directory.File( "saved.wayscriber" );
            dialogs.SavePath = path;
            await panel.SaveDrawingAsync( );
            Assert.False( session.HasChanges );
            Assert.Contains( "saved.wayscriber", panel.DrawingStatus );
            Assert.True( File.Exists( path ) );
            session.AddTestScene( );
            var before = session.Snapshot;
            await panel.OpenDrawingAsync( );
            Assert.Same( before, session.Snapshot );
            Assert.False( panel.IsDrawing );
            dialogs.OpenPath = path;
            dialogs.Decision = UnsavedDecision.Cancel;
            await panel.OpenDrawingAsync( );
            Assert.Same( before, session.Snapshot );
            Assert.False( panel.IsDrawing );
            dialogs.Decision = UnsavedDecision.Discard;
            await panel.OpenDrawingAsync( );
            EditingTestHost.Pump( );
            Assert.Single( session.Controller.State.Scene.Shapes );
            Assert.True( panel.IsDrawing );
            Dispatcher.UIThread.RunJobs( );
            Assert.NotNull( session.Target );
            Assert.True( session.Target.GetPixel( 160, 200 ).Alpha > 0 );
            Assert.False( session.HasChanges );
            session.Execute( CommandNames.Undo );
            Assert.Empty( session.Controller.State.Scene.Shapes );
            Assert.True( session.HasChanges );
        }
        finally
        {
            panel.Dispose( );
            panel.Close( );
        }
    }

    [AvaloniaFact]
    public async Task FailedSaveAndCancelledSaveDialogPreventQuitUntilExplicitDiscard( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var session = new PreviewSession( );
        var dialogs = new TestDialogs { Decision = UnsavedDecision.Save };
        var quits = 0;
        using var panel = PanelTestFactory.Create( windowed: true, ( ) => quits++, session, dialogs );
        try
        {
            panel.Show( );
            EditingTestHost.Pump( );
            await panel.RequestQuitAsync( );
            Assert.Equal( 0, quits );
            Assert.True( session.HasChanges );
            // Saving over a folder fails; one inside the test folder keeps the save's lease file there too.
            dialogs.SavePath = directory.File( "folder" );
            Directory.CreateDirectory( dialogs.SavePath );
            await panel.RequestQuitAsync( );
            Assert.Equal( 0, quits );
            Assert.True( session.HasChanges );
            dialogs.Decision = UnsavedDecision.Cancel;
            await panel.RequestQuitAsync( );
            Assert.Equal( 0, quits );
            dialogs.Decision = UnsavedDecision.Discard;
            await panel.RequestQuitAsync( );
            Assert.Equal( 1, quits );
        }
        finally
        {
            panel.Dispose( );
            panel.Close( );
        }
    }

    [AvaloniaFact]
    public async Task QuitWaitsForCaptureSuppressionBeforeOpeningTheUnsavedDrawingDialog( )
    {
        using var session = new PreviewSession( );
        var dialogs = new CaptureQuitDialogs( );
        using var panel = PanelTestFactory.Create( windowed: true, ( ) => { }, session, dialogs );
        try
        {
            panel.Show( );
            EditingTestHost.Pump( );
            Assert.True( session.HasChanges );
            using var suppression = panel.SuppressCaptureControls( );
            var quitting = panel.RequestQuitAsync( );

            Assert.False( panel.IsVisible );
            Assert.False( dialogs.Confirmed.Task.IsCompleted );
            suppression.Dispose( );

            Assert.True( await dialogs.Confirmed.Task.WaitAsync( TimeSpan.FromSeconds( 5 ), TestContext.Current.CancellationToken ) );
            await quitting;
        }
        finally
        {
            panel.Dispose( );
            panel.Close( );
        }
    }

    private sealed class CaptureQuitDialogs : IPreviewDialogs
    {
        internal TaskCompletionSource<bool> Confirmed { get; } = new( TaskCreationOptions.RunContinuationsAsynchronously );

        public Task<UnsavedDecision> ConfirmUnsavedAsync( Window owner )
        {
            Confirmed.SetResult( owner.IsVisible );

            return Task.FromResult( UnsavedDecision.Cancel );
        }

        public Task<string?> OpenDrawingAsync( Window owner ) => throw new NotSupportedException( );

        public Task<string?> SaveFileAsync( Window owner, string title, string extension, string suggestedPath ) => throw new NotSupportedException( );
    }

    [AvaloniaFact]
    public async Task PngExportDoesNotMarkAnEditableDrawingSavedAndInvalidOpenLeavesItIntact( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var session = new PreviewSession( );
        var path = directory.File( "export.png" );
        var dialogs = new TestDialogs { SavePath = path };
        using var panel = PanelTestFactory.Create( windowed: true, ( ) => { }, session, dialogs );
        try
        {
            panel.Show( );
            EditingTestHost.Pump( );
            await panel.ExportPngAsync( );
            Assert.True( File.Exists( path ) );
            Assert.True( session.HasChanges );
            var before = session.Snapshot;
            dialogs.OpenPath = path;
            dialogs.Decision = UnsavedDecision.Discard;
            await panel.OpenDrawingAsync( );
            Assert.Same( before, session.Snapshot );
            Assert.True( session.HasChanges );
            Assert.False( panel.IsDrawing );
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
    public async Task WindowsTrayPngSuggestsTheConfiguredNameAndLocationWithoutWritingOnCancellation( bool invalidDirectory )
    {
        Assert.SkipUnless( OperatingSystem.IsWindows( ), "Windows supplies the configured tray PNG suggestion." );
        using var directory = new PreviewTemporaryDirectory( );
        var session = new PreviewSession( );
        var dialogs = new TestDialogs( );
        using var panel = PanelTestFactory.Create( windowed: true, ( ) => { }, session, dialogs );
        var captures = directory.File( "captures" );
        var capture = session.Preferences.Authored.Capture with
        {
            ScreenshotDirectory = invalidDirectory ? captures + "\0" : captures,
            FilenameTemplate = "notes-{page}"
        };
        session.ApplyPreferences( session.Preferences with { Authored = session.Preferences.Authored with { Capture = capture } } );
        try
        {
            panel.Show( );
            EditingTestHost.Pump( );
            await panel.ExportPngAsync( );

            const string file = "notes-Page 1.png";
            Assert.Equal( invalidDirectory ? file : Path.Combine( captures, file ), dialogs.SuggestedPath );
            Assert.False( Directory.Exists( captures ) );
        }
        finally
        {
            panel.Dispose( );
            panel.Close( );
        }
    }

    [AvaloniaFact]
    public async Task WindowsTrayAndDirectCanvasExportKeepNestedEnvironmentTokensLiteral( )
    {
        Assert.SkipUnless( OperatingSystem.IsWindows( ), "This exercises Windows capture folder expansion." );
        using var directory = new PreviewTemporaryDirectory( );
        IReadOnlyList<string>? opened = null;
        var launcher = new PreviewLauncher( ( arguments, _ ) =>
        {
            opened = arguments;

            return Task.CompletedTask;
        } );
        var session = new PreviewSession( new PreviewSessionServices { Launcher = launcher } );
        var dialogs = new TestDialogs( );
        using var panel = PanelTestFactory.Create( windowed: true, ( ) => { }, session, dialogs );
        var variable = "WAYSCRIBER_CAPTURE_TEST_" + Guid.NewGuid( ).ToString( "N" );
        var nested = variable + "_NESTED";
        var captures = directory.File( $"%{nested}%" );
        try
        {
            Environment.SetEnvironmentVariable( variable, captures );
            Environment.SetEnvironmentVariable( nested, "expanded" );
            var authored = session.Preferences.Authored;
            var capture = authored.Capture with
            {
                ScreenshotDirectory = $"%{variable}%",
                FilenameTemplate = "notes-{page}",
                CopyToClipboard = false
            };
            session.ApplyPreferences( session.Preferences with { Authored = authored with { Capture = capture } } );
            panel.Show( );
            EditingTestHost.Pump( );

            await panel.ExportPngAsync( );
            Assert.False( Directory.Exists( captures ) );
            session.Execute( CommandNames.SaveCanvasPng );
            await session.CaptureWork;

            var path = Path.Combine( captures, "notes-Page 1.png" );
            Assert.Equal( path, dialogs.SuggestedPath );
            Assert.Equal( path, Assert.Single( Directory.GetFiles( captures ) ) );

            var folder = session.Controller.State.Operations.Admit( OperationSlot.CaptureFolder, UiText.English.Operations );
            await session.RunLaunchEffect( new OpenCaptureDirectory( folder.Id, capture.ScreenshotDirectory ) );
            Assert.Equal( new[] { captures }, opened );
            Assert.False( Directory.Exists( directory.File( "expanded" ) ) );
        }
        finally
        {
            Environment.SetEnvironmentVariable( variable, null );
            Environment.SetEnvironmentVariable( nested, null );
            panel.Dispose( );
            panel.Close( );
        }
    }

    [AvaloniaFact]
    public async Task SavingBeforeReopeningTheSameFileLoadsTheNewlySavedDrawing( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var session = new PreviewSession( );
        var path = directory.File( "same.wayscriber" );
        var dialogs = new TestDialogs { SavePath = path, OpenPath = path, Decision = UnsavedDecision.Save };
        using var panel = PanelTestFactory.Create( windowed: true, ( ) => { }, session, dialogs );
        try
        {
            if ( OperatingSystem.IsWindows( ) )
            {
                await panel.InitializeRecoveryAsync( );
            }

            panel.Show( );
            EditingTestHost.Pump( );
            await panel.SaveDrawingAsync( );
            session.AddTestScene( );
            Assert.Equal( 2, session.Controller.State.Scene.Shapes.Length );
            await panel.OpenDrawingAsync( );
            Assert.Equal( 2, session.Controller.State.Scene.Shapes.Length );
            Assert.False( session.HasChanges );
        }
        finally
        {
            panel.Dispose( );
            panel.Close( );
        }
    }

    private sealed class TestDialogs : IPreviewDialogs
    {
        internal string? OpenPath { get; set; }

        internal string? SavePath { get; set; }

        internal string? SuggestedPath { get; private set; }

        internal UnsavedDecision Decision { get; set; }

        public Task<string?> OpenDrawingAsync( Window owner ) => Task.FromResult( OpenPath );

        public Task<string?> SaveFileAsync( Window owner, string title, string extension, string suggestedPath )
        {
            SuggestedPath = suggestedPath;

            return Task.FromResult( SavePath );
        }

        public Task<UnsavedDecision> ConfirmUnsavedAsync( Window owner ) => Task.FromResult( Decision );
    }
}
