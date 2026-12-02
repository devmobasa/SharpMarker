using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using SharpMarker.Config;

namespace SharpMarker.DesktopPreview.Tests;

public sealed class LifecycleFilesTests
{
    [AvaloniaFact]
    public async Task OpenAfterSleepCanReplaceTheDocumentButCannotRevealIt( )
    {
        var dialogs = new LifecycleDialogs( );
        dialogs.Decision.SetResult( UnsavedDecision.Discard );
        using var host = new LifecycleTestHost( dialogs );
        using var original = new PreviewSession( );
        original.AddTestScene( );
        var path = host.File( "open.wayscriber" );
        SavedDrawings.Save( path, original.Snapshot );
        var opening = host.Panel.OpenDrawingAsync( );
        host.Source.Send( PreviewLifecycleSignal.MachineSleep );
        host.Source.Send( PreviewLifecycleSignal.MachineWake );
        EditingTestHost.Pump( );
        dialogs.Opened.SetResult( path );
        await opening;
        Assert.False( host.Panel.IsInkVisible );
        Assert.Single( host.Session.Snapshot.Document.Active.Shapes );
        host.Panel.ToggleDrawing( );
        EditingTestHost.Pump( );
        Assert.True( host.Panel.IsDrawing );
    }

    [AvaloniaFact]
    [Trait( "Category", "WindowsKnownFailure" )]
    public async Task OrdinaryDialogFocusLossStillAllowsASuccessfulOpenToReveal( )
    {
        var dialogs = new LifecycleDialogs( );
        dialogs.Decision.SetResult( UnsavedDecision.Discard );
        using var host = new LifecycleTestHost( dialogs );
        using var original = new PreviewSession( );
        original.AddTestScene( );
        var path = host.File( "open.wayscriber" );
        SavedDrawings.Save( path, original.Snapshot );
        var opening = host.Panel.OpenDrawingAsync( );
        host.Source.Send( PreviewLifecycleSignal.FocusLost );
        EditingTestHost.Pump( );
        dialogs.Opened.SetResult( path );
        await opening;
        EditingTestHost.Pump( );
        Assert.True( host.Panel.IsDrawing );
    }

    [AvaloniaFact]
    public async Task RecoverySuspendedDuringControllerReplacementCannotRevealOrEchoDraw( )
    {
        using var host = new LifecycleTestHost( );
        using var original = new PreviewSession( );
        original.AddTestScene( );
        await using ( var store = PreviewRecoveryStore.Open( Path.GetDirectoryName( host.SettingsPath )! ) )
        {
            store.Load( );
            await store.SaveAsync( new( 1, original.Snapshot, null, true ) );
        }

        var suspended = false;
        host.Session.DrawingChanged += ( ) =>
        {
            if ( !suspended )
            {
                suspended = true;
                host.Source.Send( PreviewLifecycleSignal.SessionInactive );
                host.Source.Send( PreviewLifecycleSignal.SessionActive );
                EditingTestHost.Pump( );
            }
        };

        await host.Panel.InitializeRecoveryAsync( );
        Assert.True( suspended );
        Assert.True( host.Session.HasChanges );
        Assert.False( host.Panel.IsInkVisible );
        await host.Panel.CloseRecoveryAsync( );
    }

    [AvaloniaFact]
    [Trait( "Category", "WindowsKnownFailure" )]
    public async Task SleepDuringSaveRetainsTheSnapshotAndDoesNotRevealAfterWake( )
    {
        var dialogs = new LifecycleDialogs( );
        using var host = new LifecycleTestHost( dialogs );
        PreviewTestSteps.BeginText( host.Session );
        var saving = host.Panel.SaveDrawingAsync( );
        host.Source.Send( PreviewLifecycleSignal.DisplaysSleep );
        host.Source.Send( PreviewLifecycleSignal.DisplaysWake );
        EditingTestHost.Pump( );
        var path = host.File( "saved.wayscriber" );
        dialogs.Saved.SetResult( path );
        await saving;
        Assert.False( host.Panel.IsInkVisible );
        Assert.False( host.Session.HasChanges );
        var saved = SavedDrawings.Load( path );
        Assert.Equal( "typed", Assert.Single( saved.Document.Active.Shapes.OfType<SharpMarker.Domain.TextShape>( ) ).Text );
    }

    [AvaloniaFact]
    public async Task LifecycleDuringCancelledQuitDoesNotRevealAndAllowsALaterExplicitDraw( )
    {
        var dialogs = new LifecycleDialogs( );
        using var host = new LifecycleTestHost( dialogs );
        var quitting = host.Panel.RequestQuitAsync( );
        host.Source.Send( PreviewLifecycleSignal.MachineSleep );
        host.Source.Send( PreviewLifecycleSignal.MachineWake );
        EditingTestHost.Pump( );
        dialogs.Decision.SetResult( UnsavedDecision.Cancel );
        await quitting;
        Assert.False( host.Panel.IsInkVisible );
        host.Panel.ToggleDrawing( );
        EditingTestHost.Pump( );
        Assert.True( host.Panel.IsDrawing );
    }

    [AvaloniaFact]
    public async Task RecoveryStartedDuringAFileActionCannotStrandAQuitWaitingForIt( )
    {
        var dialogs = new LifecycleDialogs( );
        dialogs.Decision.SetResult( UnsavedDecision.Discard );
        using var directory = new PreviewTemporaryDirectory( );
        var quits = 0;
        var panel = PanelTestFactory.Create( true, ( ) => quits++, dialogs: dialogs, settingsPath: directory.File( "settings.json" ) );
        try
        {
            panel.Show( );
            EditingTestHost.Pump( );
            var saving = panel.SaveDrawingAsync( );
            var quitting = panel.RequestQuitAsync( );
            var recovering = panel.InitializeRecoveryAsync( );

            dialogs.Saved.SetResult( null );
            await saving;
            await Task.WhenAny( quitting, Task.Delay( TimeSpan.FromSeconds( QuitWaitSeconds ), TestContext.Current.CancellationToken ) );
            await recovering.WaitAsync( TimeSpan.FromSeconds( QuitWaitSeconds ), TestContext.Current.CancellationToken );

            Assert.True( quitting.IsCompletedSuccessfully );
            Assert.Equal( 1, quits );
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
    public async Task PendingFileDialogsCannotRestoreInputOrInkAfterDisposal( bool save )
    {
        var dialogs = new LifecycleDialogs( );
        using var host = new LifecycleTestHost( dialogs );
        var pending = save ? host.Panel.SaveDrawingAsync( ) : host.Panel.OpenDrawingAsync( );
        host.Panel.Dispose( );
        dialogs.Opened.TrySetResult( host.File( "absent.wayscriber" ) );
        dialogs.Saved.TrySetResult( host.File( "absent.wayscriber" ) );
        await pending;
        Assert.False( host.Panel.IsInkVisible );
        Assert.Null( host.Session.Target );
        Assert.False( File.Exists( host.File( "absent.wayscriber" ) ) );
    }

    private sealed class LifecycleDialogs : IPreviewDialogs
    {
        internal TaskCompletionSource<string?> Opened { get; } = new( TaskCreationOptions.RunContinuationsAsynchronously );

        internal TaskCompletionSource<string?> Saved { get; } = new( TaskCreationOptions.RunContinuationsAsynchronously );

        internal TaskCompletionSource<UnsavedDecision> Decision { get; } = new( TaskCreationOptions.RunContinuationsAsynchronously );

        public Task<string?> OpenDrawingAsync( Window owner ) => Opened.Task;

        public Task<string?> SaveFileAsync( Window owner, string title, string extension, string suggestedPath ) => Saved.Task;

        public Task<UnsavedDecision> ConfirmUnsavedAsync( Window owner ) => Decision.Task;
    }

    private const int QuitWaitSeconds = 5;
}
