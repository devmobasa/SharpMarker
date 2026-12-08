using System.Net.Sockets;
using System.Reflection;
using System.Runtime.Versioning;
using SharpMarker.App;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Platform.Wayland;
using SharpMarker.Services;
using SharpMarker.TestSupport;

namespace SharpMarker.App.Tests;

[Collection( "Native overlay" )]
public sealed class ShutdownSurfaceTests
{
    private const BindingFlags InstanceFields = BindingFlags.Instance | BindingFlags.NonPublic;

    private static readonly TimeSpan OwnerTimeout = TimeSpan.FromSeconds( 10 );

    private static readonly TimeSpan DispatchBudget = TimeSpan.FromSeconds( 2 );

    [Fact]
    [SupportedOSPlatform( "linux" )]
    public async Task StopCannotConnectWhileTheStartupOverlayIsOpening( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-paused-startup-" );
        try
        {
            var paths = AppPaths.ForProfile( root.FullName );
            var store = new ConfigurationStore( paths );
            Assert.True( store.Save( new( ) { Overlay = new( ) { PreferredOutput = "TEST" } } ).Success );

            using var holder = DaemonInstance.Acquire( paths.StateDirectory );
            holder.BindActivation( daemon: true );

            var opening = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );
            using var release = new ManualResetEventSlim( );
            using var cleanup = new CancellationTokenSource( );

            var owner = Task.Factory.StartNew( ( ) => RunPausedStartup( paths, store, holder, opening, release, cleanup.Token ),
                CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default );

            await CheckStartupEndpoint( paths, owner, opening.Task, release, cleanup );
        }
        finally
        {
            root.Delete( true );
        }
    }

    [SupportedOSPlatform( "linux" )]
    private static int RunPausedStartup( AppPaths paths, ConfigurationStore store, DaemonInstance holder, TaskCompletionSource opening,
        ManualResetEventSlim release, CancellationToken cleanup )
    {
        var options = LaunchOptions.Parse( ["--daemon", "--active", "--no-tray"] );
        using var app = TestApplication.Create( options, paths, store, store.Load( ) );

        var queue = QueueOf( app );
        using var stop = cleanup.Register( ( ) => queue.Post( new StopRequested( ) ) );

        ShowingInternals.Field( app.Showing, "_createOverlay", new Func<WaylandRuntimeOptions, string?, string?, WaylandOverlayRuntime>( ( _, _, _ ) =>
        {
            opening.SetResult( );
            release.Wait( OwnerTimeout );

            throw new IOException( "The test releases startup without opening a window." );
        } ) );

        return app.RunLoop( holder );
    }

    [SupportedOSPlatform( "linux" )]
    private static async Task CheckStartupEndpoint( AppPaths paths, Task<int> owner, Task opening, ManualResetEventSlim release,
        CancellationTokenSource cleanup )
    {
        var cancel = TestContext.Current.CancellationToken;
        var socket = Path.Combine( paths.StateDirectory, "activation.sock" );
        try
        {
            await opening.WaitAsync( OwnerTimeout, cancel );
            using var client = new Socket( AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified );
            var address = new UnixDomainSocketEndPoint( socket );

            Assert.True( File.Exists( socket ) );
            var refusal = Assert.Throws<SocketException>( ( ) => client.Connect( address ) );
            Assert.Equal( SocketError.ConnectionRefused, refusal.SocketErrorCode );

            release.Set( );
            var sent = Task.Run( ( ) => DaemonInstance.RequestControl( paths.StateDirectory, DaemonControl.Stop ), cancel );
            var acknowledged = await sent.WaitAsync( OwnerTimeout, cancel );

            Assert.True( acknowledged );
            Assert.Equal( 0, await owner.WaitAsync( OwnerTimeout, cancel ) );
        }
        finally
        {
            release.Set( );
            cleanup.Cancel( );

            await owner.WaitAsync( OwnerTimeout, CancellationToken.None );
        }
    }

    private static OwnerCompletionQueue<OwnerResult> QueueOf( ActiveApplication app ) =>
        ( OwnerCompletionQueue<OwnerResult> ) typeof( ActiveApplication ).GetField( "_completions", InstanceFields )!.GetValue( app )!;

    [Fact]
    [SupportedOSPlatform( "linux" )]
    public async Task OrdinarySocketControlsAreAcknowledgedBeforeTheOwnerRunsThemOnce( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-paused-activation-" );
        try
        {
            var paths = AppPaths.ForProfile( root.FullName );
            var store = new ConfigurationStore( paths );
            var options = LaunchOptions.Parse( ["--daemon", "--no-tray"] );
            using var app = TestApplication.Create( options, paths, store, store.Load( ) );
            using var holder = DaemonInstance.TryAcquire( paths.StateDirectory, daemon: true );
            Assert.NotNull( holder );
            app.Showing.Start( );
            app.RegisterActivation( holder );

            var queue = QueueOf( app );
            var read = new CommandHistoryRequest( false );

            var toggled = DaemonInstance.RequestControl( paths.StateDirectory, DaemonControl.Toggle );
            var released = DaemonInstance.RequestControl( paths.StateDirectory, DaemonControl.DrawOff );
            var beforeDrain = app.Showing.State;

            queue.Drain( app.Handle );
            app.Handle( new CommandHistoryAsked( read ) );
            var answer = await read.Answer.WaitAsync( TimeSpan.Zero, TestContext.Current.CancellationToken );

            Assert.True( toggled );
            Assert.True( released );
            Assert.IsType<ShowingState.Hidden>( beforeDrain );
            Assert.IsType<ShowingState.ShowQueued>( app.Showing.State );
            Assert.Null( Assert.Single( answer.Entries, entry => entry.Command == "toggle" ).Refusal );
            Assert.Single( answer.Entries, entry => entry.Command == "draw_off" );
        }
        finally
        {
            root.Delete( true );
        }
    }

    [Fact]
    public async Task AShowRacingTheTransitionToStoppingIsRefused( )
    {
        using var daemon = new DaemonControlTests.Daemon( );
        var request = ActivationOf( ApplicationOf( daemon ) );

        var reply = new TaskCompletionSource<Task<bool>>( TaskCreationOptions.RunContinuationsAsynchronously );
        var listener = new Thread( ( ) => reply.SetResult( request( new( DaemonControl.Show, 0 ), default ) ) ) { IsBackground = true };
        lock ( daemon.Showing.StopGate )
        {
            listener.Start( );
            Assert.True( SpinWait.SpinUntil( ( ) => listener.ThreadState.HasFlag( ThreadState.WaitSleepJoin ) || reply.Task.IsCompleted, OwnerTimeout ) );
            daemon.Handle( new StopRequested( ) );
        }

        Assert.True( listener.Join( OwnerTimeout ) );
        var decision = reply.Task.Unwrap( );
        Assert.True( decision.IsCompletedSuccessfully );

        Assert.False( await decision );
    }

    [Fact]
    public async Task DisabledRemoteControlRefusesTheLegacySocketAdmission( )
    {
        using var daemon = new DaemonControlTests.Daemon( prepare: ( _, store ) =>
            Assert.True( store.Save( new( ) { Daemon = new( ) { AllowRemoteControl = false, Tray = false } } ).Success ) );
        var request = new ControlRequest( DaemonControl.ExecuteCommand, 0, CommandNames.ToggleWhiteboard );

        var decision = ActivationOf( ApplicationOf( daemon ) )( request, default );
        daemon.DrainUntil( ( ) => decision.IsCompleted );

        Assert.False( await decision );
        Assert.Empty( daemon.Pending.Commands );
    }

    private static ActiveApplication ApplicationOf( DaemonControlTests.Daemon daemon ) =>
        ( ActiveApplication ) typeof( DaemonControlTests.Daemon ).GetField( "_app", InstanceFields )!.GetValue( daemon )!;

    private static Func<ControlRequest, ControlDispatchDeadline, Task<bool>> ActivationOf( ActiveApplication app )
    {
        return typeof( ActiveApplication )
            .GetMethod( "RequestActivation", InstanceFields )!
            .CreateDelegate<Func<ControlRequest, ControlDispatchDeadline, Task<bool>>>( app );
    }

    [Theory]
    [InlineData( true )]
    [InlineData( false )]
    public async Task AnExpiredStopIsDiscardedWhetherOrNotTheCancellationCallbackHasRun( bool signalCancellation )
    {
        var root = Directory.CreateTempSubdirectory( "sm-expired-stop-" );
        try
        {
            using var expiry = new CancellationTokenSource( );

            var decision = DrainExpiredStop( AppPaths.ForProfile( root.FullName ), expiry, signalCancellation );

            await Assert.ThrowsAnyAsync<OperationCanceledException>( ( ) => decision.WaitAsync( OwnerTimeout, TestContext.Current.CancellationToken ) );
        }
        finally
        {
            root.Delete( true );
        }
    }

    private static Task<bool> DrainExpiredStop( AppPaths paths, CancellationTokenSource expiry, bool signalCancellation )
    {
        var store = new ConfigurationStore( paths );
        var options = LaunchOptions.Parse( ["--daemon", "--no-tray"] );
        using var app = TestApplication.Create( options, paths, store, store.Load( ) );
        var time = new ManualTimeProvider( );
        var deadline = new ControlDispatchDeadline( expiry.Token, time, time.GetTimestamp( ), DispatchBudget );

        var decision = ActivationOf( app )( new( DaemonControl.Stop, 0 ), deadline );
        time.Advance( DispatchBudget );
        if ( signalCancellation )
        {
            expiry.Cancel( );
        }
        else
        {
            // The clock reached the deadline while the timer callback still has not run.
            Assert.False( deadline.Token.IsCancellationRequested );
            Assert.False( decision.IsCompleted );
        }

        QueueOf( app ).Drain( app.Handle );

        Assert.False( app.Showing.Stopped );

        return decision;
    }

    [Fact]
    public async Task TheOwnerAcknowledgesStopAndRefusesAShowBehindIt( )
    {
        using var daemon = new DaemonControlTests.Daemon( );
        var time = new ManualTimeProvider( );
        var deadline = new ControlDispatchDeadline( CancellationToken.None, time, time.GetTimestamp( ), DispatchBudget );
        var stop = new ActivationDispatch( deadline );
        var show = new ActivationDispatch( deadline );
        var cancel = TestContext.Current.CancellationToken;

        daemon.Handle( new ActivationRequested( new( DaemonControl.Stop, 0 ), DispatchDecision: stop ) );
        daemon.Handle( new ActivationRequested( new( DaemonControl.Show, 0 ), DispatchDecision: show ) );

        Assert.True( stop.Task.IsCompletedSuccessfully );
        Assert.True( show.Task.IsCompletedSuccessfully );
        Assert.True( await stop.Task.WaitAsync( TimeSpan.Zero, cancel ) );
        Assert.False( await show.Task.WaitAsync( TimeSpan.Zero, cancel ) );
    }

    [Theory]
    [InlineData( "HYPRLAND_INSTANCE_SIGNATURE", "hyprctl" )]
    [InlineData( "SWAYSOCK", "swaymsg" )]
    [SupportedOSPlatform( "linux" )]
    public async Task PendingFontEnumerationDoesNotDelayDisposalAndLateCompletionIsDiscarded( string compositorVariable, string tool )
    {
        var root = Directory.CreateTempSubdirectory( "sm-shutdown-fonts-" );
        using var compositor = new StandInTool( "printf queried > \"$0.queried\"\nprintf '[]'", tool );
        var environment = new Dictionary<string, string?>
        {
            ["PATH"] = compositor.Folder,
            ["HYPRLAND_INSTANCE_SIGNATURE"] = null,
            ["SWAYSOCK"] = null,
            ["DBUS_SESSION_BUS_ADDRESS"] = "unix:path=" + Path.Combine( root.FullName, "missing-bus" )
        };

        var previous = environment.Keys.ToDictionary( key => key, Environment.GetEnvironmentVariable );
        environment[compositorVariable] = Path.Combine( root.FullName, "owned-control-socket" );
        foreach ( var entry in environment )
        {
            Environment.SetEnvironmentVariable( entry.Key, entry.Value );
        }

        var enumeration = new TaskCompletionSource<FontCatalog>( TaskCreationOptions.RunContinuationsAsynchronously );
        var ready = new TaskCompletionSource<(OwnerCompletionQueue<OwnerResult> Queue, Task Fonts)>( TaskCreationOptions.RunContinuationsAsynchronously );
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var owner = Task.Factory.StartNew( ( ) =>
        {
            var paths = new AppPaths( root.FullName, root.FullName, root.FullName, root.FullName );
            var store = new ConfigurationStore( paths );
            Assert.True( store.Save( new( )
            {
                Daemon = new( ) { Tray = false },
                Overlay = new( ) { PreferredOutput = "TEST" },
                Session = new( ) { Save = false }
            } )
                .Success );

            var type = typeof( ActiveApplication );
            var app = TestApplication.Create( LaunchOptions.Parse( ["--daemon", "--no-tray"] ), paths, store, store.Load( ) );

            var fonts = app.Settings.LoadFonts( enumeration.Task );
            ready.SetResult( (( OwnerCompletionQueue<OwnerResult> ) type.GetField( "_completions", flags )!.GetValue( app )!, fonts) );
            try
            {
                app.Dispose( );
            }
            catch
            {
                enumeration.TrySetResult( new( [] ) );
                app.Dispose( );

                throw;
            }
        }, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default );

        try
        {
            var work = await ready.Task.WaitAsync( TimeSpan.FromSeconds( 10 ), TestContext.Current.CancellationToken );
            await owner.WaitAsync( TimeSpan.FromSeconds( 10 ), TestContext.Current.CancellationToken );
            Assert.False( File.Exists( compositor.Path + ".queried" ), "Shutdown construction must not query compositor control tools." );
            Assert.False( enumeration.Task.IsCompleted, "The native enumeration stays pending after application disposal." );
            Assert.False( work.Queue.Post( new FontsFound( new( [] ) ) ) );
            enumeration.SetResult( new( [] ) );
            await work.Fonts.WaitAsync( TimeSpan.FromSeconds( 10 ), TestContext.Current.CancellationToken );
        }
        finally
        {
            enumeration.TrySetResult( new( [] ) );
            try
            {
                await owner.WaitAsync( TimeSpan.FromSeconds( 10 ), TestContext.Current.CancellationToken );
            }
            finally
            {
                foreach ( var entry in previous )
                {
                    Environment.SetEnvironmentVariable( entry.Key, entry.Value );
                }

                root.Delete( true );
            }
        }
    }

    [Fact]
    public async Task ShutdownUnmapsBeforeWaitingForAnUnfinishedWorker( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-shutdown-surface-" );
        using var server = new FakeWaylandCompositor( [
            .. FakeWaylandCompositor.OverlayGlobals( ),
            new( 105, "wl_output", 4, new( "TEST", 320, 200, 0, 0, 320,
                200 ) )
        ] )
        { SurfaceSize = (320, 200) };

        var blocked = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );
        var ready = new TaskCompletionSource<OwnerCompletionQueue<OwnerResult>>( TaskCreationOptions.RunContinuationsAsynchronously );
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var owner = Task.Factory.StartNew( ( ) =>
        {
            var paths = new AppPaths( root.FullName, root.FullName, root.FullName, root.FullName );
            var store = new ConfigurationStore( paths );
            Assert.True( store.Save( new( ) { Overlay = new( ) { PreferredOutput = "TEST" }, Session = new( ) { Save = false } } )
                .Success );

            var type = typeof( ActiveApplication );
            using var app = TestApplication.Create( LaunchOptions.Parse( ["--daemon", "--no-tray"] ), paths, store, store.Load( ) );

            var controller = ( InteractionController ) type.GetField( "_controller", flags )!.GetValue( app )!;
            var queue = ( OwnerCompletionQueue<OwnerResult> ) type.GetField( "_completions", flags )!.GetValue( app )!;
            controller.Execute( CommandNames.EnterTextMode );
            controller.Handle( new PointerButton( 0, new( 100, 400 ), MouseButton.Left, true, Modifiers.None ) );
            controller.Handle( new PointerButton( 0, new( 100, 400 ), MouseButton.Left, false, Modifiers.None ) );
            controller.Handle( new TextCommit( 0, "Text survives early unmapping", 0, 0 ) );
            Assert.Empty( controller.State.Scene.Shapes );
            var overlay = new WaylandOverlayRuntime( controller, _ => { }, _ => null, TimeProvider.System,
                Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance, displayName: server.SocketPath );

            ShowingInternals.Install( app.Showing, overlay );
            type.GetField( "_onboardingWork", flags )!.SetValue( app, blocked.Task );
            ready.SetResult( queue );
            var status = app.RunLoop( );
            Assert.Equal( "Text survives early unmapping", Assert.IsType<TextShape>( Assert.Single( controller.State.Scene.Shapes ) )
                .Text );

            return status;
        }, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default );

        try
        {
            var queue = await ready.Task.WaitAsync( TimeSpan.FromSeconds( 10 ), TestContext.Current.CancellationToken );
            var deadline = DateTime.UtcNow + TimeSpan.FromSeconds( 10 );
            while ( !server.Requests.Any( item => item.StartsWith( "wl_surface.attach ", StringComparison.Ordinal ) && item != "wl_surface.attach null" ) &&
                    DateTime.UtcNow < deadline )
            {
                await Task.Delay( 10, TestContext.Current.CancellationToken );
            }

            Assert.Contains( server.Requests, item => item.StartsWith( "wl_surface.attach ", StringComparison.Ordinal ) && item != "wl_surface.attach null" );
            queue.Post( new StopRequested( ) );

            // The worker stays blocked until the finally block, so any wait still proves unmapping came first; a busy runner needs more than 1 s.
            deadline = DateTime.UtcNow + TimeSpan.FromSeconds( 10 );
            while ( !server.Requests.Contains( "wl_surface.attach null" ) && DateTime.UtcNow < deadline )
            {
                await Task.Delay( 10, TestContext.Current.CancellationToken );
            }

            Assert.Contains( "wl_surface.attach null", server.Requests );
            Assert.False( owner.IsCompleted, "The held worker must still be pending when the overlay disappears." );
        }
        finally
        {
            blocked.TrySetResult( );
            await owner.WaitAsync( TimeSpan.FromSeconds( 10 ), TestContext.Current.CancellationToken );
            root.Delete( true );
        }
    }
}
