using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Input.Platform;
using Avalonia.Platform;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using Wayscriber.Config;
using Wayscriber.Platform.Mac;
using Wayscriber.Services.Capture;
using Wayscriber.Services.Diagnostics;

namespace Wayscriber.App.Mac;

internal sealed class PreviewApplication( bool windowed, bool startupProbe = false, PreviewSmokeOptions? smoke = null,
    PermissionRelaunchOverlay resumeOverlay = PermissionRelaunchOverlay.Hidden, bool launchCheck = false, bool background = false ) : Application
{
    public override void Initialize( ) => Styles.Add( new FluentTheme( ) );

    public override void OnFrameworkInitializationCompleted( )
    {
        if ( ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop )
        {
            if ( startupProbe )
            {
                var probe = new PreviewStartupProbe( code => desktop.Shutdown( code ), smoke );
                desktop.MainWindow = probe.Window;
                desktop.Exit += ( _, _ ) => probe.Dispose( );
            }
            else
            {
                ConfigurePanel( desktop );
            }
        }

        base.OnFrameworkInitializationCompleted( );
    }

    private void ConfigurePanel( IClassicDesktopStyleApplicationLifetime desktop )
    {
        var platformSettings = OperatingSystem.IsMacOS( ) ? PlatformSettings : null;
        var log = OpenLog( );
        var session = CreateSession( platformSettings );
        session.Links.Failures.SendTo( PreviewFailures.LogTo( log ) );
        PreviewPanel? owner = null;
        var clipboard = new PreviewClipboard( ( ) => ResolveClipboard( owner ) );
        PermissionRelaunchOverlay? relaunchRequested = null;
        PreviewPermissionHelper? permissionHelper = null;

        var approvedShutdown = false;

        var panelOptions = new PreviewPanelOptions( windowed );

        var panelServices = new PreviewPanelServices
        {
            Lifecycle = CreateLifecycleSource( ),
            Displays = CreateDisplays( ( ) => owner ),
            Clipboard = clipboard,
            ShortcutRegister = CreateShortcutRegister( )
        };

        var panel = new PreviewPanel( panelOptions, ( ) =>
        {
            approvedShutdown = true;
            desktop.Shutdown( );
        }, session, panelServices );

        owner = panel;
        var bundle = PreviewPermissionHelper.BundlePath( Environment.ProcessPath );
        if ( OperatingSystem.IsMacOS( ) )
        {
            session.CaptureSettings.MayReturnFocus = MacWindow.CaptureSettingsInForeground;
            session.CaptureSettings.ShowHelper = text =>
            {
                permissionHelper?.Dispose( );
                permissionHelper = PreviewPermissionHelper.Show( panel, text, async ( ) =>
                {
                    if ( relaunchRequested is not null )
                    {
                        return;
                    }

                    relaunchRequested = OverlayToResume( panel );
                    try
                    {
                        await panel.RequestQuitAsync( );
                    }
                    finally
                    {
                        relaunchRequested = null;
                    }
                } );

                return permissionHelper;
            };
        }

        var showControls = windowed || launchCheck;
        var openDrawing = ShouldOpenDrawingOnStartup( windowed, launchCheck, background, resumeOverlay );
        var recovery = Task.CompletedTask;
        var shortcuts = Task.CompletedTask;
        PreviewMenu? menu = null;
        IActivatableLifetime? activatable = null;

        if ( OperatingSystem.IsMacOS( ) )
        {
            menu = new PreviewMenu( this, panel, session );
            PreviewUpdateCheck.Attach( session, AppPaths.ForProfile( ProfileDirectory ), TimeProvider.System );
            if ( !launchCheck )
            {
                activatable = this.TryGetFeature<IActivatableLifetime>( );
                if ( activatable is not null )
                {
                    activatable.Activated += ApplicationActivated;
                }
            }
        }

        desktop.Exit += ( _, _ ) =>
        {
            if ( activatable is not null )
            {
                activatable.Activated -= ApplicationActivated;
            }

            permissionHelper?.Dispose( );
            menu?.Dispose( );
            panel.Dispose( );
            log?.Dispose( );
            if ( relaunchRequested is { } overlay && bundle is not null )
            {
                PreviewPermissionHelper.Relaunch( bundle, overlay );
            }
        };

        desktop.ShutdownRequested += ( _, args ) =>
        {
            if ( approvedShutdown )
            {
                return;
            }

            // Cancelling a logout or restart aborts it, so the drawing goes to recovery and the app closes at once.
            if ( MacWindow.IsSystemShutdown( ) )
            {
                panel.CloseForSystemShutdown( );

                return;
            }

            args.Cancel = true;
            _ = panel.RequestQuitAsync( );
        };

        if ( showControls )
        {
            desktop.MainWindow = panel;
            panel.Opened += StartRecovery;
            if ( OperatingSystem.IsMacOS( ) )
            {
                shortcuts = panel.Shortcuts.InitializeShortcutAsync( );
            }

            if ( launchCheck )
            {
                panel.Opened += async ( _, _ ) => await PreviewLaunchCheck.FinishAsync( recovery, shortcuts, panel, code =>
                {
                    approvedShutdown = true;
                    desktop.Shutdown( code );
                } );
            }
        }
        else
        {
            Dispatcher.UIThread.Post( ( ) => recovery = InitializeMacOwnerAsync( panel, resumeOverlay, openDrawing, OperatingSystem.IsMacOS( ) ) );
        }

        void StartRecovery( object? sender, EventArgs args )
        {
            panel.Opened -= StartRecovery;
            recovery = InitializePanelAsync( panel, resumeOverlay );
        }

        void ApplicationActivated( object? sender, ActivatedEventArgs args ) => HandleReopen( panel, args );
    }

    internal static IClipboard? ResolveClipboard( PreviewPanel? owner ) => owner?.Clipboard ?? owner?.DrawingWindow.Clipboard;

    internal static bool ShouldOpenDrawingOnStartup( bool windowed, bool launchCheck, bool background, PermissionRelaunchOverlay resume ) =>
        !windowed && !launchCheck && !background && resume != PermissionRelaunchOverlay.PassThrough;

    internal static void HandleReopen( PreviewPanel panel, ActivatedEventArgs args )
    {
        if ( args.Kind == ActivationKind.Reopen && !panel.IsVisible && !panel.IsDrawing )
        {
            panel.ShowDrawing( );
        }
    }

    private static PermissionRelaunchOverlay OverlayToResume( PreviewPanel panel ) => (panel.IsInkVisible, panel.IsDrawing) switch
    {
        (true, true ) => PermissionRelaunchOverlay.Drawing,
        (true, false ) => PermissionRelaunchOverlay.PassThrough,
        _ => PermissionRelaunchOverlay.Hidden
    };

    internal static async Task InitializeMacOwnerAsync( PreviewPanel panel, PermissionRelaunchOverlay resume, bool openDrawing,
        bool initializeShortcuts = true )
    {
        await panel.InitializeOwnerAsync( initializeShortcuts );
        ApplyStartupOverlay( panel, resume, openDrawing );
    }

    internal static async Task InitializePanelAsync( PreviewPanel panel, PermissionRelaunchOverlay resume, bool openDrawing = false )
    {
        await panel.InitializeRecoveryAsync( );
        ApplyStartupOverlay( panel, resume, openDrawing );
    }

    internal static void ApplyStartupOverlay( PreviewPanel panel, PermissionRelaunchOverlay resume, bool openDrawing )
    {
        if ( resume == PermissionRelaunchOverlay.PassThrough )
        {
            panel.PassThrough( );
        }
        else if ( resume == PermissionRelaunchOverlay.Drawing || openDrawing )
        {
            panel.ShowDrawing( );
        }
    }

    /// <summary>The app's folder, which holds its settings, drawings and logs.</summary>
    private static string ProfileDirectory => Path.GetDirectoryName( PreviewFileIO.SettingsPath )!;

    /// <summary>Starts this run's log in the app's folder; only the real app keeps one.</summary>
    private static WindowsRunLog? OpenLog( )
    {
        if ( !OperatingSystem.IsMacOS( ) )
        {
            return null;
        }

        var log = new WindowsRunLog( AppPaths.ForProfile( ProfileDirectory ), WindowsLogHost.Preview, TimeProvider.System );
        log.Record( LogLevel.Information, "preview.start", PreviewBuild.Identity );

        return log;
    }

    private static PreviewSession CreateSession( IPlatformSettings? platformSettings )
    {
        var images = new MacImageClipboard( );
        var profile = ProfileDirectory;
        var paths = AppPaths.ForProfile( profile );
        var recents = new CaptureRecents( paths );
        var failures = new PreviewFailures( );
        PreviewScreenCapture? capture = null;
        PreviewScreenRecording? recording = null;
        if ( MacCaptureSupport.IsSupported )
        {
            var backend = new MacScreenCaptureBackend( );
            capture = new( new( backend ), images, backend, recents: recents, failures: failures );
            var root = Path.Combine( profile, RecordingFiles.Directory );
            recording = new( root, backend, failures: failures );
        }

        var services = new PreviewSessionServices
        {
            ImageClipboard = images,
            ShapeClipboard = new MacShapeClipboard( ),
            ScreenCapture = capture,
            ScreenRecording = recording,
            PlatformSettings = platformSettings,
            LogFolder = WindowsRunLog.DirectoryFor( paths ),
            Recents = recents,
            ReportProfile = profile,
            Failures = failures
        };

        return new( services )
        {
            TextRecognizer = new PreviewVisionTextRecognizer( new MacVisionTextRecognizer( ) ),
            PdfImporter = new( MacPdfDocument.Open ),
            CaptureActivationRequested = MacWindow.ActivateCaptureApplicationAsync
        };
    }

    private static IPreviewDisplays? CreateDisplays( Func<TopLevel?> owner )
    {
        if ( OperatingSystem.IsMacOS( ) )
        {
            return new MacDisplays( owner );
        }

        return null;
    }

    private static PreviewShortcutRegister? CreateShortcutRegister( )
    {
        if ( OperatingSystem.IsMacOS( ) )
        {
            return MacDrawingShortcut.TryRegister;
        }

        return null;
    }

    private static IPreviewLifecycleSource? CreateLifecycleSource( )
    {
        if ( OperatingSystem.IsMacOS( ) )
        {
            return new MacWorkspaceLifecycleSource( new MacWorkspaceNotifications( ) );
        }

        return null;
    }
}
