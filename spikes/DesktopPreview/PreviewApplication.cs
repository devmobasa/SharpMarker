using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Platform;
using Avalonia.Themes.Fluent;
using SharpMarker.Platform.Mac;

namespace SharpMarker.DesktopPreview;

internal sealed class PreviewApplication( bool windowed, bool startupProbe = false, PreviewSmokeOptions? smoke = null ) : Application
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
        var session = CreateSession( platformSettings );
        var clipboard = new PreviewClipboard( ( ) => desktop.MainWindow?.Clipboard );
        var relaunchRequested = false;
        PreviewPermissionHelper? permissionHelper = null;

        var approvedShutdown = false;
        PreviewPanel? owner = null;

        var panel = new PreviewPanel( windowed, ( ) =>
        {
            approvedShutdown = true;
            desktop.Shutdown( );
        }, session, lifecycleSource: CreateLifecycleSource( ), displays: CreateDisplays( ( ) => owner ), clipboard: clipboard,
            shortcutRegister: CreateShortcutRegister( ) );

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
                    relaunchRequested = true;
                    await panel.RequestQuitAsync( );
                    relaunchRequested = false;
                } );

                return permissionHelper;
            };
        }

        desktop.MainWindow = panel;

        panel.Opened += ( _, _ ) => _ = panel.InitializeRecoveryAsync( );
        PreviewMenu? menu = null;
        desktop.Exit += ( _, _ ) =>
        {
            permissionHelper?.Dispose( );
            menu?.Dispose( );
            panel.Dispose( );
            if ( relaunchRequested && bundle is not null )
            {
                PreviewPermissionHelper.Relaunch( bundle );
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
        if ( OperatingSystem.IsMacOS( ) )
        {
            menu = new PreviewMenu( this, panel );
            _ = panel.Shortcuts.InitializeShortcutAsync( );
        }
    }

    private static PreviewSession CreateSession( IPlatformSettings? platformSettings )
    {
        var images = new MacImageClipboard( );
        PreviewScreenCapture? capture = null;
        PreviewScreenRecording? recording = null;
        if ( MacCaptureSupport.IsSupported )
        {
            var backend = new MacScreenCaptureBackend( );
            capture = new( new( backend ), images, backend );
            var root = Path.Combine( Path.GetDirectoryName( PreviewFileIO.SettingsPath )!, RecordingFiles.Directory );
            recording = new( root, backend );
        }

        return new( imageClipboard: images, shapeClipboard: new MacShapeClipboard( ), screenCapture: capture, platformSettings: platformSettings )
        {
            TextRecognizer = new PreviewVisionTextRecognizer( new MacVisionTextRecognizer( ) ),
            PdfImporter = new( MacPdfDocument.Open ),
            CaptureActivationRequested = MacWindow.ActivateCaptureApplicationAsync,
            ScreenRecording = recording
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
