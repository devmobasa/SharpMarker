using System.Collections.Immutable;
using System.Runtime.InteropServices;
using Microsoft.Extensions.Logging;
using SharpMarker.App.Logging;
using SharpMarker.Config;
using SharpMarker.Config.Native;
using SharpMarker.Interaction.Runtime.Host;
using SharpMarker.Interaction.Sessions;
using SharpMarker.Platform.Wayland;
using SharpMarker.Rendering;
using SharpMarker.Services;
using SharpMarker.Services.Diagnostics;
using SharpMarker.Services.Images;
using SharpMarker.Services.Persistence;
using SharpMarker.Services.Portals;
using LoggingLevel = Microsoft.Extensions.Logging.LogLevel;
using ServicesTokens = global::SharpMarker.Services;

namespace SharpMarker.App;

internal sealed partial class ActiveApplication : IDisposable, IOwnerHost
{
    private readonly AppPaths _paths;

    private readonly ConfigurationStore _configStore;

    private readonly ILoggerFactory _logs;

    private readonly ILogger _logger;

    private readonly OwnerCompletionQueue<OwnerResult> _completions;

    private readonly SessionPersistence _persistence;

    private readonly SkiaTextLayoutEngine _text;

    private readonly InteractionController _controller;

    private readonly OperationWorkers _workers;

    private bool _finalFailed;

    private readonly bool _daemonMode;

    private readonly LaunchOptions _launch;

    private readonly TimeProvider _time;

    private readonly FramePerformanceRing _performance;

    private readonly OwnerContext _context;

    /// <summary>The owner collaborators, in the order effects, results and the work after each step are handed to them.</summary>
    private IOwnerParticipant[] _participants = [];

    /// <summary>Onboarding state, desktop integration probes and installed-release notices.</summary>
    internal OnboardingStartup Onboarding { get; }

    /// <summary>The overlay's showing lifecycle: the requests that show and hide it, its opening, and the stop.</summary>
    internal ShowingLifecycle Showing { get; }

    /// <summary>The tray, the global shortcuts, the update check, the companions and the received-command log.</summary>
    internal DesktopIntegration Desktop { get; }

    /// <summary>The session's saves, its file operations, the recent list and the recovery notices.</summary>
    internal SessionCoordinator Sessions { get; }

    /// <summary>The runtime configuration and language text, preferences, appearance, fonts, the style library and the settings worker.</summary>
    internal SettingsCoordinator Settings { get; }

    /// <summary>Screenshots, the eyedropper, acquisitions, the region picker, the frozen desktop, exports, imported PDFs, OCR and recording.</summary>
    internal CaptureCoordinator Capture { get; }

    /// <summary>The clipboard, image import, insertion and paste, and the image decodes with their shared codec.</summary>
    internal ContentTransfer Content { get; }

    private ActiveApplication( LaunchOptions options, AppPaths paths, ConfigurationStore configStore, ConfigLoadResult loaded )
        : this( options, paths, configStore, loaded, ApplicationLanguages.Shipped.ForLaunch( options.Language ) )
    {
    }

    public ActiveApplication( LaunchOptions options, AppPaths paths, ConfigurationStore configStore, ConfigLoadResult loaded,
        ApplicationLanguages languages )
        : this( options, paths, configStore, loaded, languages, new SettingsCompanionRunner( ).RunAsync, CompanionBundle.Directory )
    {
    }

    /// <param name="debugInfo">Builds the report Copy debug info copies; tests stand in for it. The doctor report when omitted.</param>
    public ActiveApplication( LaunchOptions options, AppPaths paths, ConfigurationStore configStore, ConfigLoadResult loaded,
        ApplicationLanguages languages, Func<HelperCommand, CancellationToken, Task<CompanionResult>> runConfigurator, string companionDirectory,
        DesktopTools? tools = null, TimeProvider? time = null, Func<CancellationToken, Task<DoctorReport>>? debugInfo = null )
    {
        var desktopTools = tools ?? DesktopTools.ForThisProcess( );

        // The composition root: the one place the application takes the system clock; everything below is given this one.
        _time = time ?? TimeProvider.System;
        _performance = new( _time );

        try
        {
            SessionConfigPolicy.RefuseInvalidConfiguration( loaded );
            _launch = options;
            _daemonMode = options.Daemon;
            var activationToken = Environment.GetEnvironmentVariable( LocalNames.XDGACTIVATIONTOKEN );
            Environment.SetEnvironmentVariable( LocalNames.XDGACTIVATIONTOKEN, null );
            NativeSystem.UnsetEnvironmentVariable( LocalNames.XDGACTIVATIONTOKEN );
            _paths = paths;
            var recorder = RecordingConditions.CreateRecorder( paths );
            _configStore = configStore;
            var configuration = new LiveConfiguration( configStore, loaded );
            var config = _launch.ForRuntime( configuration.ForRuntime( options.Mode ) );

            // The compositor lookup runs a helper program; it starts now, so it overlaps the session restore below.
            var outputLookup = ShowingLifecycle.StartOutputLookup( _daemonMode, config );
            _logs = LoggerFactory.Create( builder =>
            {
                var level = options.Verbose ? LoggingLevel.Debug : ( LoggingLevel ) config.Logging.MinimumLevel;
                builder
                    .SetMinimumLevel( level )
                    .AddSimpleConsole( settings => settings.TimestampFormat = "HH:mm:ss.fff " );

                if ( options.LogFile is not null || config.Logging.FileEnabled )
                {
                    builder.AddProvider( new FileLoggerProvider( LogFile, level, _time ) );
                }
            } );

            _logger = _logs.CreateLogger( BuildInfo.ProductName );
            var languageText = SettingsCoordinator.ResolveLanguage( languages, config, _logger );
            _completions = new OwnerCompletionQueue<OwnerResult>( result => result.Dispose( ) );
            _workers = new( result => _completions.Post( result ), _logger );
            SharpMarker.Config.Storage.FileOperations.Durable.CreatePrivateDirectory( _paths.StateDirectory );
            _persistence = new SessionPersistence( SessionCli.SessionTarget( options.Session, config.Session, _paths ), _time,
                _completions, options.NamedSession ? new SessionCatalogue( _paths.Catalogue ) : null, recoveryDirectory: _paths.StateDirectory );
            _persistence.Settings = config.Session;
            _persistence.RuntimeUndoLimit = config.Drawing.UndoLimit;

            var sessionStorage = SessionCoordinator.UsesStorage( config.Session );
            var restored = SessionCoordinator.Restore( _persistence, config.Session );
            var home = new SessionHome( _persistence.ActivePath, options.Session is not null, options.NamedSession );
            if ( restored.Error is not null and not LoadError.NotFound )
            {
                var reason = SessionDiagnosticText.Describe( restored.Error.Value );
                _logger.LogError( "Cannot restore session {Path}: {Reason}.", _persistence.ActivePath, reason );

                throw new SessionRestoreException( $"Cannot restore session '{_persistence.ActivePath}': {reason}. " +
                                                   "Repair it or move it aside to start a new session.",
                    languageText.Services.StartupFailureTitle );
            }

            Onboarding = new( _paths, _completions );
            Onboarding.Load( restored.Value is not null, desktopTools.DetectShortcutSetup );
            var announceRestore = !_daemonMode && restored.Value is not null;
            var recoveryDirectory = Path.GetDirectoryName( _persistence.ActivePath )!;
            var cataloguePath = _paths.Catalogue;
            var openedRecovery =
                restored.Value is not null && _persistence.ActivePath.Contains( ServicesTokens.StorageNames.Recovery, StringComparison.Ordinal )
                    ? _persistence.ActivePath
                    : null;

            var startupScan = Task.Run( ( ) =>
            {
                if ( openedRecovery is not null )
                {
                    try
                    {
                        RecoverySessions.Acknowledge( openedRecovery );
                    }
                    catch ( Exception error ) when
                        ( error is IOException or UnauthorizedAccessException or System.Text.Json.JsonException or ArgumentException )
                    {
                        _logger.LogWarning( error, "Could not acknowledge the opened recovery copy." );
                    }
                }

                var catalogue = new SessionCatalogue( cataloguePath );
                var recent = catalogue
                    .Load( )
                    .Entries.Select( item => new RecentSessionItem( item.Entry.DisplayName, item.Entry.Path, item.Missing )
                    { Id = item.Entry.Id } )
                    .ToImmutableArray( );

                _completions.Post( new RecentSessionsFound( recent ) );
                var entries = sessionStorage ? RecoveryNotices.Find( catalogue, recoveryDirectory, _paths.StateDirectory ) : [];
                _completions.Post( new RecoveriesFound( entries ) );
            } );

            _text = new SkiaTextLayoutEngine( );
            var restoredSession = SessionCoordinator.RestoredSession( restored, config );
            _controller = new InteractionController( config, _time, _text, new( 1920, 1080 ), restoredSession,
                uiText: languageText.Runtime );
            _controller.State.Operations.OverlayLifetimeChanged += LogOverlayOperation;
            _controller.ConfigureProductVersion( AppBuild.InformationalVersion ?? "unknown" );
            _controller.CaptureExitOverride = options.ExitAfterCapture;

            // The owner collaborators, given what they share.
            _failures = new( _controller, ( ) => Showing!.OpeningFinished );
            var context = new OwnerContext( _controller, _completions, _workers, _logger, _time, _paths, _launch, this );
            _context = context;
            var receipts = new CommandReceipts( context );
            Content = new( context, _persistence, new( ( ) => Capture!.FrozenAsset, operation => Capture!.Acquisition( operation ), ( ) => PickerCommand( ) ) );
            Sessions = new( context, _persistence, _failures, home, startupScan, Content.Codec, ( ) => PickerCommand( session: true ), languages );
            var questions = new QuestionBundles( context, _persistence, ( ) => Capture!.FrozenAsset );
            Showing = new( context, _failures, receipts, new( CreateOverlay, _performance, announceRestore, activationToken, languages.ContainsGlyph ),
                new( OverlayHidden, Sessions.Observe, CreateShowRefusalNotifier( desktopTools ), OverlayOpened,
                    Sessions.SaveAndReport, questions.Write ) );

            var report = debugInfo ?? (stop => AppDoctor.BuildAsync( _time, stop ));
            Desktop = new( context, Showing,
                new( desktopTools, companionDirectory, runConfigurator, report, _performance, configStore.WritePath, LogFile, receipts ) );

            Settings = new( context, _failures, _persistence, new( configuration, config, languageText, languages ),
                new( Desktop.ConfigurationRead, ToggleShortcutChanged ) );

            Capture = new( context, new( _persistence, recorder, Content.Codec, Content.Decodes, Desktop.PrepareProblemReport ) );
            Capture.StartRecordingDiscovery( startupScan );
            _participants = [Showing, Desktop, Sessions, Settings, Capture, Content];

            _ = Settings.LoadFonts( SystemFontCatalog.LoadAsync( ) );

            Settings.StartStyleLibrary( );

            Sessions.ConfigureSessionPanel( [] );
#if WAYSCRIBER_DIAGNOSTICS
            if ( Environment.GetEnvironmentVariable( "WAYSCRIBER_CADENCE_TRACE" ) == "1" )
            {
                Console.Error.WriteLine( $"[seed] restored={_controller.State.Scene.Shapes.Length}" );
            }

#endif
            _controller.EditFailed += error => _logger.LogWarning( error, "Edit commit failed; saved scene was retained." );

            _persistence.Start( restoredSession ?? _controller.State.Session );
            Settings.LoadPreferences( );

            var output = Config.Overlay.PreferredOutput;
            if ( outputLookup is not null )
            {
                output = outputLookup
                    .GetAwaiter( )
                    .GetResult( );
            }

            Showing.OpenOn( output );
            Settings.RememberStartupIssues( );

            ShowStorageNotices( restored );
        }
        catch
        {
            Dispose( );

            throw;
        }
    }

    /// <summary>Where the log is written, or would be once file logging is on: <c>--log-file</c>, else the state folder.</summary>
    private string LogFile => _launch.ResolveLogPath( _paths );
}

file static class LocalNames
{
    internal const string XDGACTIVATIONTOKEN = "XDG_ACTIVATION_TOKEN";
}
