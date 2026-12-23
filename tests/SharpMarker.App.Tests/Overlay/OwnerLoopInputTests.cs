using System.Collections.Immutable;
using System.Diagnostics;
using System.Runtime.Versioning;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.Interaction.Chrome;
using SharpMarker.Services.Persistence;
using SharpMarker.TestSupport;
using ConfigEnvironment = SharpMarker.Config.EnvironmentNames;

namespace SharpMarker.App.Tests;

/// <summary>
/// The owner loop as the application runs it, from the compositor's pointer events and the settings file to the committed pixels and the
/// saved session. The loop has a thread of its own, so the tests see only what leaves it.
/// </summary>
[Collection( "Native overlay" )]
[SupportedOSPlatform( "linux" )]
public sealed class OwnerLoopInputTests
{
    private const int OutputWidthPixels = 800;

    private const int OutputHeightPixels = 600;

    private const uint OutputGlobal = 105;

    /// <summary>The scale the fake compositor announces for each output, so the overlay commits a buffer twice the size of its surface.</summary>
    private const int BufferScale = 2;

    private const int PollMilliseconds = 10;

    private const string PenColorName = "orange";

    private const float PenWidth = 12;

    /// <summary>Turns off both autosaves, the one after a pause and the one after the longest wait, so only the last save writes the stroke.</summary>
    private const int AutosaveOffSeconds = 0;

    private const int StrokeLeft = 200;

    private const int StrokeMiddle = 300;

    private const int StrokeRight = 400;

    private const int StrokeY = 300;

    /// <summary>How far above and below the stroke the canvas must stay empty, well past half the pen's width.</summary>
    private const int BesideStroke = 40;

    private static readonly TimeSpan Limit = TimeSpan.FromSeconds( 10 );

    private static readonly Rgba Empty = new( 0, 0, 0, 0 );

    private static readonly Rgba Orange = new( 255, 149, 0 );

    private static readonly Rgba Green = new( 0, 255, 0 );

    private static readonly Rgba Blue = new( 0, 0, 255 );

    [Fact]
    public async Task ADragShowsItsStrokeInTheCommittedFrame( )
    {
        await using var run = new OwnerRun( );
        await run.WaitUntilShownAsync( );
        await run.WaitUntilAsync( ( ) => run.PixelAt( StrokeMiddle, StrokeY ) == Empty, "an empty canvas" );

        DrawStroke( run );
        await run.WaitUntilAsync( ( ) => run.PixelAt( StrokeMiddle, StrokeY ) == Orange, "the stroke in a committed frame" );

        Assert.Equal( Empty, run.PixelAt( StrokeMiddle, StrokeY - BesideStroke ) );
        Assert.Equal( Empty, run.PixelAt( StrokeMiddle, StrokeY + BesideStroke ) );
        await run.StopAsync( );
    }

    [Fact]
    public async Task AStoppedOverlayLeavesTheStrokeInItsFile( )
    {
        await using var run = new OwnerRun( save: true );
        await run.WaitUntilShownAsync( );

        DrawStroke( run );
        await run.WaitUntilAsync( ( ) => run.PixelAt( StrokeMiddle, StrokeY ) == Orange, "the stroke in a committed frame" );

        // The stroke shows while the button is still down. The loop must have read the release too, or the stop would end an unfinished drag.
        await run.WaitUntilAsync( ( ) => run.PageShapes == 1, "the finished stroke on the page" );

        await run.StopAsync( );

        var stroke = Assert.IsType<StrokeShape>( Assert.Single( run.SavedShapes ) );
        Assert.Equal( Orange, stroke.Style.Stroke );
        AssertAlongTheDrag( stroke );
    }

    [Fact]
    public async Task AChangedSettingsFileReachesTheNextFrame( )
    {
        await using var run = new OwnerRun( );
        var bar = await run.WaitUntilShownAsync( );
        await run.WaitUntilAsync( ( ) => run.PixelAt( ( int ) bar.Center.X, ( int ) bar.Center.Y ) is not null, "a committed frame" );
        Assert.Equal( 0, run.CountPixels( bar, Green ) );
        Assert.Equal( 0, run.CountPixels( bar, Blue ) );

        run.ChangeSettings( config => config with { Overlay = config.Overlay with { StatusBarBackground = "#00ff00" } } );
        await run.WaitUntilAsync( ( ) => run.CountPixels( bar, Green ) > 0, "the status bar in its first new colour" );

        // The watcher reads the file once when it starts, which can find the first change. Only a file event can bring the second one.
        run.ChangeSettings( config => config with { Overlay = config.Overlay with { StatusBarBackground = "#0000ff" } } );
        await run.WaitUntilAsync( ( ) => run.CountPixels( bar, Blue ) > 0, "the status bar in its second new colour" );

        await run.StopAsync( );
    }

    private static void DrawStroke( OwnerRun run )
    {
        run.Server.EnterPointer( StrokeLeft, StrokeY );
        run.Server.LeftButton( true );
        run.Server.MovePointer( StrokeMiddle, StrokeY );
        run.Server.MovePointer( StrokeRight, StrokeY );
        run.Server.LeftButton( false );
    }

    /// <summary>The bounds follow the pen's path; half the pen's width is allowed on each side.</summary>
    private static void AssertAlongTheDrag( StrokeShape stroke )
    {
        const float tolerance = PenWidth / 2;
        var bounds = KindCatalog.Create( ).WorldBounds( stroke, null! );

        Assert.InRange( bounds.Left, StrokeLeft - tolerance, StrokeLeft + tolerance );
        Assert.InRange( bounds.Right, StrokeRight - tolerance, StrokeRight + tolerance );
        Assert.InRange( bounds.Top, StrokeY - tolerance, StrokeY + tolerance );
        Assert.InRange( bounds.Bottom, StrokeY - tolerance, StrokeY + tolerance );
    }

    /// <summary>One run of the owner loop on a thread and a fake compositor of its own, with an orange pen on a transparent canvas.</summary>
    private sealed class OwnerRun : IAsyncDisposable
    {
        private readonly FakeWaylandCompositor _server;

        private readonly DirectoryInfo _logs = Directory.CreateTempSubdirectory( "sm-owner-loop-input-" );

        private readonly CancellationTokenSource _stop = new( );

        private readonly TaskCompletionSource<Rect2> _statusBar = new( TaskCreationOptions.RunContinuationsAsynchronously );

        private readonly bool _save;

        private readonly Task<int> _owner;

        private AppPaths? _paths;

        private int _pageShapes;

        internal OwnerRun( bool save = false )
        {
            _save = save;
            _server = new( [
                .. FakeWaylandCompositor.OverlayGlobals( ),
                new( OutputGlobal, "wl_output", 4, new( "TEST", OutputWidthPixels, OutputHeightPixels, 0, 0, OutputWidthPixels, OutputHeightPixels ) )
            ] )
            { SurfaceSize = (OutputWidthPixels, OutputHeightPixels) };

            _server.Memory.ReadsPixels = true;
            _owner = Task.Factory.StartNew( RunOwner, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default );
        }

        internal FakeWaylandCompositor Server => _server;

        /// <summary>How many shapes the active page had after the owner's last step.</summary>
        internal int PageShapes => Volatile.Read( ref _pageShapes );

        /// <summary>The active page's shapes in the session file, read after the loop returned.</summary>
        internal ImmutableArray<Shape> SavedShapes { get; private set; } = [];

        /// <summary>The committed pixel at a point of the surface, where the pointer events have their coordinates too.</summary>
        internal Rgba? PixelAt( int x, int y ) => _server.Memory.PixelAt( x * BufferScale, y * BufferScale );

        internal int CountPixels( Rect2 area, Rgba color )
        {
            var count = 0;
            for ( var y = ( int ) MathF.Ceiling( area.Top ); y < ( int ) area.Bottom; y++ )
            {
                for ( var x = ( int ) MathF.Ceiling( area.Left ); x < ( int ) area.Right; x++ )
                {
                    if ( PixelAt( x, y ) == color )
                    {
                        count++;
                    }
                }
            }

            return count;
        }

        /// <summary>Waits until the overlay is active, and gives the bounds of its status bar.</summary>
        internal async Task<Rect2> WaitUntilShownAsync( )
        {
            await WaitUntilAsync( ( ) => _statusBar.Task.IsCompleted, "an active overlay with its status bar" );

            return await _statusBar.Task;
        }

        /// <summary>Waits for a condition, and fails at the limit or as soon as the loop or the compositor has ended.</summary>
        internal async Task WaitUntilAsync( Func<bool> ready, string expected )
        {
            var clock = Stopwatch.StartNew( );
            while ( !ready( ) )
            {
                if ( _owner.IsCompleted || _server.Failure is not null || clock.Elapsed > Limit )
                {
                    Assert.Fail( Describe( expected ) );
                }

                await Task.Delay( PollMilliseconds, TestContext.Current.CancellationToken );
            }
        }

        /// <summary>Saves changed settings as another program does. Nothing tells the loop, so its own watcher has to find them.</summary>
        internal void ChangeSettings( Func<AppConfig, AppConfig> change )
        {
            var store = new ConfigurationStore( Assert.IsType<AppPaths>( _paths ) );

            Assert.True( store.Save( change( store.Load( ).Config ) ).Success );
        }

        /// <summary>Asks the loop to stop as a stop signal does, and fails unless it ends in time with exit code 0.</summary>
        internal async Task StopAsync( )
        {
            await EndAsync( );
            if ( ExitCode != 0 )
            {
                Assert.Fail( Describe( "the loop to end with exit code 0" ) );
            }
        }

        /// <summary>
        /// Ends the loop if the test has not. Every test stops its loop as its last step, so a loop that fails or still runs here belongs to a
        /// test that has failed already, and throwing would replace that failure.
        /// </summary>
        public async ValueTask DisposeAsync( )
        {
            await EndAsync( );

            _server.Dispose( );
            _stop.Dispose( );
            _logs.Delete( true );
        }

        /// <summary>The loop's exit code, or null while it runs and when it threw.</summary>
        private int? ExitCode => _owner.IsCompletedSuccessfully ? _owner.Result : null;

        private string LogFile => Path.Combine( _logs.FullName, "overlay.log" );

        /// <summary>Posts the stop and waits for the loop up to the limit, without throwing what the loop threw.</summary>
        private async Task EndAsync( )
        {
            _stop.Cancel( );
            await (( Task ) _owner)
                .WaitAsync( Limit, CancellationToken.None )
                .ConfigureAwait( ConfigureAwaitOptions.SuppressThrowing );
        }

        private int RunOwner( )
        {
            string[] launch = ["--active", "--mode", "transparent", "--log-file", LogFile];
            using var socket = NativeEnvironmentVariable.Unset( "WAYLAND_SOCKET" );
            using var wayland = NativeEnvironmentVariable.Set( ConfigEnvironment.WAYLANDDISPLAY, _server.SocketPath );
            using var app = new DaemonControlTests.Daemon( save: _save, autosaveSeconds: AutosaveOffSeconds, launch: launch, prepare: Prepare );

            using var stop = _stop.Token.Register( ( ) => app.Completions.Post( new StopRequested( ) ) );

            app.Participants = [.. app.Participants, new Observer( app, this )];

            var exit = app.RunLoop( );
            if ( _save && exit == 0 )
            {
                SavedShapes = ReadSavedShapes( );
            }

            return exit;
        }

        private void Prepare( AppPaths paths, ConfigurationStore store )
        {
            _paths = paths;
            var config = store.Load( ).Config;
            var drawing = config.Drawing with { DefaultColor = PenColorName, DefaultThickness = PenWidth };

            Assert.True( store.Save( config with { Drawing = drawing } ).Success );
        }

        /// <summary>Reads the file before the application's profile folder is deleted.</summary>
        private ImmutableArray<Shape> ReadSavedShapes( )
        {
            using var store = new SessionStore( _paths!.DefaultSession );
            using var saved = store.Load( ).Value;
            Assert.NotNull( saved );

            return saved.Session.Document.Active.Shapes;
        }

        private string Describe( string expected )
        {
            var cause = _server.Failure ?? ( Exception? ) _owner.Exception;
            var state = _owner.IsCompleted ? "has ended" : "still runs";
            if ( ExitCode is { } exit )
            {
                state = $"has ended with exit code {exit}";
            }

            return $"Expected {expected}. The loop {state}. {cause}\nLog\n{ReadLog( )}\nRequests\n{string.Join( '\n', _server.Requests )}";
        }

        /// <summary>
        /// The application's log, where the loop writes the exceptions it catches. The application may still have it open for writing. A log that
        /// cannot be read gives the reason instead, so it never hides why the test failed.
        /// </summary>
        private string ReadLog( )
        {
            try
            {
                using var file = new FileStream( LogFile, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete );
                using var reader = new StreamReader( file );

                return reader.ReadToEnd( );
            }
            catch ( Exception error ) when ( error is IOException or UnauthorizedAccessException )
            {
                return $"The log could not be read. {error.Message}";
            }
        }

        /// <summary>Hands what the tests need from the controller out of the owner thread, the only one that may read it.</summary>
        private sealed class Observer( DaemonControlTests.Daemon app, OwnerRun run ) : IOwnerParticipant
        {
            public void AfterStep( )
            {
                if ( app.Overlay is not { HasActivated: true } || app.Showing.Stopped )
                {
                    return;
                }

                Volatile.Write( ref run._pageShapes, app.Controller.State.Session.Document.Active.Shapes.Length );
                if ( run._statusBar.Task.IsCompleted )
                {
                    return;
                }

                if ( app.Controller.Build( ).FirstOrDefault( node => node.Payload is StatusVisual ) is { } status )
                {
                    run._statusBar.TrySetResult( status.Bounds );
                }
            }
        }
    }
}
