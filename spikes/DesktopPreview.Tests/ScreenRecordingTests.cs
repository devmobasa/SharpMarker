using Avalonia.Headless.XUnit;
using SharpMarker.Config;
using SharpMarker.Interaction;
using SharpMarker.Platform.Mac;

namespace SharpMarker.DesktopPreview.Tests;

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
        using var files = new PreviewTemporaryDirectory( );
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
        using var files = new PreviewTemporaryDirectory( );
        var native = new RecordingTestBackend { HoldFirstFrame = true };
        using var session = ScreenRecordingLifetimeTests.Session( files, native );
        using var panel = new PreviewPanel( true, ( ) => { }, session, new RecordingPickerDialogs( ), files.File( "settings.json" ),
            displays: new FakeDisplays( ), composition: new ImmediateComposition( ), readinessTime: new ReadinessTestTime( ), profileAvailable: false,
            windowedSample: false );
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
    }

    [AvaloniaFact]
    public async Task ChooserCompletionCannotStartTheReplacementController( )
    {
        using var files = new PreviewTemporaryDirectory( );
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

    [AvaloniaFact]
    public async Task NormalQuitWaitsForTheWriterBeforeExiting( )
    {
        using var files = new PreviewTemporaryDirectory( );
        var native = new RecordingTestBackend( );
        using var session = ScreenRecordingLifetimeTests.Session( files, native );
        var exited = false;
        using var panel = PanelTestFactory.Create( true, ( ) => exited = true, session, new RecordingPickerDialogs( ), files.File( "settings.json" ) );
        panel.Show( );
        EditingTestHost.Pump( );
        session.MarkSaved( session.Snapshot );
        ScreenRecordingLifetimeTests.Begin( session );
        await native.Started.Task;
        await session.RecordingWork;
        native.Stream.StopWait = new( TaskCreationOptions.RunContinuationsAsynchronously );
        var quitting = panel.RequestQuitAsync( );
        await native.Stream.StopStarted.Task;
        Assert.False( exited );
        native.Stream.StopWait.SetResult( );
        await quitting;
        Assert.True( exited );
        Assert.Equal( 1, native.Stream.Stops );
        await session.RecordingCleanup;
        panel.Close( );
    }
}

internal sealed class RecordingPickerDialogs : IPreviewDialogs, IPreviewRecordingPicker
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

    public Task<UnsavedDecision> ConfirmUnsavedAsync( Avalonia.Controls.Window owner ) => throw new NotSupportedException( );
}
