using System.Globalization;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using Wayscriber.Config;
using Wayscriber.Desktop;
using Wayscriber.Services.Diagnostics;
using Wayscriber.Services.Integration;

namespace Wayscriber.App.Windows;

/// <summary>
/// The real preview panel, canvas and readiness path on Windows, with Windows adapters for displays, lifecycle and global shortcuts,
/// and the preview's tray menu. Settings, global shortcuts and drawing recovery share the local profile.
/// An unexpected fault ends the run with exit code 1, so a damaged run cannot pass for a clean one.
/// </summary>
internal sealed class ProofApplication( ProofOptions options, bool profileAvailable, WindowsPreviewInstance? instance, WindowsRunLog? log ) : Application
{
    private IClassicDesktopStyleApplicationLifetime? _desktop;

    private bool _approvedShutdown;

    private bool _normalQuitApproved;

    private bool _faulted;

    public override void Initialize( ) => Styles.Add( new FluentTheme( ) );

    public override void OnFrameworkInitializationCompleted( )
    {
        if ( ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop )
        {
            _desktop = desktop;
            ConfigurePanel( desktop );
        }

        base.OnFrameworkInitializationCompleted( );
    }

    private void ConfigurePanel( IClassicDesktopStyleApplicationLifetime desktop )
    {
        Dispatcher.UIThread.UnhandledException += ( _, args ) =>
        {
            args.Handled = true;
            Fault( "UI", args.Exception );
        };

        TaskScheduler.UnobservedTaskException += ( _, args ) => Dispatcher.UIThread.Post( ( ) => Fault( "task", args.Exception ) );
        ReportDpiAwareness( );
        WindowsFontCatalog.Register( );

        // native messages
        var messages = new MessageWindow { Faulted = error => Fault( "native message", error ) };
        var hotkeys = new WindowsHotkeys( messages );
        var lifecycle = new WindowsLifecycleSource( messages );
        lifecycle.Changed += signal => log?.Record( LogLevel.Information, "preview.lifecycle", signal.ToString( ) );
        var trace = FrameTraceFile.Start( options.TracePath, options.Batches );

        // panel
        var clipboard = WindowsClipboard.Start( );
        PreviewPanel? panel = null;
        var paths = profileAvailable ? AppPaths.ForProfile( options.ProfileDirectory ) : null;
        var sessionServices = new PreviewSessionServices
        {
            ImageClipboard = new WindowsImageClipboard( ( ) => panel?.Clipboard ),
            ShapeClipboard = clipboard,
            DisplayCapture = new WindowsDisplayCapture( ),
            DisplayTextRecognizer = WindowsTextRecognition.Create( Environment.GetEnvironmentVariable( WindowsTextRecognition.EngineEnvironment ),
                AppContext.BaseDirectory ),
            LogFolder = paths is null ? null : WindowsRunLog.DirectoryFor( paths ),
            Recents = paths is null ? null : new Wayscriber.Services.Capture.CaptureRecents( paths ),
            ReportProfile = paths?.StateDirectory
        };

        var session = new PreviewSession( sessionServices );

        session.Links.Failures.SendTo( PreviewFailures.LogTo( log ) );

        var displays = new WindowsDisplays( ( ) => panel, options.Passthrough, ( ) => session.Target, ( ) => session.Controller.PassingThrough,
            reason => Fault( "passthrough", new InvalidOperationException( reason ) ), options.CanEnableTwoWayF6 );
        var panelOptions = new PreviewPanelOptions( options.Windowed )
        {
            SettingsPath = options.SettingsPath,
            ProfileAvailable = profileAvailable,
            WindowedSample = !profileAvailable && options.StartsWithControls
        };

        var panelServices = new PreviewPanelServices
        {
            Lifecycle = lifecycle,
            Displays = displays,
            Clipboard = clipboard,
            ShortcutRegister = RegisterShortcut,
            TemporaryF6 = options.CanEnableTwoWayF6 ? hotkeys.TryRegisterTemporaryF6 : null
        };

        panel = new PreviewPanel( panelOptions, Quit, session, panelServices );
        session.ExcludeDisplayCaptureWindowsRequested = ( ) => displays.ExcludeScreenshotWindows( panel );
        if ( log is not null )
        {
            Observe( LogBackendAsync( panel, log ), "log rendering backend" );
        }

        if ( options.StartsWithControls )
        {
            desktop.MainWindow = panel;
        }

        if ( paths is not null )
        {
            PreviewUpdateCheck.Attach( session, paths, TimeProvider.System );
        }

        // tray
        var menu = new PreviewMenu( this, panel, session );

        // shutdown
        desktop.ShutdownRequested += ( _, args ) =>
        {
            if ( !_approvedShutdown )
            {
                args.Cancel = true;
                Observe( panel.RequestQuitAsync( ), "quit" );
            }
        };

        // Each part is released on its own, so one that fails cannot keep the trace from being finished.
        desktop.Exit += ( _, _ ) => DisposeEach( session.Links.Failures, menu, panel, clipboard, displays, hotkeys, messages, trace );
        Dispatcher.UIThread.Post( ( ) => StartOwner( panel ) );

        IPreviewShortcutRegistration? RegisterShortcut( PreviewShortcut gesture, Action pressed, out int status, Action? released )
        {
            var registration = hotkeys.TryRegister( gesture, pressed, out status, released );
            log?.Record( registration is null ? LogLevel.Warning : LogLevel.Information, "preview.hotkey",
                status.ToString( CultureInfo.InvariantCulture ) );

            return registration;
        }
    }

    private static async Task LogBackendAsync( PreviewPanel panel, WindowsRunLog log )
    {
        var backend = await panel.RenderingBackend.ConfigureAwait( false );
        log.Record( LogLevel.Information, "preview.backend", backend );
    }

    private void StartOwner( PreviewPanel panel )
    {
        var ready = ObserveStartupAsync( panel.InitializeOwnerAsync( ), panel, Fault );
        if ( instance is not null )
        {
            var activation = instance.StartAccepting( request =>
                Dispatcher.UIThread.Post( ( ) => Observe( ActivateAsync( panel, ready, request ), "activation" ) ) );
            Observe( activation, "activation listener" );
        }

        Observe( ready, StartupFaultSource );
        if ( options.Activation is PreviewActivation.OpenSettings or PreviewActivation.ShowDrawing )
        {
            Observe( ActivateAsync( panel, ready, options.Activation ), "activation" );
        }
    }

    internal async Task<bool> ObserveStartupAsync( Task startup, PreviewPanel panel, Action<string, Exception> fault )
    {
        try
        {
            await startup;

            return true;
        }
        catch ( Exception error ) when ( error is not OutOfMemoryException )
        {
            IPreviewRecoveryHost host = panel;
            while ( !_normalQuitApproved && host.QuitPending )
            {
                // Both calls run on the owner thread, so RequestQuitAsync joins the pending request.
                await panel
                    .RequestQuitAsync( )
                    .ConfigureAwait( ConfigureAwaitOptions.ContinueOnCapturedContext | ConfigureAwaitOptions.SuppressThrowing );
            }

            if ( !_normalQuitApproved )
            {
                fault( StartupFaultSource, error );
            }

            return false;
        }
    }

    internal async Task ActivateAsync( PreviewPanel panel, Task<bool> ready, PreviewActivation request )
    {
        if ( !await ready || _approvedShutdown )
        {
            return;
        }

        if ( request == PreviewActivation.ShowControls )
        {
            panel.ShowControls( );
        }
        else if ( request == PreviewActivation.OpenSettings )
        {
            await panel.OpenSettingsWhenIdleAsync( );
        }
        else if ( request == PreviewActivation.ShowDrawing )
        {
            panel.ShowDrawing( );
        }
    }

    private async void Observe( Task task, string what )
    {
        try
        {
            await task;
        }
        catch ( Exception error ) when ( error is not OutOfMemoryException )
        {
            Fault( what, error );
        }
    }

    private static void DisposeEach( PreviewFailures failures, params IDisposable?[] parts )
    {
        foreach ( var part in parts )
        {
            try
            {
                part?.Dispose( );
            }
            catch ( Exception error ) when ( error is not OutOfMemoryException )
            {
                failures.Report( PreviewFailureNames.Release, error );
            }
        }
    }

    internal void Quit( )
    {
        _normalQuitApproved = true;
        _approvedShutdown = true;
        _desktop?.Shutdown( );
    }

    internal void Fault( string where, Exception error )
    {
        log?.Record( LogLevel.Error, "preview.fault", $"{where}: {error.GetType( ).Name}" );
        if ( _faulted )
        {
            Console.Error.WriteLine( $"Further {where} fault while ending the run: {error.Message}" );

            return;
        }

        _faulted = true;
        Console.Error.WriteLine( $"Unexpected {where} fault; {BuildInfo.ProductName} exits with code {FaultExitCode}: {error}" );
        _approvedShutdown = true;
        _desktop?.Shutdown( FaultExitCode );
    }

    private static void ReportDpiAwareness( )
    {
        var context = NativeMethods.GetThreadDpiAwarenessContext( );
        var perMonitor = NativeMethods.AreDpiAwarenessContextsEqual( context, NativeMethods.PerMonitorAwareV2 );
        Console.WriteLine( "DPI awareness: " + (perMonitor ? "per-monitor v2" : "not per-monitor v2") );
    }

    private const int FaultExitCode = 1;

    private const string StartupFaultSource = "profile start";
}
