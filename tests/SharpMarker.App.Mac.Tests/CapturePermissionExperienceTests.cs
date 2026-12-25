using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction;
using SharpMarker.Platform.Mac;

namespace SharpMarker.App.Mac.Tests;

public sealed class CapturePermissionExperienceTests
{
    [AvaloniaFact]
    public async Task InlinePermissionControlsUseTheLanguageWhenTheDenialArrives( )
    {
        using var files = new ExportTestDirectory( );
        var backend = new FakeMacCaptureBackend { Granted = false };
        using var session = Create( files, backend, out _ );
        var controls = new StackPanel( );
        session.Execute( CommandNames.CaptureFileFull );
        await session.CaptureWork;
        session.Apply( session.Controller.ApplyInterfaceLanguage( UiText.SimplifiedChinese ) );

        Assert.True( PreviewPermissionHelper.UpdateInlineControls( controls, session, ( ) => { } ) );
        var caption = Assert.IsType<TextBlock>( controls.Children[0] );

        Assert.Contains( "屏幕录制", caption.Text );
    }

    [Theory]
    [InlineData( "/Applications/Wayscriber.app/Contents/MacOS/Wayscriber", "/Applications/Wayscriber.app" )]
    [InlineData( "/tmp/Wayscriber.app/Other/bin/Wayscriber", null )]
    [InlineData( "/tmp/wayscriber", null )]
    public void TheGrantHelperOnlyOffersToDragAndRelaunchAnAppBundle( string executable, string? bundle )
    {
        Assert.SkipWhen( OperatingSystem.IsWindows( ), "These are macOS bundle paths." );

        Assert.Equal( bundle, PreviewPermissionHelper.BundlePath( executable ) );
    }

    [AvaloniaTheory]
    [InlineData( CommandNames.CaptureFileFull )]
    [InlineData( CommandNames.CopyAnnotatedScreenPng )]
    public async Task ExplicitCaptureActivatesAndRequestsOnOwnerBeforeSuppressionOrAcquisition( string command )
    {
        using var files = new ExportTestDirectory( );
        var backend = new FakeMacCaptureBackend { Granted = false, GrantOnRequest = true };
        using var session = Create( files, backend, out _ );
        var owner = Environment.CurrentManagedThreadId;
        var activated = false;
        session.CaptureActivationRequested = ( ) =>
        {
            Assert.Equal( owner, Environment.CurrentManagedThreadId );
            activated = true;

            return Task.CompletedTask;
        };
        backend.Requesting = ( ) =>
        {
            Assert.Equal( owner, Environment.CurrentManagedThreadId );
            Assert.True( activated );
            Assert.Equal( 0, backend.Captures );
            Assert.Contains( "processes the pixels on this Mac", session.Notice, StringComparison.Ordinal );
        };
        session.AcquisitionRequested += ( ) =>
        {
            Assert.True( activated );
            Assert.Equal( 1, backend.Requests );

            return null!;
        };
        session.Execute( command );
        await session.CaptureWork;

        Assert.True( activated );
        Assert.Equal( 1, backend.Requests );
        Assert.Equal( 1, backend.Captures );
    }

    [AvaloniaFact]
    public async Task FreezeRetryActivatesAndAuthorizesBeforeTheShortDeadlineIsAdmitted( )
    {
        using var files = new ExportTestDirectory( );
        var backend = new FakeMacCaptureBackend { Granted = false, GrantOnRequest = true };
        using var session = Create( files, backend, out _ );
        session.Execute( CommandNames.ToggleFreeze );
        await session.CaptureWork;
        Assert.Equal( 0, backend.Requests );
        var activated = false;
        session.CaptureActivationRequested = ( ) =>
        {
            activated = true;

            return Task.CompletedTask;
        };
        backend.Requesting = ( ) =>
        {
            Assert.True( activated );
            Assert.False( session.Controller.State.Operations.IsBusy( OperationSlot.ZoomFreeze ) );
        };
        session.RetryScreenCapture( );
        await session.CaptureWork;
        Assert.True( activated );
        Assert.Equal( 1, backend.Captures );
    }

    [AvaloniaFact]
    public async Task SamplingWaitsForOwnerActivationBeforeRequestingOrReadingPixels( )
    {
        using var files = new ExportTestDirectory( );
        var backend = new FakeMacCaptureBackend { Granted = false, GrantOnRequest = true };
        using var session = Create( files, backend, out _ );
        var activation = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );
        session.CaptureActivationRequested = ( ) => activation.Task;
        var owner = Environment.CurrentManagedThreadId;
        backend.Requesting = ( ) => Assert.Equal( owner, Environment.CurrentManagedThreadId );
        ScreenSamplingTests.Pick( session, TestValues.SamplePoint );
        var work = session.CaptureWork;
        Assert.Equal( 0, backend.Requests );
        Assert.Equal( 0, backend.Captures );

        activation.SetResult( );
        await work;
        Assert.Equal( 1, backend.Requests );
        Assert.Equal( 1, backend.Captures );
    }

    [AvaloniaFact]
    public async Task RecordingResolvesPermissionBeforeSuppressionAndChooser( )
    {
        using var files = new PreviewTemporaryDirectory( );
        var backend = new RecordingTestBackend { Granted = false };
        using var session = ScreenRecordingLifetimeTests.Session( files, backend );
        var activated = false;
        session.CaptureActivationRequested = ( ) =>
        {
            activated = true;

            return Task.CompletedTask;
        };
        session.AcquisitionRequested += ( ) =>
        {
            Assert.True( activated );
            Assert.Equal( 1, backend.Permissions );

            return null!;
        };
        ScreenRecordingLifetimeTests.Begin( session );
        await session.RecordingWork;
        Assert.True( activated );
        Assert.Equal( 1, backend.Permissions );
        Assert.Null( backend.Target );
        await session.ShutdownRecordingAsync( );
    }

    [AvaloniaFact]
    public async Task GrantWhileSettingsIsOpenClearsTheDenialAndReturnsToWayscriber( )
    {
        using var files = new ExportTestDirectory( );
        var backend = new FakeMacCaptureBackend { Granted = false };
        using var session = Create( files, backend, out var launches );
        var restored = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );
        var reopened = 0;
        session.CaptureActivationRequested = ( ) =>
        {
            reopened++;

            return Task.CompletedTask;
        };
        session.HostNoticeChanged += message =>
        {
            if ( message == MacCapturePermissionText.For( UiLanguageNames.English ).Granted )
            {
                restored.TrySetResult( );
            }
        };

        session.Execute( CommandNames.CaptureFileFull );
        await session.CaptureWork;
        Assert.Single( launches );
        Assert.True( session.CapturePermissionDenied );

        backend.Granted = true;
        await restored.Task.WaitAsync( TimeSpan.FromSeconds( 3 ) );

        Assert.False( session.CapturePermissionDenied );
        Assert.Equal( 2, reopened );
        Assert.Equal( 0, backend.Captures );
    }

    [AvaloniaFact]
    public async Task ClosingTheHelperEndsItsWatchBeforeALaterGrant( )
    {
        using var files = new ExportTestDirectory( );
        var backend = new FakeMacCaptureBackend { Granted = false };
        using var session = Create( files, backend, out _ );
        var owner = new Window( );
        PreviewPermissionHelper? helper = null;
        session.CaptureSettings.ShowHelper = text => helper = PreviewPermissionHelper.Show( owner, text, ( ) => Task.CompletedTask );
        var activations = 0;
        session.CaptureActivationRequested = ( ) =>
        {
            activations++;

            return Task.CompletedTask;
        };
        var watching = session.OpenCaptureSettingsAsync( );

        Assert.NotNull( helper );
        helper.Dispose( );
        backend.Granted = true;
        await watching.WaitAsync( TimeSpan.FromSeconds( TestValues.SettingsFailureTimeoutSeconds ) );

        Assert.Equal( 0, activations );
    }

    [AvaloniaFact]
    public async Task RepeatedPermissionRequestsUseOneWatcher( )
    {
        using var files = new ExportTestDirectory( );
        var backend = new FakeMacCaptureBackend { Granted = false };
        using var session = Create( files, backend, out var launches );

        var first = session.OpenCaptureSettingsAsync( );
        var second = session.OpenCaptureSettingsAsync( );
        backend.Granted = true;
        await Task.WhenAll( first, second ).WaitAsync( TimeSpan.FromSeconds( TestValues.SettingsFailureTimeoutSeconds ) );

        Assert.Same( first, second );
        Assert.Single( launches );
    }

    [AvaloniaFact]
    public async Task GrantWhileAnotherAppIsInFrontClearsTheDenialWithoutActivatingWayscriber( )
    {
        using var files = new ExportTestDirectory( );
        var backend = new FakeMacCaptureBackend { Granted = false };
        using var session = Create( files, backend, out var launches );
        session.CaptureSettings.MayReturnFocus = ( ) => false;
        var activations = 0;
        session.CaptureActivationRequested = ( ) =>
        {
            activations++;

            return Task.CompletedTask;
        };
        session.Execute( CommandNames.CaptureFileFull );
        await session.CaptureWork;
        Assert.True( session.CapturePermissionDenied );

        backend.Granted = true;
        await session.OpenCaptureSettingsAsync( );

        Assert.False( session.CapturePermissionDenied );
        Assert.Equal( 1, activations );
        Assert.Single( launches );
    }

    [AvaloniaFact]
    public async Task DenialOpensThePaneOnceAndPublishesRelaunchInstructionsInTheOverlay( )
    {
        using var files = new ExportTestDirectory( );
        var backend = new FakeMacCaptureBackend { Granted = false };
        using var session = Create( files, backend, out var launches );
        session.Execute( CommandNames.CaptureFileFull );
        await session.CaptureWork;
        session.RetryScreenCapture( );
        await session.CaptureWork;

        Assert.Equal( new[] { "x-apple.systempreferences:com.apple.preference.security?Privacy_ScreenCapture" }, launches );
        Assert.True( session.CapturePermissionDenied );
        Assert.Equal( session.Notice, session.Controller.State.Notices.Text );
        Assert.Contains( "enable Wayscriber", session.Notice, StringComparison.Ordinal );
        Assert.Contains( "quit and reopen", session.Notice, StringComparison.Ordinal );
        Assert.Equal( 0, backend.Captures );
    }

    [AvaloniaFact]
    public async Task EveryNativeMenuOffersRecoveryOnlyWhileAccessIsMissingIncludingDuringDraw( )
    {
        using var files = new ExportTestDirectory( );
        var backend = new FakeMacCaptureBackend { Granted = false };
        using var session = Create( files, backend, out var launches );
        using var panel = PanelTestFactory.Create( true, ( ) => { }, session );
        using var marker = new PreviewMenu( Application.Current!, panel, session );
        var trayMenu = marker.CreateMenu( );
        var menus = OperatingSystem.IsMacOS( ) ? new[] { trayMenu, NativeMenu.GetMenu( Application.Current! )! } : [trayMenu];
        Assert.All( menus, menu => Assert.Equal( 2, RecoveryItems( menu ).Count( ) ) );
        panel.Show( );
        panel.PassThrough( );
        panel.ToggleDrawing( );
        EditingTestHost.Pump( );
        Assert.True( panel.IsDrawing );
        Assert.All( menus, menu => Assert.Equal( 2, RecoveryItems( menu ).Count( ) ) );

        session.Execute( CommandNames.CaptureFileFull );
        await session.CaptureWork;
        Assert.All( menus, menu => Assert.Equal( 2, RecoveryItems( menu ).Count( ) ) );
        var settings = RecoveryItems( menus[0] ).Single( item => item.Header == "Open Screen Recording settings…" );
        settings.Command!.Execute( null );
        Assert.Single( launches );

        backend.Granted = true;
        Assert.Empty( RecoveryItems( marker.CreateMenu( ) ) );
        var retry = RecoveryItems( menus[0] ).Single( item => item.Header == "Retry capture" );
        retry.Command!.Execute( null );
        await session.CaptureWork;
        Assert.All( menus, menu => Assert.Empty( RecoveryItems( menu ) ) );
        panel.Dispose( );
        panel.Close( );
    }

    private static IEnumerable<NativeMenuItem> RecoveryItems( NativeMenu menu ) => menu.Items
        .OfType<NativeMenuItem>( )
        .Where( item => item.IsVisible && item.Header is "Open Screen Recording settings…" or "Retry capture" );

    [AvaloniaTheory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task CancelledActivationCannotRequestPermissionOpenSettingsOrStartAcquisition( bool sample )
    {
        using var files = new ExportTestDirectory( );
        var backend = new FakeMacCaptureBackend { Granted = false, GrantOnRequest = true };
        using var session = Create( files, backend, out var launches );
        var activation = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );
        session.CaptureActivationRequested = ( ) => activation.Task;
        if ( sample )
        {
            ScreenSamplingTests.Pick( session, TestValues.SamplePoint );
        }
        else
        {
            session.Execute( CommandNames.CaptureFileFull );
        }

        var work = session.CaptureWork;
        session.Handle( new KeyEvent( session.Now, KeyCode.Escape, "", true, false, Modifiers.None ) );
        activation.SetResult( );
        await work;
        Assert.Equal( 0, backend.Requests );
        Assert.Equal( 0, backend.Captures );
        Assert.Empty( launches );
        Assert.False( session.Controller.State.Operations.IsBusy( OperationSlot.Capture ) );
        Assert.False( session.Controller.State.Operations.IsBusy( OperationSlot.ColorSample ) );
    }

    private static PreviewSession Create( ExportTestDirectory files, FakeMacCaptureBackend backend, out List<string> launches,
        IPreviewLauncher? launcher = null )
    {
        var targets = new List<string>( );
        launches = targets;
        var opening = launcher ?? new PreviewLauncher( ( arguments, _ ) =>
        {
            targets.Add( arguments.Last( ) );

            return Task.CompletedTask;
        } );
        var clipboard = new ExportTestClipboard( );
        var session = new PreviewSession( new PreviewSessionServices
        {
            Time = new ReadinessTestTime( ),
            ImageClipboard = clipboard,
            Launcher = opening,
            ScreenCapture = new PreviewScreenCapture( new( backend ), clipboard )
        } );
        session.CaptureTargetRequested = ( ) => ScreenCaptureTests.PreviewTarget;
        session.ApplyPreferences( session.Preferences with { Authored = session.Preferences.Authored with { Capture = files.Config } } );
        session.Resize( new( TestValues.CanvasWidthPoints, TestValues.CanvasHeightPoints ), 1 );

        return session;
    }

    [AvaloniaTheory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task PermissionEntrypointsRejectWorkersBeforeCallingNativeAdapters( bool recording )
    {
        using var files = new PreviewTemporaryDirectory( );
        var captureBackend = new FakeMacCaptureBackend { Granted = false };
        var capture = new PreviewScreenCapture( new( captureBackend ), new ExportTestClipboard( ) );
        var recordingBackend = new RecordingTestBackend { Granted = false };
        var recorder = new PreviewScreenRecording( files.Root, recordingBackend, files.Root );
        Action request = ( ) => capture.AuthorizeBackgroundCapture( );
        if ( recording )
        {
            request = ( ) => recorder.AuthorizeExplicit( );
        }

        await Task.Run( ( ) => Assert.Throws<InvalidOperationException>( request ) );
        Assert.Equal( 0, captureBackend.Requests );
        Assert.Equal( 0, recordingBackend.Permissions );
    }

    [AvaloniaFact]
    public async Task HidingDuringRetryActivationCannotRequestAccessOrResumeFreeze( )
    {
        using var files = new ExportTestDirectory( );
        var backend = new FakeMacCaptureBackend { Granted = false, GrantOnRequest = true };
        using var session = Create( files, backend, out var launches );
        session.Execute( CommandNames.ToggleFreeze );
        await session.CaptureWork;
        var activation = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );
        session.CaptureActivationRequested = ( ) => activation.Task;
        session.RetryScreenCapture( );
        session.Suspend( );
        activation.SetResult( );
        await session.CapturePermissionWork;
        await session.CaptureWork;

        Assert.Equal( 0, backend.Requests );
        Assert.Equal( 0, backend.Captures );
        Assert.Empty( launches );
        Assert.Null( session.Controller.State.Viewport.Frozen );
    }

    [AvaloniaFact]
    public async Task SettingsLaunchFailureRetainsEnableAndRelaunchInstructions( )
    {
        using var files = new ExportTestDirectory( );
        var backend = new FakeMacCaptureBackend { Granted = false };
        var launch = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );
        var launcher = new PreviewLauncher( ( _, _ ) => launch.Task );
        using var session = Create( files, backend, out _, launcher );
        var failed = new TaskCompletionSource<string>( TaskCreationOptions.RunContinuationsAsynchronously );
        session.HostNoticeChanged += text =>
        {
            if ( text.Contains( "manually", StringComparison.Ordinal ) )
            {
                failed.TrySetResult( text );
            }
        };
        session.Execute( CommandNames.CaptureFileFull );
        await session.CaptureWork;
        launch.SetException( new IOException( "Settings did not open." ) );
        var notice = await failed.Task.WaitAsync( TimeSpan.FromSeconds( TestValues.SettingsFailureTimeoutSeconds ) );
        Assert.Contains( "enable Wayscriber", notice, StringComparison.Ordinal );
        Assert.Contains( "quit and reopen", notice, StringComparison.Ordinal );
    }

    private static class TestValues
    {
        internal const int SettingsFailureTimeoutSeconds = 5;

        internal const int CanvasWidthPoints = 400;

        internal const int CanvasHeightPoints = 300;

        internal static readonly Point2 SamplePoint = new( CanvasWidthPoints / 2, CanvasHeightPoints / 2 );
    }
}
