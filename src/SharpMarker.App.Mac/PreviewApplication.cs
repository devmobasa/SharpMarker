using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Platform;
using Avalonia.Themes.Fluent;
using SharpMarker.Config;
using SharpMarker.Platform.Mac;
using SharpMarker.Services.Capture;
using SharpMarker.Services.Diagnostics;

namespace SharpMarker.App.Mac;

internal sealed class PreviewApplication( bool windowed, bool startupProbe = false, PreviewSmokeOptions? smoke = null,
    PermissionRelaunchOverlay resumeOverlay = PermissionRelaunchOverlay.Hidden, bool launchCheck = false ) : Application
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
        var clipboard = new PreviewClipboard( ( ) => desktop.MainWindow?.Clipboard );
        PermissionRelaunchOverlay? relaunchRequested = null;
        PreviewPermissionHelper? permissionHelper = null;

        var approvedShutdown = false;
        PreviewPanel? owner = null;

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

        desktop.MainWindow = panel;

        var recovery = Task.CompletedTask;
        panel.Opened += StartRecovery;
        PreviewMenu? menu = null;
        desktop.Exit += ( _, _ ) =>
        {
            permissionHelper?.Dispose( );
            menu?.Dispose( );
            panel.Dispose( );
            log?.Dispose( );
            if ( relaunchRequested is { } overlay && bundle is not null )
            {
                PreviewPermissionHelper.Relaunch( bundle, overlay );
            }
        };
        void StartRecovery( object? sender, EventArgs args )
        {
            panel.Opened -= StartRecovery;
            recovery = InitializePanelAsync( panel, resumeOverlay );
        }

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
        var shortcuts = Task.CompletedTask;
        if ( OperatingSystem.IsMacOS( ) )
        {
            menu = new PreviewMenu( this, panel, session );
            PreviewUpdateCheck.Attach( session, AppPaths.ForProfile( ProfileDirectory ), TimeProvider.System );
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

    private static PermissionRelaunchOverlay OverlayToResume( PreviewPanel panel ) => (panel.IsInkVisible, panel.IsDrawing) switch
    {
        (true, true ) => PermissionRelaunchOverlay.Drawing,
        (true, false ) => PermissionRelaunchOverlay.PassThrough,
        _ => PermissionRelaunchOverlay.Hidden
    };

    internal static async Task InitializePanelAsync( PreviewPanel panel, PermissionRelaunchOverlay resume )
    {
        await panel.InitializeRecoveryAsync( );
        if ( resume == PermissionRelaunchOverlay.Drawing && !panel.IsDrawing )
        {
            panel.ToggleDrawing( );
        }
        else if ( resume == PermissionRelaunchOverlay.PassThrough )
        {
            panel.PassThrough( );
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
