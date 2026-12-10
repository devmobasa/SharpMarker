using System.Reflection;
using Microsoft.Extensions.Logging.Abstractions;
using SharpMarker.App;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Foundation;
using SharpMarker.Platform.Wayland;
using SharpMarker.Services.Images;
using SharpMarker.Services.Persistence;
using SharpMarker.TestSupport;

namespace SharpMarker.App.Tests;

/// <summary>
/// Control requests drained together, before the owner applies the first, resolve against what is pending: a request that changes nothing
/// never cancels a pending show, a passthrough request behind a pending show decides passthrough for it, one behind a pending hide lets the
/// hide finish and then shows again in passthrough, and one before a showing's first frame is decided with that frame, after the startup
/// mode.
/// </summary>
[Collection( "Native overlay" )]
public sealed partial class DaemonControlTests
{
    private const int DefaultAutosaveSeconds = 30;

    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic;

    [Theory]
    [InlineData( new[] { "show", "show" }, false )]
    [InlineData( new[] { "passthrough", "show" }, true )]
    [InlineData( new[] { "show", "passthrough" }, true )]
    [InlineData( new[] { "passthrough", "passthrough" }, false )]
    [InlineData( new[] { "passthrough", "passthrough", "passthrough" }, true )]
    public void QueuedRequestsKeepThePendingShow( string[] requests, bool passthrough )
    {
        using var daemon = new Daemon( );

        foreach ( var request in requests )
        {
            daemon.Handle( request == "show" ? new ShowRequested( ) : new PassthroughRequested( ) );
        }

        Assert.Equal( DaemonAction.Show, daemon.QueuedAction );
        Assert.Equal( passthrough, daemon.Pending.Passthrough );
    }

    /// <summary>
    /// A toggle that hides the overlay, then a passthrough request: later controls resolve against the showing to come, with the usual
    /// toggle debounce. The hide still runs with all its cleanup, which ends Presenter mode here.
    /// </summary>
    [Theory]
    [InlineData( new string[] { }, true, true )]
    [InlineData( new[] { "show" }, true, true )]
    [InlineData( new[] { "passthrough", "show" }, true, false )]
    [InlineData( new[] { "show", "passthrough" }, true, false )]
    [InlineData( new[] { "toggle" }, false, false )]
    [InlineData( new[] { "debounced-toggle" }, true, true )]
    public void RequestsBehindAPendingHideKeepItsCleanupAndResolveAgainstTheReopening( string[] following, bool visible, bool passthrough )
    {
        using var daemon = new Daemon( );
        daemon.ShowThroughApplication( );
        daemon.PumpUntilShown( );
        daemon.Controller.Execute( CommandNames.TogglePresenterMode );
        var first = daemon.Overlay;

        var timestamp = TimeProvider.System.GetTimestamp( );
        daemon.Handle( new ToggleRequested( timestamp ) );
        daemon.Handle( new PassthroughRequested( ) );
        foreach ( var request in following )
        {
            daemon.Handle( request switch
            {
                "show" => new ShowRequested( ),
                "passthrough" => new PassthroughRequested( ),
                "toggle" => new ToggleRequested( timestamp + TimeProvider.System.TimestampFrequency ),
                "debounced-toggle" => new ToggleRequested( timestamp ),
                _ => throw new ArgumentOutOfRangeException( nameof( following ) )
            } );
        }

        daemon.ApplyLifecycle( );

        Assert.Equal( ChromeMode.None, daemon.Controller.State.ChromeMode );
        if ( !visible )
        {
            Assert.Null( daemon.Overlay );
            Assert.False( daemon.Controller.Passthrough );

            return;
        }

        Assert.NotNull( daemon.Overlay );
        Assert.NotSame( first, daemon.Overlay );
        daemon.PumpUntilShown( );
        Assert.Equal( passthrough, daemon.Controller.Passthrough );
    }

    /// <summary>
    /// A daemon started with <c>--mode transparent</c> over a scene left on a whiteboard, shown plainly, then asked for passthrough before its
    /// first frame: the frame applies the startup mode first, so passthrough starts on the live desktop instead of being refused.
    /// </summary>
    [Fact]
    public void APassthroughRequestBeforeTheFirstFrameIsDecidedAfterTheStartupMode( )
    {
        using var daemon = new Daemon( mode: "transparent" );
        daemon.Controller.Execute( CommandNames.ToggleWhiteboard );
        daemon.ShowThroughApplication( );
        Assert.False( Assert.IsType<ShowingState.Opening>( daemon.Showing.State ).Passthrough );

        daemon.Handle( new PassthroughRequested( ) );

        Assert.True( Assert.IsType<ShowingState.Opening>( daemon.Showing.State ).Passthrough );
        Assert.False( daemon.Controller.Passthrough );
        daemon.PumpUntilShown( );
        Assert.True( daemon.Controller.Passthrough );
    }

    /// <summary>An application started as a daemon, its owner loop driven by hand, showing on fake layer-shell compositors.</summary>
    internal sealed class Daemon : IDisposable
    {
        private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory( "sm-daemon-control-" );

        private readonly ActiveApplication _app;

        private readonly ConfigurationStore _store;

        private readonly AppPaths _paths;

        private readonly List<FakeWaylandCompositor> _servers = [];

        /// <summary>How many outputs each fake compositor offers, side by side.</summary>
        private readonly int _outputs;

        /// <param name="launch">The launch's own arguments in place of <c>--daemon</c>, as for an overlay started without the daemon.</param>
        /// <param name="saved">A session saved where the launch restores its session from.</param>
        internal Daemon( string? mode = null, bool save = false, int autosaveSeconds = DefaultAutosaveSeconds,
            ApplicationLanguages? languages = null, bool tray = false, string language = "auto",
            Func<SharpMarker.Services.Images.HelperCommand, CancellationToken, Task<SharpMarker.Services.Images.CompanionResult>>? launcher = null,
            string? companionDirectory = null, string[]? launch = null, Session? saved = null,
            Action<AppPaths, ConfigurationStore>? prepare = null,
            Func<CancellationToken, Task<SharpMarker.Services.Integration.SetupResult>>? backgroundSetup = null, DesktopTools? tools = null, int outputs = 1,
            Func<CancellationToken, Task<SharpMarker.Services.Diagnostics.DoctorReport>>? debugInfo = null, TimeProvider? time = null )
        {
            _outputs = outputs;
            var paths = new AppPaths( _root.FullName, _root.FullName, _root.FullName, _root.FullName );
            var store = new ConfigurationStore( paths );
            _paths = paths;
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
                time: time, debugInfo: debugInfo );

            _app.Desktop.BackgroundSetup = backgroundSetup;
            ShowingInternals.Field( _app.Showing, "_daemonPolicy", new DaemonPolicy( TimeSpan.FromSeconds( 0.3 ), TimeProvider.System.TimestampFrequency ) );
            Controller = ( InteractionController ) Field( "_controller" )!;
        }

        internal InteractionController Controller { get; }

        internal DesktopIntegration Desktop => _app.Desktop;

        internal SessionCoordinator Sessions => _app.Sessions;

        internal SettingsCoordinator Settings => _app.Settings;

        internal ShowingLifecycle Showing => _app.Showing;

        internal ContentTransfer Content => _app.Content;

        /// <summary>Makes the clipboard every copy and delivery goes through a stand-in, which the application has no surface for.</summary>
        internal void UseClipboard( SharpMarker.Services.Clipboard.ClipboardService clipboard ) =>
            typeof( ContentTransfer ).GetField( "_clipboard", Flags )!.SetValue( _app.Content, clipboard );

        /// <summary>
        /// A desktop integration that acts on <paramref name="controller"/> as this application's acts on its own, asking this application for the
        /// overlay, the configuration and its showing.
        /// </summary>
        internal DesktopIntegration DesktopOver( InteractionController controller )
        {
            var queue = ( OwnerCompletionQueue<OwnerResult> ) Field( "_completions" )!;
            var workers = ( OperationWorkers ) Field( "_workers" )!;
            var launch = LaunchOptions.Parse( ["--daemon"] );
            var context = new OwnerContext( controller, queue, workers, NullLogger.Instance, TimeProvider.System, _paths, launch, _app );
            var runner = new SharpMarker.Services.Images.ConfiguratorRunner( );
            var setup = new DesktopSetup( TestDesktopTools.Create( ), _root.FullName, runner.RunAsync, _ => Task.FromResult( Report( ) ),
                new( TimeProvider.System ), _store.WritePath, _paths.Log, new( context ) );

            return new( context, _app.Showing, setup );
        }

        internal WaylandOverlayRuntime? Overlay => _app.Showing.Overlay;

        internal void Handle( OwnerResult request ) => _app.Handle( request );

        internal void Run( Outcome outcome ) => _app.Run( outcome );

        internal void CheckUpdates( bool manual ) => _app.Desktop.CheckUpdates( manual );

        /// <summary>The arguments the About window would be opened with now.</summary>
        internal string[] AboutArguments( ) => _app.Desktop.AboutArguments( );

        internal void AfterOwnerStep( ) => Invoke( "AfterOwnerStep" );

        /// <summary>A step of the owner loop as a delegate made once, so calling it allocates only what the step does.</summary>
        internal Action Step( string method ) => typeof( ActiveApplication ).GetMethod( method, Flags )!.CreateDelegate<Action>( _app );

        internal void ReloadLanguage( string language )
        {
            Assert.True( _store.Save( Controller.State.Config with { Ui = new( ) { Language = language } } ).Success );
            Handle( new ConfigChanged( _store.Load( ) ) );
        }

        internal void StartTray( ) => _app.Desktop.StartTray( );

        internal void StartShortcuts( )
        {
            Directory.CreateDirectory( Path.GetDirectoryName( _paths.DesktopEntry )! );
            File.WriteAllText( _paths.DesktopEntry, "[Desktop Entry]\nName=Wayscriber\n" );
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
            var queue = ( OwnerCompletionQueue<OwnerResult> ) Field( "_completions" )!;
            var deadline = DateTime.UtcNow + TimeSpan.FromSeconds( 10 );
            while ( !ready( ) && DateTime.UtcNow < deadline )
            {
                queue.Wait( TimeSpan.FromMilliseconds( 20 ) );
                queue.Drain( handle );
            }

            Assert.True( ready( ) );
        }

        internal void Dispatch( Effect effect ) => _app.Effects( effect );

        internal void SaveSessionAndWait( )
        {
            var persistence = ( SessionPersistence ) Field( "_persistence" )!;
            Dispatch( new SaveSession( Controller.PersistenceSnapshot ) );
            DrainUntil( ( ) => !persistence.Saving );
            Assert.False( _app.Sessions.SaveFailed );
        }

        internal int RunLoop( ) => _app.RunLoop( );

        internal object? Field( string name ) => typeof( ActiveApplication ).GetField( name, Flags )!.GetValue( _app );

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
            var type = typeof( ActiveApplication );
            var queue = ( OwnerCompletionQueue<OwnerResult> ) Field( "_completions" )!;
            var handle = new Action<OwnerResult>( _app.Handle );
            Action afterStep = settleOwner ? type.GetMethod( "AfterOwnerStep", Flags )!.CreateDelegate<Action>( _app ) : static ( ) => { };
            var deadline = DateTime.UtcNow + (limit ?? TimeSpan.FromSeconds( 10 ));
            while ( !ready( ) && DateTime.UtcNow < deadline )
            {
                Overlay!.Step( queue, handle, TimeSpan.Zero );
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

        private void Invoke( string method, params object[] arguments ) => typeof( ActiveApplication ).GetMethod( method, Flags )!.Invoke( _app, arguments );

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
}
