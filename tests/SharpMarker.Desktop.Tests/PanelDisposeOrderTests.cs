using Avalonia.Headless.XUnit;
using Avalonia.Platform;
using SharpMarker.Config;
using SharpMarker.Config.Storage;
using SharpMarker.Domain;
using SharpMarker.Interaction;
using SharpMarker.Interaction.Operations;

namespace SharpMarker.Desktop.Tests;

public sealed class PanelDisposeOrderTests
{
    [AvaloniaFact]
    public async Task DisposeRunsObservableShutdownStepsInOrderAndIsIdempotent( )
    {
        var events = new List<string>( );
        var recording = false;
        var recoveryLockedAtShortcutDispose = false;
        var recoveryLockedAtOverlayClosed = false;
        var settingsCompletedAtReleaseInput = false;

        using var directory = new PreviewTemporaryDirectory( );
        var settingsPath = directory.File( "settings.json" );
        var profile = AppPaths.ForProfile( directory.Root );
        var lockPath = profile.DefaultSession + ".active.lock";
        using ( var seed = new SharpMarker.Services.Persistence.SessionStore( profile.DefaultSession ) )
        {
            var saved = seed.Save( Session.Create( ), 0 );
            Assert.True( saved.Success );
            saved.Value!.Dispose( );
        }

        new OnboardingStore( profile.Onboarding ).Load( existingProfile: true );

        var time = new ReadinessTestTime( );
        var platform = new TrackingPlatformSettings( "en" );
        var recorder = new RecordingScreenRecording( ( ) => Record( events, recording, "recording.shutdown" ) );
        using var session = new PreviewSession( new PreviewSessionServices
        {
            Time = time,
            PlatformSettings = platform,
            ScreenCapture = null,
            ScreenRecording = recorder
        } );

        var displays = new FakeDisplays( );
        displays.InputChanged = drawing =>
        {
            if ( !drawing )
            {
                Record( events, recording, "display.set-input:false" );
            }
        };

        var lifecycle = new RecordingLifecycleSource( ( ) => Record( events, recording, "lifecycle.dispose" ) );
        PreviewPanel? panel = null;

        IPreviewShortcutRegistration? RegisterShortcut( PreviewShortcut gesture, Action pressed, out int status, Action? released )
        {
            status = 0;

            return new RecordingRegistration(
                ( ) => Record( events, recording, "shortcut.reset-held" ),
                ( ) =>
                {
                    if ( recording )
                    {
                        recoveryLockedAtShortcutDispose = NativeFiles.IsLocked( lockPath );
                        events.Add( "shortcut.dispose" );
                    }
                } );
        }

        IPreviewShortcutRegistration? RegisterTemporaryF6( Action pressed, out int status )
        {
            status = 0;

            return new RecordingRegistration(
                ( ) => { },
                ( ) =>
                {
                    if ( recording )
                    {
                        settingsCompletedAtReleaseInput = panel!.SettingsSaved.IsCompleted;
                        events.Add( "temporary-f6.dispose" );
                    }
                } );
        }

        panel = new PreviewPanel( new PreviewPanelOptions( Windowed: false ) { SettingsPath = settingsPath }, ( ) => { }, session,
            new PreviewPanelServices
            {
                Lifecycle = lifecycle,
                Displays = displays,
                Composition = new ImmediateComposition( ),
                ShortcutRegister = RegisterShortcut,
                TemporaryF6 = RegisterTemporaryF6,
                Time = time
            } );

        using var lifetimeRegistration = session.Links.Lifetime.Register( ( ) => Record( events, recording, "session.links-lifetime-canceled" ) );
        session.DrawingChanged += ( ) => Record( events, recording, "session.drawing-changed" );
        panel.DrawingWindow.Closed += ( _, _ ) =>
        {
            if ( recording )
            {
                recoveryLockedAtOverlayClosed = NativeFiles.IsLocked( lockPath );
                events.Add( "overlay.closed" );
            }
        };

        try
        {
            panel.Show( );
            EditingTestHost.Pump( );
            await panel.InitializeRecoveryAsync( );
            await panel.Shortcuts.InitializeShortcutAsync( );
            Assert.True( NativeFiles.IsLocked( lockPath ) );

            panel.PassThrough( );
            EditingTestHost.Pump( );
            Assert.True( panel.IsInkVisible );
            Assert.True( platform.HasSubscriber );

            recording = true;

            // act
            panel.Dispose( );

            // assert
            string[] expected =
            [
                "temporary-f6.dispose",
                "display.set-input:false",
                "lifecycle.dispose",
                "shortcut.reset-held",
                "shortcut.dispose",
                "overlay.closed",
                "session.links-lifetime-canceled",
                "recording.shutdown"
            ];

            Assert.Equal( expected, events );
            Assert.True( settingsCompletedAtReleaseInput );
            Assert.True( recoveryLockedAtShortcutDispose );
            Assert.False( recoveryLockedAtOverlayClosed );
            Assert.Equal( 0, lifecycle.Subscribers );
            Assert.Equal( 1, lifecycle.Disposals );
            Assert.False( platform.HasSubscriber );
            Assert.False( panel.DrawingWindow.IsVisible );

            // second dispose is a no-op
            panel.Dispose( );

            Assert.Equal( expected, events );
            Assert.Equal( 1, lifecycle.Disposals );
        }
        finally
        {
            panel.Dispose( );
            panel.Close( );
        }
    }

    [AvaloniaFact]
    public async Task DisposeFinishesTextAfterLifecycleDisposalAndBeforeShortcutDisposal( )
    {
        var events = new List<string>( );
        var recording = false;

        using var directory = new PreviewTemporaryDirectory( );
        var settingsPath = directory.File( "settings.json" );
        var time = new ReadinessTestTime( );
        using var session = new PreviewSession( new PreviewSessionServices { Time = time } );
        var lifecycle = new RecordingLifecycleSource( ( ) => Record( events, recording, "lifecycle.dispose" ) );

        IPreviewShortcutRegistration? RegisterShortcut( PreviewShortcut gesture, Action pressed, out int status, Action? released )
        {
            status = 0;

            return new RecordingRegistration(
                ( ) => Record( events, recording, "shortcut.reset-held" ),
                ( ) => Record( events, recording, "shortcut.dispose" ) );
        }

        using var panel = PanelTestFactory.Create( windowed: true, ( ) => { }, session,
            settingsPath: settingsPath, lifecycleSource: lifecycle, shortcutRegister: RegisterShortcut, readinessTime: time );

        session.DrawingChanged += ( ) => Record( events, recording, "session.drawing-changed" );
        panel.DrawingWindow.Closed += ( _, _ ) => Record( events, recording, "overlay.closed" );

        try
        {
            panel.Show( );
            EditingTestHost.Pump( );
            await panel.Shortcuts.InitializeShortcutAsync( );
            PreviewTestSteps.BeginText( session );
            recording = true;

            // act
            panel.Dispose( );

            // assert
            string[] expected =
            [
                "lifecycle.dispose",
                "shortcut.reset-held",
                "session.drawing-changed",
                "shortcut.dispose",
                "overlay.closed"
            ];

            Assert.Equal( expected, events );
            Assert.Equal( "typed", Assert.Single( session.Snapshot.Document.Active.Shapes.OfType<TextShape>( ) ).Text );
        }
        finally
        {
            panel.Dispose( );
            panel.Close( );
        }
    }

    [AvaloniaFact]
    public async Task DisposeClearsPanelHooksAndDetachesSessionEvents( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        using var session = new PreviewSession( );
        var lifecycle = new RecordingLifecycleSource( ( ) => { } );
        using var panel = PanelTestFactory.Create( windowed: true, ( ) => { }, session,
            settingsPath: directory.File( "settings.json" ), lifecycleSource: lifecycle );

        try
        {
            panel.Show( );
            EditingTestHost.Pump( );
            await panel.InitializeRecoveryAsync( );

            Assert.NotNull( session.ExportGeometryRequested );
            Assert.NotNull( session.CaptureTargetRequested );
            Assert.NotNull( session.RecordingDisplayRequested );
            Assert.NotNull( session.SampleLocationRequested );
            Assert.NotNull( session.RetainAssetsRequested );
            Assert.NotNull( session.ReloadImageRequested );
            Assert.NotNull( session.ImageFileRequested );
            Assert.NotNull( session.PdfFileRequested );
            Assert.NotNull( session.VectorFileRequested );
            Assert.NotNull( session.CompanionRequested );

            session.AddTestScene( );
            var statusBeforeDispose = panel.DrawingStatus;

            // act
            panel.Dispose( );

            // assert: hooks cleared by PreviewPanel.Dispose
            Assert.Null( session.ExportGeometryRequested );
            Assert.Null( session.CaptureTargetRequested );
            Assert.Null( session.RecordingDisplayRequested );
            Assert.Null( session.SampleLocationRequested );
            Assert.Null( session.RetainAssetsRequested );
            Assert.Null( session.ReloadImageRequested );
            Assert.Null( session.ImageFileRequested );
            Assert.Null( session.PdfFileRequested );
            Assert.Null( session.VectorFileRequested );
            Assert.Null( session.CompanionRequested );

            // hooks cleared by PreviewCanvas.Dispose (runs last inside PreviewPanel.Dispose)
            Assert.Null( session.DiagnosticsRequested );
            Assert.Null( session.DebugTextRequested );
            Assert.Null( session.RecognitionTextRequested );
            Assert.Null( session.SampleFrameRequested );

            // hooks currently left set by PreviewPanel.Dispose
            Assert.NotNull( session.DisplayCaptureTargetRequested );
            Assert.NotNull( session.DisplayRegionVisibleRequested );
            Assert.NotNull( session.DisplayRegionAlignmentRequested );
            Assert.NotNull( session.Profile.OverlayShowing );

            // post-dispose session events no longer invoke panel handlers
            session.RequestHide( );
            session.MarkSaved( session.Snapshot );
            lifecycle.Send( PreviewLifecycleSignal.MachineSleep );
            EditingTestHost.Pump( );

            Assert.Equal( statusBeforeDispose, panel.DrawingStatus );
            Assert.False( panel.IsInkVisible );
        }
        finally
        {
            panel.Dispose( );
            panel.Close( );
        }
    }

    [AvaloniaFact]
    public async Task DisposeDrainsPendingProfileWritesBeforeReturning( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var session = new PreviewSession( );
        using var panel = PanelTestFactory.Create( windowed: true, ( ) => { }, session,
            settingsPath: directory.File( "settings.json" ) );

        try
        {
            panel.Show( );
            EditingTestHost.Pump( );
            await panel.InitializeRecoveryAsync( );

            var config = session.Controller.State.Config;
            var moved = config.Passthrough with { ChipPosition = PassthroughChipPosition.BottomLeft };
            session.Apply( Outcome.With( new SaveConfiguration( config with { Passthrough = moved } ) ) );

            panel.Dispose( );

            Assert.True( panel.SettingsSaved.IsCompletedSuccessfully );
            var restored = new PreviewProfile( directory.Root ).Load( );
            Assert.Equal( PassthroughChipPosition.BottomLeft, restored.Authored.Passthrough.ChipPosition );
        }
        finally
        {
            await panel.SettingsSaved;
            panel.Dispose( );
            panel.Close( );
        }
    }

    [AvaloniaFact]
    public void DisposeCancelsPendingShowingSoDeferredFrameDoesNotActivate( )
    {
        using var host = new DisplayTestHost( );
        host.Panel.ToggleDrawing( );
        EditingTestHost.Pump( );
        Assert.NotEmpty( host.Composition.Pending );

        host.Panel.Dispose( );

        while ( host.Composition.Pending.TryDequeue( out var frame ) )
        {
            frame.SetResult( );
            EditingTestHost.Pump( );
        }

        Assert.False( host.Panel.IsInkVisible );
        Assert.False( host.Panel.IsDrawing );
    }

    private static void Record( List<string> events, bool recording, string step )
    {
        if ( recording )
        {
            events.Add( step );
        }
    }

    private sealed class RecordingLifecycleSource( Action onDispose ) : IPreviewLifecycleSource
    {
        private Action<PreviewLifecycleSignal>? _changed;

        internal int Subscribers { get; private set; }

        internal int Disposals { get; private set; }

        public event Action<PreviewLifecycleSignal> Changed
        {
            add
            {
                _changed += value;
                Subscribers++;
            }
            remove
            {
                _changed -= value;
                Subscribers--;
            }
        }

        internal void Send( PreviewLifecycleSignal signal ) => _changed?.Invoke( signal );

        public void Dispose( )
        {
            Disposals++;
            onDispose( );
        }
    }

    private sealed class RecordingRegistration( Action onResetHeld, Action onDispose ) : IPreviewShortcutRegistration
    {
        public void ResetHeld( ) => onResetHeld( );

        public void ResetForLifecycle( )
        {
        }

        public void Dispose( ) => onDispose( );
    }

    private sealed class TrackingPlatformSettings( string language ) : DefaultPlatformSettings
    {
        public override string PreferredApplicationLanguage => language;

        public override event EventHandler? PreferredApplicationLanguageChanged;

        internal bool HasSubscriber => PreferredApplicationLanguageChanged is not null;
    }

    private sealed class RecordingScreenRecording( Action onShutdown ) : IPreviewScreenRecording
    {
        public bool AuthorizeExplicit( ) => true;

        public Task<OperationCompletion<RecordingBegun>> StartAsync( bool remember,
            Func<uint?, CancellationToken, Task<PreviewCaptureTarget?>> choose, Action ended, CancellationToken stop ) =>
            Task.FromResult( OperationCompletion<RecordingBegun>.Noted( WorkerNoticeId.OperationCanceled ) );

        public Task<OperationCompletion<OperationMessage>> FinishAsync( bool recover, CaptureConfig capture, CancellationToken stop ) =>
            Task.FromResult( OperationCompletion<OperationMessage>.Noted( WorkerNoticeId.OperationCanceled ) );

        public Task<bool> FindAsync( ) => Task.FromResult( false );

        public Task DiscardAsync( ) => Task.CompletedTask;

        public Task AbandonAsync( ) => Task.CompletedTask;

        public Task ShutdownAsync( )
        {
            onShutdown( );

            return Task.CompletedTask;
        }
    }
}
