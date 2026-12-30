using System.Reflection;
using Microsoft.Extensions.Logging.Abstractions;
using Wayscriber.Config;
using Wayscriber.Config.Storage;
using Wayscriber.Domain;
using Wayscriber.Foundation;
using Wayscriber.Platform.Wayland;
using Wayscriber.Services.Images;
using Wayscriber.Services.Persistence;
using Wayscriber.TestSupport;

namespace Wayscriber.App.Tests;

/// <summary>An application started as a daemon, its owner loop driven by hand, showing on fake layer-shell compositors.</summary>
internal sealed class Daemon : IDisposable
{
    private const int DefaultAutosaveSeconds = 30;

    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic;

    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory( "sm-daemon-control-" );

    private readonly ActiveApplication _app;

    private readonly ConfigurationStore _store;

    private readonly List<FakeWaylandCompositor> _servers = [];

    /// <summary>How many outputs each fake compositor offers, side by side.</summary>
    private readonly int _outputs;

    /// <param name="launch">The launch's own arguments in place of <c>--daemon</c>, as for an overlay started without the daemon.</param>
    /// <param name="saved">A session saved where the launch restores its session from.</param>
    internal Daemon( string? mode = null, bool save = false, int autosaveSeconds = DefaultAutosaveSeconds,
        ApplicationLanguages? languages = null, bool tray = false, string language = "auto",
        Func<Wayscriber.Services.Images.HelperCommand, CancellationToken, Task<Wayscriber.Services.Images.CompanionResult>>? launcher = null,
        string? companionDirectory = null, string[]? launch = null, Session? saved = null,
        Action<AppPaths, ConfigurationStore>? prepare = null,
        Func<CancellationToken, Task<Wayscriber.Services.Integration.SetupResult>>? backgroundSetup = null, DesktopTools? tools = null, int outputs = 1,
        Func<CancellationToken, Task<Wayscriber.Services.Diagnostics.DoctorReport>>? debugInfo = null, TimeProvider? time = null,
        FileOperations? files = null )
    {
        _outputs = outputs;
        var paths = new AppPaths( _root.FullName, _root.FullName, _root.FullName, _root.FullName );
        var store = new ConfigurationStore( paths );
        _store = store;
        Assert.True( store.Save( new( )
        {
            Daemon = new( ) { Tray = tray },
            Ui = new( ) { Language = language },
            Overlay = new( ) { PreferredOutput = "TEST" },
            Session = new( ) { Save = save, AutosaveSeconds = autosaveSeconds }
        } ).Success );

        if ( saved is not null )
        {
            using var sessions = new SessionStore( paths.DefaultSession );
            Assert.True( sessions.Save( saved, 0 ).Success );
        }

        prepare?.Invoke( paths, store );
        new OnboardingStore( paths.Onboarding ).Load( existingProfile: true );

        string[] arguments = launch ?? (mode is null ? ["--daemon"] : ["--daemon", "--mode", mode]);
        _app = new( LaunchOptions.Parse( arguments ), paths, store, store.Load( ), languages ?? ApplicationLanguages.Shipped,
            launcher ?? new ConfiguratorRunner( ).RunAsync, companionDirectory ?? _root.FullName, tools ?? TestDesktopTools.Create( ),
            time: time, debugInfo: debugInfo, files: files );

        _app.Desktop.BackgroundSetup = backgroundSetup;
        ShowingInternals.Field( _app.Showing, "_daemonPolicy", new DaemonPolicy( TimeSpan.FromSeconds( 0.3 ), TimeProvider.System.TimestampFrequency ) );
        Controller = _app.Controller;
    }

    internal InteractionController Controller { get; }

    internal DesktopIntegration Desktop => _app.Desktop;

    internal SessionCoordinator Sessions => _app.Sessions;

    internal SettingsCoordinator Settings => _app.Settings;

    internal ShowingLifecycle Showing => _app.Showing;

    internal ContentTransfer Content => _app.Content;

    internal OnboardingStartup Onboarding => _app.Onboarding;

    internal OwnerCompletionQueue<OwnerResult> Completions => _app.Completions;

    internal SessionPersistence Persistence => _app.Persistence;

    internal AppPaths Paths => _app.Paths;

    internal ConfigurationStore ConfigStore => _app.ConfigStore;

    internal ShowNotices ShowNotices => _app.ShowNotices;

    internal OperationWorkers Workers => _app.Workers;

    internal OwnerJobs Jobs => _app.Jobs;

    internal ShutdownSteps Shutdown => _app.Shutdown;

    internal IOwnerParticipant[] Participants { get => _app.Participants; set => _app.Participants = value; }

    /// <summary>Makes the clipboard every copy and delivery goes through a stand-in, which the application has no surface for.</summary>
    internal void UseClipboard( Wayscriber.Services.Clipboard.ClipboardService clipboard ) =>
        typeof( ContentTransfer ).GetField( "_clipboard", Flags )!.SetValue( _app.Content, clipboard );

    /// <summary>
    /// A desktop integration that acts on <paramref name="controller"/> as this application's acts on its own, asking this application for the
    /// overlay, the configuration and its showing.
    /// </summary>
    internal DesktopIntegration DesktopOver( InteractionController controller )
    {
        var launch = LaunchOptions.Parse( ["--daemon"] );
        var context = new OwnerContext( controller, result => Completions.Post( result ), Workers, Jobs, NullLogger.Instance, TimeProvider.System,
            Paths, launch, _app );
        var setup = new DesktopSetup( TestDesktopTools.Create( ), _root.FullName, new ConfiguratorRunner( ).RunAsync,
            _ => Task.FromResult( DaemonControlTests.Report( ) ), new( TimeProvider.System ), _store.WritePath, Paths.Log, new( context ) );

        return new( context, _app.Showing, setup );
    }

    internal WaylandOverlayRuntime? Overlay => _app.Showing.Overlay;

    internal void Handle( OwnerResult request ) => _app.Handle( request );

    internal void Run( Outcome outcome ) => _app.Run( outcome );

    internal void CheckUpdates( bool manual ) => _app.Desktop.CheckUpdates( manual );

    /// <summary>The arguments the About window would be opened with now.</summary>
    internal string[] AboutArguments( ) => _app.Desktop.AboutArguments( );

    internal void AfterOwnerStep( ) => _app.AfterOwnerStep( );

    /// <summary>The step of the owner loop as a new delegate. Read it once before measuring, so calling it allocates only what the step does.</summary>
    internal Action OwnerStep => _app.StepOwner;

    /// <summary>What follows each step of the owner loop, as a new delegate like <see cref="OwnerStep"/>.</summary>
    internal Action AfterStep => _app.AfterOwnerStep;

    internal void ReloadLanguage( string language )
    {
        Assert.True( _store.Save( Controller.State.Config with { Ui = new( ) { Language = language } } ).Success );
        Handle( new ConfigChanged( _store.Load( ) ) );
    }

    internal void StartTray( ) => _app.Desktop.StartTray( );

    internal void StartShortcuts( )
    {
        Directory.CreateDirectory( Path.GetDirectoryName( Paths.DesktopEntry )! );
        File.WriteAllText( Paths.DesktopEntry, "[Desktop Entry]\nName=Wayscriber\n" );
        _app.Desktop.StartShortcuts( );
    }

    /// <summary>Hides the overlay as the daemon does.</summary>
    internal void Hide( ) => _app.Showing.Hide( );

    /// <summary>Whether the settings worker has written everything queued so far, such as the update check record.</summary>
    internal bool SettingsWritten => _app.Settings.Work.IsCompleted;

    internal void DrainUntil( Func<bool> ready ) => DrainUntil( ready, Handle );

    internal void DrainUntil<T>( Predicate<T> expected ) where T : OwnerResult
    {
        var received = false;
        DrainUntil( ( ) => received, result =>
        {
            Handle( result );
            if ( result is T typed && expected( typed ) )
            {
                received = true;
            }
        } );
    }

    private void DrainUntil( Func<bool> ready, Action<OwnerResult> handle )
    {
        var deadline = DateTime.UtcNow + TimeSpan.FromSeconds( 10 );
        while ( !ready( ) && DateTime.UtcNow < deadline )
        {
            Completions.Wait( TimeSpan.FromMilliseconds( 20 ) );
            Completions.Drain( handle );
        }

        Assert.True( ready( ) );
    }

    internal void Dispatch( Effect effect ) => _app.Effects( effect );

    internal void SaveSessionAndWait( )
    {
        Dispatch( new SaveSession( Controller.PersistenceSnapshot ) );
        DrainUntil( ( ) => !Persistence.Saving );
        Assert.False( _app.Sessions.SaveFailed );
    }

    internal int RunLoop( ) => _app.RunLoop( );

    /// <summary>
    /// Writes a read-only field of the application by its name. Only two tests need it, one for another controller and one for a recording
    /// logger. Everything a test reads has a member of its own here.
    /// </summary>
    internal void Field( string name, object? value ) => typeof( ActiveApplication ).GetField( name, Flags )!.SetValue( _app, value );

    /// <summary>A field of the showing lifecycle that has no surface of its own.</summary>
    internal object? ShowingField( string name ) => ShowingInternals.Field( _app.Showing, name );

    /// <summary>What the showing still to come opens with.</summary>
    internal PendingShowing Pending => ( PendingShowing ) ShowingField( "_pending" )!;

    /// <summary>The showing requests resolve against: the one a stop keeps, or the state itself.</summary>
    internal ShowingState CurrentShowing => _app.Showing.State is ShowingState.Stopped stopped ? stopped.Showing : _app.Showing.State;

    /// <summary>The show or hide queued for the end of the step, as the lifecycle action said it.</summary>
    internal DaemonAction QueuedAction => CurrentShowing switch
    {
        ShowingState.ShowQueued => DaemonAction.Show,
        ShowingState.HideQueued => DaemonAction.Hide,
        _ => DaemonAction.None
    };

    /// <summary>Shows the overlay as the daemon does, on a new fake compositor.</summary>
    internal void ShowThroughApplication( ) => OnNewCompositor( ( ) => ShowingInternals.Invoke( _app.Showing, "ShowOverlay" ) );

    /// <summary>Applies lifecycle using the test's current display, including an intentionally missing display.</summary>
    internal void ApplyLifecycleWithoutCompositor( ) => _app.Showing.AfterStep( );

    /// <summary>Applies the pending show or hide as the owner loop does; a showing it starts connects to a new fake compositor.</summary>
    internal void ApplyLifecycle( ) => OnNewCompositor( _app.Showing.AfterStep );

    internal void FinishLookup( ) => OnNewCompositor( ( ) => DrainUntil( ( ) => Overlay is not null ) );

    /// <summary>Runs the owner loop until the overlay shows a frame.</summary>
    internal void PumpUntilShown( bool settleOwner = true )
    {
        PumpUntil( ( ) => Overlay!.ShownPixel( new( 100, 300 ) ) is not null, TimeSpan.FromSeconds( 5 ), settleOwner );

        Assert.NotNull( Overlay!.ShownPixel( new( 100, 300 ) ) );
    }

    /// <summary>Runs the owner loop of the overlay shown until <paramref name="ready"/>, or until <paramref name="limit"/> passes.</summary>
    internal void PumpUntil( Func<bool> ready, TimeSpan? limit = null, bool settleOwner = true )
    {
        var handle = new Action<OwnerResult>( _app.Handle );
        Action afterStep = settleOwner ? _app.AfterOwnerStep : static ( ) => { };
        var deadline = DateTime.UtcNow + (limit ?? TimeSpan.FromSeconds( 10 ));
        while ( !ready( ) && DateTime.UtcNow < deadline )
        {
            Overlay!.Step( Completions, handle, TimeSpan.Zero );
            afterStep( );
            Thread.Sleep( 5 );
        }
    }

    /// <summary>What the overlay asked of the fake compositor it showed on last.</summary>
    internal IReadOnlyList<string> Requests => _servers[^1].Requests;

    private void OnNewCompositor( Action action )
    {
        var server = new FakeWaylandCompositor( [.. FakeWaylandCompositor.OverlayGlobals( ), .. Outputs( )] ) { SurfaceSize = (800, 600) };

        _servers.Add( server );
        using var socket = NativeEnvironmentVariable.Unset( "WAYLAND_SOCKET" );
        using var display = NativeEnvironmentVariable.Set( "WAYLAND_DISPLAY", server.SocketPath );
        action( );
    }

    /// <summary>
    /// The first output is TEST, the preferred one; the others stand to its right. Several outputs come with xdg-output, which reports the
    /// geometry a showing across monitors needs.
    /// </summary>
    private IEnumerable<FakeGlobal> Outputs( )
    {
        for ( var index = 0; index < _outputs; index++ )
        {
            var name = index == 0 ? "TEST" : "TEST-" + (index + 1);

            yield return new( 105 + ( uint ) index, "wl_output", 4, new( name, 800, 600, index * 800, 0, 800, 600 ) );
        }

        if ( _outputs > 1 )
        {
            yield return new( 105 + ( uint ) _outputs, "zxdg_output_manager_v1", 3 );
        }
    }

    public void Dispose( )
    {
        // This constructor-only fixture skips RunLoop's worker joins. Finish writes before deleting its private profile.
        ShutdownWait.For( _app.Sessions.Recoveries.Work, TimeSpan.FromSeconds( 10 ) );
        ShutdownWait.For( _app.Settings.Work, TimeSpan.FromSeconds( 10 ) );
        _app.Dispose( );
        foreach ( var server in _servers )
        {
            server.Dispose( );
        }

        _root.Delete( true );
    }
}
