using System.Reflection;
using SharpMarker.App;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Platform.Wayland;
using SharpMarker.TestSupport;

namespace SharpMarker.App.Tests;

[Collection( "Native overlay" )]
public sealed class ShutdownSurfaceTests
{
    [Theory]
    [InlineData( "HYPRLAND_INSTANCE_SIGNATURE", "hyprctl" )]
    [InlineData( "SWAYSOCK", "swaymsg" )]
    [System.Runtime.Versioning.SupportedOSPlatform( "linux" )]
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
            var status = ( int ) type.GetMethod( "RunLoop", flags )!.Invoke( app, null )!;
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
