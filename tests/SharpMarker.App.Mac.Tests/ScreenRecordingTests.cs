using Avalonia.Headless.XUnit;
using SharpMarker.Config;
using SharpMarker.Interaction;
using SharpMarker.Platform.Mac;

namespace SharpMarker.App.Mac.Tests;

public sealed class ScreenRecordingTests
{
    [Fact]
    public void AllRecordingEffectsHaveExecutableDispositions( )
    {
        Type[] effects = [typeof( StartScreenRecording ), typeof( FinishScreenRecording ), typeof( DiscardScreenRecording ), typeof( AbandonScreenRecording )];
        Assert.All( effects, effect => Assert.Equal( MacEffectHandler.Recording, PreviewEffectExecutor.Coverage[effect].Handler ) );
    }

    [AvaloniaTheory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task OnlyAnAvailableRememberedDisplayBypassesTheChooser( bool remember )
    {
        using var files = PreviewTemporaryDirectory.ForExports( );
        using var session = new PreviewSession( );
        var dialogs = new RecordingPickerDialogs( );
        using var panel = PanelTestFactory.Create( true, ( ) => { }, session, dialogs, settingsPath: files.File( "settings.json" ) );
        panel.Show( );
        var display = DisplayTestHost.BuiltIn;
        var remembered = remember ? checked(( uint ) display.Id) : uint.MaxValue;
        var target = await session.RecordingDisplayRequested!( remembered, TestContext.Current.CancellationToken );

        Assert.NotNull( target );
        Assert.Equal( checked(( uint ) display.Id), target.DisplayId );
        Assert.Equal( remember ? 0 : 1, dialogs.Choices );
        Assert.True( target.IncludeApplication );
        Assert.False( panel.IsVisible );
        panel.Close( );
    }

    [AvaloniaFact]
    public async Task ShowControlsWaitsUntilTheRecordingStops( )
    {
        using var files = PreviewTemporaryDirectory.ForExports( );
        var native = new RecordingTestBackend { HoldFirstFrame = true };
        using var session = ScreenRecordingLifetimeTests.Session( files, native );
        using var panel = new PreviewPanel(
            new PreviewPanelOptions( Windowed: true ) { SettingsPath = files.File( "settings.json" ), ProfileAvailable = false, WindowedSample = false },
            ( ) => { }, session,
            new PreviewPanelServices
            {
                Dialogs = new RecordingPickerDialogs( ),
                Displays = new FakeDisplays( ),
                Composition = new ImmediateComposition( ),
                Time = new ReadinessTestTime( )
            } );
        var timeout = TimeSpan.FromSeconds( 5 );
        var stop = TestContext.Current.CancellationToken;
        panel.Show( );
        EditingTestHost.Pump( );
        panel.ToggleDrawing( );
        EditingTestHost.Pump( );
        Assert.True( panel.DrawingWindow.IsVisible );

        ScreenRecordingLifetimeTests.Begin( session );
        await native.Started.Task.WaitAsync( timeout, stop );
        panel.ShowControls( );
        Assert.False( panel.IsVisible );
        Assert.True( panel.DrawingWindow.IsVisible );

        native.Stream.FirstFrame.SetResult( );
        await session.RecordingWork;
        panel.ShowControls( );
        Assert.False( panel.IsVisible );

        native.Stream.StopWait = new( TaskCreationOptions.RunContinuationsAsynchronously );
        session.Execute( CommandNames.RecordScreen );
        await native.Stream.StopStarted.Task.WaitAsync( timeout, stop );
        panel.ShowControls( );
        Assert.False( panel.IsVisible );
        Assert.True( panel.DrawingWindow.IsVisible );

        native.Stream.StopWait.SetResult( );
        await session.RecordingWork;
        Assert.True( panel.IsVisible );
        await session.ShutdownRecordingAsync( );
        panel.Close( );

        // After the shutdown, the check for unfinished recordings takes the folder's lock again. Disposing the session lets go of it,
        // which Windows needs before the folder can be deleted.
        session.Dispose( );
        await session.RecordingCleanup;
    }

    [AvaloniaFact]
    public async Task ChooserCompletionCannotStartTheReplacementController( )
    {
        using var files = PreviewTemporaryDirectory.ForExports( );
        var backend = new RecordingTestBackend( );
        using var session = ScreenRecordingLifetimeTests.Session( files, backend );
        session.RecordingDisplayRequested = ( _, _ ) =>
        {
            session.Restore( session.Snapshot );

            return Task.FromResult<PreviewCaptureTarget?>( ScreenCaptureTests.PreviewTarget );
        };
        ScreenRecordingLifetimeTests.Begin( session );
        await session.RecordingWork;
        await session.RecordingCleanup;

        Assert.Null( backend.Target );
        Assert.Equal( RecordingPhase.Idle, session.Controller.State.Recording );
        Assert.Empty( Directory.GetDirectories( files.File( "takes" ) ) );
        await session.ShutdownRecordingAsync( );
    }

    [AvaloniaTheory]
    [InlineData( false, false )]
    [InlineData( true, false )]
    [InlineData( true, true )]
    public async Task QuitWaitsForTheWriterBeforePromptingOrExiting( bool dirty, bool cancelQuit )
    {
        using var files = PreviewTemporaryDirectory.ForExports( );
        var native = new RecordingTestBackend( );
        using var session = ScreenRecordingLifetimeTests.Session( files, native );
        var exited = false;
        var prompted = false;
        var dialogs = new RecordingPickerDialogs( ConfirmUnsaved );
        using var panel = PanelTestFactory.Create( true, ( ) => exited = true, session, dialogs, files.File( "settings.json" ) );
        var timeout = TimeSpan.FromSeconds( 5 );
        var stop = TestContext.Current.CancellationToken;
        panel.Show( );
        EditingTestHost.Pump( );
        session.MarkSaved( session.Snapshot );
        ScreenRecordingLifetimeTests.Begin( session );
        await native.Started.Task.WaitAsync( timeout, stop );
        await session.RecordingWork;
        if ( dirty )
        {
            session.Execute( CommandNames.EnterPenMode );
            session.Handle( new PointerButton( session.Now, new( 160, 160 ), MouseButton.Left, true, Modifiers.None ) );
            session.Handle( new PointerMoved( session.Now, new( 360, 300 ), PointerButtons.Left, Modifiers.None ) );
            session.Handle( new PointerButton( session.Now, new( 360, 300 ), MouseButton.Left, false, Modifiers.None ) );
        }

        Assert.Equal( dirty, session.HasChanges );
        native.Stream.StopWait = new( TaskCreationOptions.RunContinuationsAsynchronously );

        var quitting = panel.RequestQuitAsync( );
        try
        {
            await Task.WhenAny( native.Stream.StopStarted.Task, quitting ).WaitAsync( timeout, stop );
            Assert.True( native.Stream.StopStarted.Task.IsCompletedSuccessfully );
            Assert.False( prompted );
            Assert.False( exited );
        }
        finally
        {
            native.Stream.StopWait.TrySetResult( );
        }

        await quitting;

        Assert.Equal( dirty, prompted );
        Assert.Equal( !cancelQuit, exited );
        Assert.Equal( 1, native.Stream.Stops );

        await session.RecordingCleanup;
        panel.Close( );

        UnsavedDecision ConfirmUnsaved( )
        {
            prompted = true;
            Assert.Single( Directory.GetFiles( files.File( "saved" ), "*.mp4" ) );

            return cancelQuit ? UnsavedDecision.Cancel : UnsavedDecision.Discard;
        }
    }

    [AvaloniaFact]
    public async Task QuitPromptsAfterTheGracePeriodWhenTheRecordingWriterStalls( )
    {
        using var files = PreviewTemporaryDirectory.ForExports( );
        var native = new RecordingTestBackend( );
        using var session = ScreenRecordingLifetimeTests.Session( files, native );
        var time = new ReadinessTestTime( );
        var prompted = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );
        var dialogs = new RecordingPickerDialogs( ( ) =>
        {
            prompted.TrySetResult( );

            return UnsavedDecision.Cancel;
        } );
        using var panel = new PreviewPanel(
            new PreviewPanelOptions( Windowed: true ) { SettingsPath = files.File( "settings.json" ), ProfileAvailable = false, WindowedSample = false },
            ( ) => { }, session,
            new PreviewPanelServices
            {
                Dialogs = dialogs,
                Displays = new FakeDisplays( ),
                Composition = new ImmediateComposition( ),
                Time = time
            } );
        var timeout = TimeSpan.FromSeconds( 5 );
        var stop = TestContext.Current.CancellationToken;
        panel.Show( );
        EditingTestHost.Pump( );
        session.MarkSaved( session.Snapshot );
        ScreenRecordingLifetimeTests.Begin( session );
        await native.Started.Task.WaitAsync( timeout, stop );
        await session.RecordingWork;

        session.Execute( CommandNames.EnterPenMode );
        session.Handle( new PointerButton( session.Now, new( 160, 160 ), MouseButton.Left, true, Modifiers.None ) );
        session.Handle( new PointerMoved( session.Now, new( 360, 300 ), PointerButtons.Left, Modifiers.None ) );
        session.Handle( new PointerButton( session.Now, new( 360, 300 ), MouseButton.Left, false, Modifiers.None ) );

        native.Stream.StopWait = new( TaskCreationOptions.RunContinuationsAsynchronously );
        var quitting = panel.RequestQuitAsync( );
        try
        {
            await Task.WhenAny( native.Stream.StopStarted.Task, quitting ).WaitAsync( timeout, stop );
            Assert.True( native.Stream.StopStarted.Task.IsCompletedSuccessfully );
            Assert.False( prompted.Task.IsCompleted );

            time.Advance( 5_000 );
            await prompted.Task.WaitAsync( timeout, stop );
            await quitting.WaitAsync( timeout, stop );
        }
        finally
        {
            native.Stream.StopWait.TrySetResult( );
        }

        await session.RecordingWork;
        await session.ShutdownRecordingAsync( );
        panel.Close( );
    }
}

internal sealed class RecordingPickerDialogs( Func<UnsavedDecision>? confirm = null ) : IPreviewDialogs, IPreviewRecordingPicker
{
    internal int Choices { get; private set; }

    public Task<PreviewDisplay?> ChooseRecordingDisplayAsync( Avalonia.Controls.Window owner, IReadOnlyList<PreviewDisplay> displays,
        PreviewDisplay? selected, CancellationToken stop )
    {
        Choices++;

        return Task.FromResult( displays.FirstOrDefault( ) );
    }

    public Task<string?> OpenDrawingAsync( Avalonia.Controls.Window owner ) => throw new NotSupportedException( );

    public Task<string?> SaveFileAsync( Avalonia.Controls.Window owner, string title, string extension, string suggestedPath )
    {
        throw new NotSupportedException( );
    }

    public Task<UnsavedDecision> ConfirmUnsavedAsync( Avalonia.Controls.Window owner )
    {
        if ( confirm is null )
        {
            throw new NotSupportedException( );
        }

        return Task.FromResult( confirm( ) );
    }
}
