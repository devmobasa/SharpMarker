using System.Collections.Immutable;
using System.Runtime.InteropServices;
using Microsoft.Extensions.Logging;
using Wayscriber.App.Logging;
using Wayscriber.Config;
using Wayscriber.Config.Native;
using Wayscriber.Interaction.Runtime.Host;
using Wayscriber.Interaction.Sessions;
using Wayscriber.Platform.Wayland;
using Wayscriber.Rendering;
using Wayscriber.Services;
using Wayscriber.Services.Diagnostics;
using Wayscriber.Services.Images;
using Wayscriber.Services.Persistence;
using Wayscriber.Services.Portals;
using Wayscriber.Services.Processes;
using LoggingLevel = Microsoft.Extensions.Logging.LogLevel;
using ServicesTokens = global::Wayscriber.Services;

namespace Wayscriber.App;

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

    private readonly OwnerJobs _jobs;

    private readonly ShutdownSteps _shutdown;

    private readonly bool _daemonMode;

    private readonly LaunchOptions _launch;

    private readonly TimeProvider _time;

    private readonly FramePerformanceRing _performance;

    private readonly OwnerContext _context;

    /// <summary>
    /// The owner collaborators, in the order effects, results and the work after each step are handed to them. A failure test adds a participant
    /// of its own.
    /// </summary>
    internal IOwnerParticipant[] Participants { get; set; } = [];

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

    // The tests of this assembly read these by name.
    internal InteractionController Controller => _controller;

    internal OwnerCompletionQueue<OwnerResult> Completions => _completions;

    internal SessionPersistence Persistence => _persistence;

    internal AppPaths Paths => _paths;

    internal ConfigurationStore ConfigStore => _configStore;

    internal OperationWorkers Workers => _workers;

    internal OwnerJobs Jobs => _jobs;

    internal ShutdownSteps Shutdown => _shutdown;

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
        DesktopTools? tools = null, TimeProvider? time = null, Func<CancellationToken, Task<DoctorReport>>? debugInfo = null,
        Wayscriber.Config.Storage.FileOperations? files = null )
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

            // The compositor answers while the session is restored below.
            var outputLookup = ShowingLifecycle.StartOutputLookup( _daemonMode, config, _time );
            _logs = LoggerFactory.Create( builder =>
            {
                var level = options.Verbose ? LoggingLevel.Debug : ( LoggingLevel ) config.Logging.MinimumLevel;
                builder
                    .SetMinimumLevel( level )
                    .AddSimpleConsole( settings => settings.TimestampFormat = "HH:mm:ss.fff " );

                if ( options.LogFile is not null || config.Logging.FileEnabled )
                {
                    builder.AddProvider( new FileLoggerProvider( LogFile, level, _time, required: options.LogFile is not null ) );
                }
            } );

            _logger = _logs.CreateLogger( BuildInfo.ProductName );
            _shutdown = new( _logger );
            var languageText = SettingsCoordinator.ResolveLanguage( languages, config, _logger );
            _completions = new OwnerCompletionQueue<OwnerResult>( result => result.Dispose( ) );
            Action<OwnerResult> post = result => _completions.Post( result );
            _workers = new( post, _logger );
            _jobs = new( _logger );
            var fileOps = files ?? Wayscriber.Config.Storage.FileOperations.Durable;
            fileOps.CreatePrivateDirectory( _paths.StateDirectory );
            var recentList = new SessionCatalogue( _paths.Catalogue, fileOps );
            _persistence = new SessionPersistence( SessionCli.SessionTarget( options.Session, config.Session, _paths ), _time,
                post, options.NamedSession ? recentList : null, recoveryDirectory: _paths.StateDirectory )
            {
                Files = fileOps,
                Recent = recentList,
                DescribeFailure = SessionDiagnosticText.Describe,
                SaveFailureNotice = static result => new SessionFailureText.SaveFailureNotice( SessionFailureReason.Of( result ) )
            };
            _persistence.Settings = config.Session;
            _persistence.RuntimeUndoLimit = config.Drawing.UndoLimit;

            var sessionStorage = SessionCoordinator.UsesStorage( config.Session );
            var startup = SessionStartup.Open( _persistence, config.Session, options, _paths, _time, _logger );
            var restored = startup.Restored;

            Onboarding = new( _paths, post, _jobs );
            Onboarding.Load( restored.Value is not null, desktopTools.DetectShortcutSetup );
            var announceRestore = !_daemonMode && restored.Value is not null;
            var recoveryDirectory = Path.GetDirectoryName( startup.Home.Path )!;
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

                var catalogue = new SessionCatalogue( cataloguePath, fileOps );
                if ( sessionStorage )
                {
                    startup.ListHome( catalogue );
                }

                _completions.Post( new RecentSessionsFound( RecentSessions.Read( catalogue ) ) );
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
            var context = new OwnerContext( _controller, post, _workers, _jobs, _logger, _time, _paths, _launch, this );
            _context = context;
            var receipts = new CommandReceipts( context );
            Content = new( context, _persistence, new( ( ) => Capture!.FrozenAsset, operation => Capture!.Acquisition( operation ), ( ) => PickerCommand( ) ) );
            Sessions = new( context, _persistence, _failures, startup.Home, startupScan, Content.Codec, ( ) => PickerCommand( session: true ), languages );
            ShowNotices = new( context, desktopTools );
            var display = _daemonMode ? DisplaySocket.Remember( Environment.GetEnvironmentVariable ) : null;
            var questions = new QuestionBundles( context, _persistence, ( ) => Capture!.FrozenAsset );
            Showing = new( context, _failures, receipts, new( CreateOverlay, _performance, announceRestore, activationToken, languages.ContainsGlyph ),
                new( OverlayHidden, Sessions.Observe, ShowNotices, OverlayOpened, display, Sessions.SaveAndReport, questions.Write ) );

            var report = debugInfo ?? (stop => AppDoctor.BuildAsync( _time, stop ));
            Desktop = new( context, Showing,
                new( desktopTools, companionDirectory, runConfigurator, report, _performance, configStore.WritePath, LogFile, receipts ) );

            Settings = new( context, _failures, _persistence, new( configuration, config, languageText, languages ),
                new( Desktop.ConfigurationRead, ToggleShortcutChanged ) );

            Capture = new( context, new( _persistence, recorder, Content.Codec, Content.Decodes, ( ) => Showing.Overlay, Desktop.PrepareProblemReport ) );
            Capture.StartRecordingDiscovery( startupScan );
            Participants = [Showing, Desktop, Sessions, Settings, Capture, Content];

            _ = Settings.LoadFonts( SystemFontCatalog.LoadAsync( ) );

            Settings.StartStyleLibrary( );

            // Before the panel offers to delete damaged copies, since one of them may hold the changes that the opened backup lacks.
            Sessions.RefreshBackupCondition( );
            Sessions.TellUnopened( startup );
            Sessions.ConfigureSessionPanel( [] );

#if WAYSCRIBER_DIAGNOSTICS
            if ( Environment.GetEnvironmentVariable( "WAYSCRIBER_CADENCE_TRACE" ) == "1" )
            {
                Console.Error.WriteLine( $"[seed] restored={_controller.State.Scene.Shapes.Length}" );
            }

#endif
            _controller.EditFailed += error => _logger.LogWarning( error, "Edit commit failed; saved scene was retained." );

            if ( startup.StartsNew )
            {
                _controller.NameSession( Path.GetFileNameWithoutExtension( _persistence.ActivePath ) );
            }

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
