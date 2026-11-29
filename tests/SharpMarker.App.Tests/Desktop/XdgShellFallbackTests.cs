using System.Diagnostics;
using SharpMarker.App;
using SharpMarker.TestSupport;

namespace SharpMarker.App.Tests;

/// <summary>
/// Runs the real application on a GNOME-like desktop against an owned fake compositor that offers xdg-shell but no
/// layer-shell, so the overlay must confirm its activation through keyboard focus.
/// </summary>
[System.Runtime.Versioning.SupportedOSPlatform( "linux" )]
public sealed class XdgShellFallbackTests
{
    [Fact]
    public async Task WithoutKeyboardActivationTheOverlayExitsAfterTwoSecondsAsActivationNotObserved( )
    {
        await using var overlay = await XdgOverlay.StartAsync( daemon: false );
        await overlay.WaitForAsync( ( ) => overlay.Server.Requests.Contains( "wl_surface.attach buffer" ) );

        // The two seconds start when the overlay surface is made, just before its first commit; a slow first frame can use more than one.
        await overlay.UntilAfterFirstCommitAsync( TimeSpan.FromSeconds( 1 ) );
        Assert.False( overlay.Child.HasExited, "The overlay must wait two seconds for its activation" );

        Assert.Equal( 1, await overlay.ExitCodeAsync( ) );
        Assert.Contains( "Overlay closed: ActivationNotObserved.", overlay.Log );
        Assert.DoesNotContain( "input full", overlay.Server.Requests );
        Assert.Null( overlay.Server.Failure );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task KeyboardFocusLossAfterActivationHidesTheOverlayWithoutFailingTheRun( bool daemon )
    {
        await using var overlay = await XdgOverlay.StartAsync( daemon );
        await overlay.ActivateAsync( );

        overlay.Server.LeaveKeyboard( );
        if ( daemon )
        {
            await overlay.WaitForAsync( ( ) => overlay.Log.Contains( "Overlay closed: HiddenAfterFocusLoss; hiding the daemon", StringComparison.Ordinal ) );
            Assert.False( overlay.Child.HasExited, "Focus loss hides the overlay; the daemon stays ready for its next activation" );
            await overlay.TerminateAsync( );
        }

        Assert.Equal( 0, await overlay.ExitCodeAsync( ) );
        Assert.Contains( "Overlay closed: HiddenAfterFocusLoss", overlay.Log );
        Assert.DoesNotContain( "Overlay closed: ActivationNotObserved", overlay.Log );
        Assert.Null( overlay.Server.Failure );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task ACompositorCloseEndsTheOverlayAsClosedByCompositor( bool daemon )
    {
        await using var overlay = await XdgOverlay.StartAsync( daemon );
        await overlay.ActivateAsync( );

        overlay.Server.CloseToplevel( );
        if ( daemon )
        {
            await overlay.WaitForAsync( ( ) => overlay.Log.Contains( "Overlay closed: ClosedByCompositor; hiding the daemon", StringComparison.Ordinal ) );
            Assert.False( overlay.Child.HasExited, "A compositor close hides the daemon's overlay without stopping the daemon" );
            await overlay.TerminateAsync( );
            Assert.Equal( 0, await overlay.ExitCodeAsync( ) );
        }
        else
        {
            Assert.Equal( 1, await overlay.ExitCodeAsync( ) );
            Assert.Contains( "Overlay closed: ClosedByCompositor.", overlay.Log );
        }

        Assert.Null( overlay.Server.Failure );
    }

    private sealed class XdgOverlay : IAsyncDisposable
    {
        private readonly DirectoryInfo _root;

        private readonly string _log;

        private readonly Task<string> _errors;

        private readonly Task<string> _output;

        private XdgOverlay( DirectoryInfo root, FakeWaylandCompositor server, Process child, string log )
        {
            _root = root;
            Server = server;
            Child = child;
            _log = log;
            _errors = child.StandardError.ReadToEndAsync( TestContext.Current.CancellationToken );
            _output = child.StandardOutput.ReadToEndAsync( TestContext.Current.CancellationToken );
        }

        internal FakeWaylandCompositor Server { get; }

        internal Process Child { get; }

        internal string Log => File.Exists( _log ) ? File.ReadAllText( _log ) : "";

        internal static async Task<XdgOverlay> StartAsync( bool daemon )
        {
            var root = Directory.CreateTempSubdirectory( "sharp-next-xdg-" );
            var server = new FakeWaylandCompositor( new FakeGlobal( 101, "wl_compositor", 4 ), new( 102, "wl_shm", 1 ), new( 103, "xdg_wm_base", 7 ),
                new( 104, "wl_seat", 5 ), new( 105, "wl_output", 4, new( "TEST", 320, 200, 0, 0, 320,
                    200 ) ) )
            { SurfaceSize = (320, 200) };

            var log = Path.Combine( root.FullName, "overlay.log" );
            var config = Path.Combine( root.FullName, "config.json" );
            await File.WriteAllTextAsync( config, "{\"schemaVersion\":1,\"session\":{\"save\":false}}", TestContext.Current.CancellationToken );

            var info = new ProcessStartInfo( Environment.GetEnvironmentVariable( "DOTNET_HOST_PATH" ) ?? "dotnet" )
            {
                UseShellExecute = false,
                RedirectStandardError = true,
                RedirectStandardOutput = true
            };

            info.Environment.Clear( );
            info.Environment["PATH"] = Environment.GetEnvironmentVariable( "PATH" );
            info.Environment["LANG"] = "C.UTF-8";
            info.Environment["XDG_CURRENT_DESKTOP"] = "GNOME";
            info.Environment["WAYLAND_DISPLAY"] = server.SocketPath;
            foreach ( var name in new[] { "HOME", "XDG_CONFIG_HOME", "XDG_STATE_HOME", "XDG_DATA_HOME", "XDG_CACHE_HOME", "XDG_RUNTIME_DIR" } )
            {
                var directory = Directory.CreateDirectory( Path.Combine( root.FullName, name ) );
                File.SetUnixFileMode( directory.FullName, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute );
                info.Environment[name] = directory.FullName;
            }

            foreach ( var argument in new[] { typeof( LaunchOptions ).Assembly.Location, "--active", "--config", config, "--log-file", log, "--verbose" } )
            {
                info.ArgumentList.Add( argument );
            }

            if ( daemon )
            {
                info.ArgumentList.Add( "--daemon" );
            }

            return new( root, server, Process.Start( info )!, log );
        }

        /// <summary>Maps the overlay, then gives it its output and the keyboard, as GNOME does for an activated window.</summary>
        internal async Task ActivateAsync( )
        {
            await WaitForAsync( ( ) => Server.Requests.Contains( "wl_surface.attach buffer" ) );
            Server.EnterOutput( "TEST" );
            Server.EnterKeyboard( );
            await WaitForAsync( ( ) => Server.Requests.Contains( "input full" ) );
        }

        /// <summary>Waits until <paramref name="time"/> has passed since the compositor received the overlay surface's first commit.</summary>
        internal async Task UntilAfterFirstCommitAsync( TimeSpan time )
        {
            var first = Server.Requests
                .ToList( )
                .IndexOf( "wl_surface.commit" );

            Assert.True( first >= 0, "The overlay never committed its surface" );

            var remaining = time - Stopwatch.GetElapsedTime( Server.RequestTimes[first] );
            if ( remaining > TimeSpan.Zero )
            {
                await Task.Delay( remaining, TestContext.Current.CancellationToken );
            }
        }

        internal async Task WaitForAsync( Func<bool> ready )
        {
            var deadline = Stopwatch.StartNew( );
            while ( !ready( ) && !Child.HasExited && deadline.Elapsed < TimeSpan.FromSeconds( 10 ) )
            {
                await Task.Delay( 20, TestContext.Current.CancellationToken );
            }

            Assert.True( ready( ), Log.Length > 0 ? Log : "The overlay did not reach the expected state" );
        }

        internal async Task TerminateAsync( )
        {
            using var signal = Process.Start( new ProcessStartInfo( "/bin/kill" )
            {
                ArgumentList = { "-TERM", Child.Id.ToString( System.Globalization.CultureInfo.InvariantCulture ) }
            } )!;

            await signal.WaitForExitAsync( TestContext.Current.CancellationToken );
            Assert.Equal( 0, signal.ExitCode );
        }

        internal async Task<int> ExitCodeAsync( )
        {
            await Child
                .WaitForExitAsync( TestContext.Current.CancellationToken )
                .WaitAsync( TimeSpan.FromSeconds( 10 ), TestContext.Current.CancellationToken );

            return Child.ExitCode;
        }

        public async ValueTask DisposeAsync( )
        {
            if ( !Child.HasExited )
            {
                Child.Kill( entireProcessTree: true );
                await Child.WaitForExitAsync( TestContext.Current.CancellationToken );
            }

            await Task.WhenAll( _errors, _output );
            Child.Dispose( );
            Server.Dispose( );
            _root.Delete( true );
        }
    }
}
