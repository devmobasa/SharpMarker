using System.Reflection;
using SharpMarker.App;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Platform.Wayland;
using SharpMarker.Services.Persistence;
using SharpMarker.TestSupport;

namespace SharpMarker.App.Tests;

[Collection( "Native overlay" )]
public sealed class SessionOwnerResponsivenessTests
{
    [Theory]
    [InlineData( "save" )]
    [InlineData( "new" )]
    [InlineData( "open" )]
    [InlineData( "save-as" )]
    [InlineData( "rename" )]
    public void OwnerLoopHandlesControlWhileSessionOwnershipIsContended( string action )
    {
        var root = Directory.CreateTempSubdirectory( "sharp-session-responsive-" );
        try
        {
            var paths = new AppPaths( root.FullName, root.FullName, root.FullName, root.FullName );
            var source = Path.Combine( root.FullName, "Current.wayscriber" );
            var destination = Path.Combine( paths.SessionsDirectory, "Destination.wayscriber" );
            using var held = SessionStore.TryAcquireOwnership( source );
            Assert.NotNull( held );
            var configuration = new ConfigurationStore( paths );
            var initial = new AppConfig
            {
                Overlay = new( ) { PreferredOutput = "TEST" },
                Session = new( ) { Path = source, Save = false, RestoreOnStart = false }
            };

            Assert.True( configuration.Save( initial )
                .Success );

            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var type = typeof( ActiveApplication );
            var launch = LaunchOptions.Parse( action == "save" ? ["--daemon", "--active"] : ["--daemon", "--active", "--no-resume-session"] );
            using var app = TestApplication.Create( launch, paths, configuration, configuration.Load( ) );

            T Field<T>( string name ) => ( T ) type.GetField( name, flags )!.GetValue( app )!;

            var controller = Field<InteractionController>( "_controller" );
            var persistence = Field<SessionPersistence>( "_persistence" );
            var queue = Field<OwnerCompletionQueue<OwnerResult>>( "_completions" );
            var handle = new Action<OwnerResult>( app.Handle );
            var effects = new Action<Effect>( app.Effects );
            using var server = new FakeWaylandCompositor( [
                .. FakeWaylandCompositor.OverlayGlobals( ),
                new( 105, "wl_output", 4, new( "TEST", 320, 200, 0, 0, 320,
                    200 ) )
            ] )
            { SurfaceSize = (320, 200) };

            var overlay = new WaylandOverlayRuntime( controller, _ => { }, _ => null, TimeProvider.System,
                Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance, displayName: server.SocketPath );

            ShowingInternals.Install( app.Showing, overlay );
            for ( var i = 0; i < 30; i++ )
            {
                overlay.Step( queue, handle, TimeSpan.Zero );
                Thread.Sleep( 5 );
            }

            Assert.True( overlay.HasActivated );
            if ( action == "save" )
            {
                Assert.True( configuration.Save( initial with { Session = initial.Session with { Save = true } } )
                    .Success );

                handle( new ConfigChanged( configuration.Load( ) ) );
            }

            var elapsed = System.Diagnostics.Stopwatch.StartNew( );
            if ( action == "save" )
            {
                var save = Assert.Single( controller
                    .Execute( CommandNames.SaveSession )
                    .Effects.OfType<SaveSession>( ) );

                effects( save );
            }
            else
            {
                var operation = action switch
                {
                    "new" => SessionFileAction.New,
                    "open" => SessionFileAction.Open,
                    "save-as" => SessionFileAction.SaveAs,
                    _ => SessionFileAction.Rename
                };

                effects( new SessionFileRequest( new( 1 ), operation, operation == SessionFileAction.Open ? destination : "Destination",
                    controller.State.Session ) );
            }

            queue.Post( new StopRequested( ) );
            overlay.Step( queue, handle, TimeSpan.Zero );
            Assert.True( app.Showing.Stopped );
            Assert.True( elapsed.Elapsed < TimeSpan.FromMilliseconds( 250 ), "Owner loop waited for session ownership: " + elapsed.Elapsed );
            persistence.Wait( );
            Assert.True( SpinWait.SpinUntil( ( ) =>
            {
                queue.Drain( handle );

                return app.Sessions.FileFlight is null;
            }, TimeSpan.FromSeconds( 10 ) ) );

            Assert.False( File.Exists( source ) );
            Assert.False( File.Exists( destination ) );
        }
        finally
        {
            root.Delete( true );
        }
    }
}
