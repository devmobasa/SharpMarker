using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Platform;
using Avalonia.Rendering.Composition;
using Avalonia.Themes.Fluent;
using SharpMarker.Config;
using SharpMarker.Platform.Mac;

namespace SharpMarker.DesktopPreview;

internal sealed class PreviewApplication( bool windowed, bool startupProbe = false, PreviewSmokeOptions? smoke = null, bool launchCheck = false )
    : Application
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

        var approvedShutdown = false;
        PreviewPanel? owner = null;

        var panel = new PreviewPanel( windowed, ( ) =>
        {
            approvedShutdown = true;
            desktop.Shutdown( );
        }, session, lifecycleSource: CreateLifecycleSource( ), displays: CreateDisplays( ( ) => owner ), clipboard: clipboard,
            shortcutRegister: CreateShortcutRegister( ) );

        owner = panel;
        desktop.MainWindow = panel;

        var recovery = Task.CompletedTask;
        panel.Opened += ( _, _ ) => recovery = panel.InitializeRecoveryAsync( );
        PreviewMenu? menu = null;
        desktop.Exit += ( _, _ ) =>
        {
            menu?.Dispose( );
            panel.Dispose( );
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
        var shortcuts = Task.CompletedTask;
        if ( OperatingSystem.IsMacOS( ) )
        {
            menu = new PreviewMenu( this, panel );
            shortcuts = panel.Shortcuts.InitializeShortcutAsync( );
        }

        if ( launchCheck )
        {
            panel.Opened += async ( _, _ ) => await FinishLaunchCheckAsync( recovery, shortcuts, panel );
        }
    }

    /// <summary>
    /// The launch check ends once the normally composed panel has opened, finished its recovery and shortcut setup and rendered a frame,
    /// through the same quit a person asks for.
    /// </summary>
    private static async Task FinishLaunchCheckAsync( Task recovery, Task shortcuts, PreviewPanel panel )
    {
        await recovery;
        await shortcuts;
        await PanelRenderedAsync( panel );
        Console.WriteLine( MacPreviewProtocol.LaunchReady );

        await panel.RequestQuitAsync( );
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

    /// <summary>A frame of the panel window that the compositor rendered, so the check proves the real panel drew.</summary>
    private static Task PanelRenderedAsync( PreviewPanel panel )
    {
        var visual = ElementComposition.GetElementVisual( panel );
        if ( visual is null )
        {
            throw new InvalidOperationException( "The panel has no composition visual." );
        }

        var frame = visual.Compositor.RequestCompositionBatchCommitAsync( );

        return frame.Rendered.WaitAsync( TimeSpan.FromSeconds( PanelRenderTimeoutSeconds ) );
    }

    private const int PanelRenderTimeoutSeconds = 10;
}
