using System.Diagnostics;
using System.Runtime.Versioning;
using SharpMarker.App;
using SharpMarker.Services.Persistence;
using SharpMarker.Services.Processes;
using SharpMarker.TestSupport;

namespace SharpMarker.App.Tests;

/// <summary>
/// A hidden daemon has no connection to its compositor, so it can outlive the desktop session. It then saves and gives the profile to the
/// next session's daemon. While its own compositor runs, it keeps the profile.
/// </summary>
[Collection( "Native overlay" )]
[SupportedOSPlatform( "linux" )]
public sealed class DaemonHandoverTests
{
    private const string RecordCall = "printf '%s ' \"$@\" | tr '\\n' ' ' >> \"$0.calls\"\nprintf '\\n' >> \"$0.calls\"\nprintf '73\\n'\n";

    private const string Started = "Allocator tuning:";

    private const int ProfileInUse = 75;

    private static readonly TimeSpan HandoverTimeout = TimeSpan.FromSeconds( 45 );

    [Fact]
    public async Task ADaemonGivesTheProfileUpOnlyAfterItsCompositorEnded( )
    {
        var cancel = TestContext.Current.CancellationToken;
        var root = Directory.CreateTempSubdirectory( "sm-handover-" );
        var session = Path.Combine( root.FullName, "drawing.smsession" );
        var config = await StopSignalsTests.WriteConfig( root, session );
        var display = Directory.CreateDirectory( Path.Combine( root.FullName, "display" ) );
        var compositor = Compositor( display );
        try
        {
            using var old = Start( root, config, compositor, "old.log", out var oldLog );
            var oldOutput = StopSignalsTests.Drain( old );
            try
            {
                await StopSignalsTests.WaitForLog( old, oldLog, Started );
                await StopSignalsTests.Client( Daemon( root, config, compositor, oldLog ), ["--do", "new_scene", "--wait"], oldLog );

                await StopSignalsTests.Client( Daemon( root, config, compositor, oldLog ), ["--toggle"], oldLog );

                // A second daemon in the same desktop session is refused, and the first one keeps running. The second one asks only after it
                // waited for the profile, so the first one is hidden by then.
                using ( var duplicate = Start( root, config, compositor, "duplicate.log", out _ ) )
                {
                    var output = StopSignalsTests.Drain( duplicate );
                    try
                    {
                        await duplicate.WaitForExitAsync( cancel ).WaitAsync( HandoverTimeout, cancel );
                    }
                    finally
                    {
                        await StopSignalsTests.Stop( duplicate );
                        await output;
                    }

                    Assert.Equal( ProfileInUse, duplicate.ExitCode );
                    Assert.False( old.HasExited );
                }

                compositor.Dispose( );
                display.Create( );
                compositor = Compositor( display );

                using var next = Start( root, config, compositor, "next.log", out var nextLog );
                var nextOutput = StopSignalsTests.Drain( next );
                try
                {
                    await old.WaitForExitAsync( cancel ).WaitAsync( HandoverTimeout, cancel );
                    Assert.Equal( 0, old.ExitCode );

                    await StopSignalsTests.WaitForLog( next, nextLog, Started );
                    AssertSavedScenes( session );

                    // An answer means that the new daemon runs its loop, so a signal ends it in the ordinary way.
                    await StopSignalsTests.Client( Daemon( root, config, compositor, nextLog ), ["--status"], nextLog );

                    await StopSignalsTests.Send( next, "-TERM" );
                    await next.WaitForExitAsync( cancel ).WaitAsync( HandoverTimeout, cancel );
                    Assert.Equal( 0, next.ExitCode );
                }
                finally
                {
                    await StopSignalsTests.Stop( next );
                    await nextOutput;
                }
            }
            finally
            {
                await StopSignalsTests.Stop( old );
                await oldOutput;
            }
        }
        finally
        {
            compositor.Dispose( );
            root.Delete( true );
        }
    }

    [Theory]
    [InlineData( "en", "The desktop session that started Wayscriber has ended." )]
    [InlineData( "zh-CN", "启动 Wayscriber 的桌面会话已结束" )]
    public async Task AShowingAfterTheCompositorEndedStopsTheDaemonAndSaysSo( string language, string expected )
    {
        await using var notifier = new RecordedTool( 1, RecordCall );
        using var compositor = Compositor( Directory.CreateTempSubdirectory( "sm-handover-" ) );
        using var display = NativeEnvironmentVariable.Set( "WAYLAND_DISPLAY", compositor.SocketPath );
        using var inherited = NativeEnvironmentVariable.Unset( "WAYLAND_SOCKET" );
        using var daemon = new DaemonControlTests.Daemon( language: language,
            tools: TestDesktopTools.Create( ) with { Notifier = notifier.Tool.Path } );
        StartedOn( daemon, compositor );

        Assert.False( daemon.Showing.CanYield( ) );

        compositor.Dispose( );
        Assert.True( daemon.Showing.CanYield( ) );
        daemon.Handle( new ShowRequested( ) );
        Assert.False( daemon.Showing.CanYield( ) );

        Assert.Equal( 0, daemon.RunLoop( ) );

        Assert.True( daemon.Showing.Stopped );
        Assert.Contains( expected, Assert.Single( notifier.Tool.Calls( ) ), StringComparison.Ordinal );
    }

    /// <summary>The next compositor took the name, and no other daemon was started: the overlay opens there, as before.</summary>
    [Fact]
    public void AShowingOpensOnTheCompositorThatTookTheName( )
    {
        var directory = Directory.CreateTempSubdirectory( "sm-handover-" );
        using var first = Compositor( directory );
        using var display = NativeEnvironmentVariable.Set( "WAYLAND_DISPLAY", first.SocketPath );
        using var inherited = NativeEnvironmentVariable.Unset( "WAYLAND_SOCKET" );
        using var daemon = new DaemonControlTests.Daemon( );
        StartedOn( daemon, first );

        first.Dispose( );
        Assert.True( daemon.Showing.CanYield( ) );
        directory.Create( );
        using var second = Compositor( directory );
        daemon.Handle( new ShowRequested( ) );
        daemon.ApplyLifecycleWithoutCompositor( );

        Assert.NotNull( daemon.Overlay );
        Assert.False( daemon.Showing.Stopped );
        Assert.False( daemon.Showing.CanYield( ) );
        daemon.Hide( );
    }

    /// <summary>The application reads its display from this process's environment, which the tests that run beside this one share.</summary>
    private static void StartedOn( DaemonControlTests.Daemon daemon, FakeWaylandCompositor compositor )
    {
        var hooks = ( ShowingHooks ) ShowingInternals.Field( daemon.Showing, "_hooks" )!;
        var display = DisplaySocket.Remember( name => name == "WAYLAND_DISPLAY" ? compositor.SocketPath : null );
        Assert.NotNull( display );

        ShowingInternals.Field( daemon.Showing, "_hooks", hooks with { Display = display } );
    }

    private static void AssertSavedScenes( string session )
    {
        using var store = new SessionStore( session );
        using var saved = store.Load( ).Value;

        Assert.NotNull( saved );
        Assert.Equal( 2, saved.Session.Document.Scenes.Length );
    }

    private static FakeWaylandCompositor Compositor( DirectoryInfo directory ) => new( directory, "wayland-7",
        [.. FakeWaylandCompositor.OverlayGlobals( ), new( 105, "wl_output", 4, new( "TEST", 320, 200, 0, 0, 320, 200 ) )] )
    { SurfaceSize = (320, 200) };

    private static Process Start( DirectoryInfo root, string config, FakeWaylandCompositor compositor, string name, out string log )
    {
        log = Path.Combine( root.FullName, name );

        return Process.Start( Daemon( root, config, compositor, log ) )!;
    }

    private static ProcessStartInfo Daemon( DirectoryInfo root, string config, FakeWaylandCompositor compositor, string log )
    {
        var info = StopSignalsTests.Isolated( root, ["--daemon", "--config", config, "--log-file", log] );
        info.Environment["WAYLAND_DISPLAY"] = compositor.SocketPath;

        return info;
    }
}
