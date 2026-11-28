using System.Diagnostics;
using SharpMarker.App;
using SharpMarker.TestSupport;

namespace SharpMarker.App.Tests;

public sealed class DaemonTests
{
    [System.Runtime.Versioning.SupportedOSPlatform( "linux" )]
    [Theory]
    [InlineData( false, false )]
    [InlineData( true, false )]
    [InlineData( true, true )]
    public async Task RemovingTheMappedOutputRetainsOnlyTheDaemonForAnotherActivation( bool daemon, bool controlClient )
    {
        var root = Directory.CreateTempSubdirectory( "sharp-next-daemon-close-" );
        using var server = new FakeWaylandCompositor( [
            .. FakeWaylandCompositor.OverlayGlobals( ),
            new( 105, "wl_output", 4, new( "TEST", 320, 200, 0, 0, 320,
                200 ) )
        ] )
        { SurfaceSize = (320, 200) };

        var log = Path.Combine( root.FullName, "overlay.log" );
        var info = new ProcessStartInfo( Environment.GetEnvironmentVariable( "DOTNET_HOST_PATH" ) ?? "dotnet" )
        {
            UseShellExecute = false,
            RedirectStandardError = true,
            RedirectStandardOutput = true
        };

        info.Environment.Clear( );
        info.Environment["PATH"] = Environment.GetEnvironmentVariable( "PATH" );
        info.Environment["LANG"] = "C.UTF-8";
        foreach ( var name in new[] { "HOME", "XDG_CONFIG_HOME", "XDG_STATE_HOME", "XDG_DATA_HOME", "XDG_CACHE_HOME", "XDG_RUNTIME_DIR" } )
        {
            var directory = Directory.CreateDirectory( Path.Combine( root.FullName, name ) );
            File.SetUnixFileMode( directory.FullName, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute );
            info.Environment[name] = directory.FullName;
        }

        var config = Path.Combine( root.FullName, "config.json" );
        await File.WriteAllTextAsync( config, "{\"schemaVersion\":1,\"overlay\":{\"preferredOutput\":\"TEST\"},\"session\":{\"save\":false}}",
            TestContext.Current.CancellationToken );

        info.Environment["WAYLAND_DISPLAY"] = server.SocketPath;
        foreach ( var argument in new[] { typeof( LaunchOptions ).Assembly.Location, "--active", "--config", config, "--log-file", log, "--verbose" } )
        {
            info.ArgumentList.Add( argument );
        }

        if ( daemon )
        {
            info.ArgumentList.Add( "--daemon" );
        }

        if ( daemon && info.Environment["WAYLAND_DISPLAY"] == server.SocketPath )
        {
            info.ArgumentList.Remove( "--active" );
        }

        using var child = Process.Start( info )!;
        var errors = child.StandardError.ReadToEndAsync( CancellationToken.None );
        var output = child.StandardOutput.ReadToEndAsync( CancellationToken.None );

        async Task WaitFor( Func<bool> ready )
        {
            var deadline = Stopwatch.StartNew( );
            while ( !ready( ) && !child.HasExited && deadline.Elapsed < TimeSpan.FromSeconds( 10 ) )
            {
                await Task.Delay( 20, TestContext.Current.CancellationToken );
            }

            Assert.True( ready( ), File.Exists( log ) ? File.ReadAllText( log ) : "Owner did not reach the expected state" );
        }

        async Task Control( string argument )
        {
            var clientInfo = new ProcessStartInfo( info.FileName ) { UseShellExecute = false, RedirectStandardError = true, RedirectStandardOutput = true };
            clientInfo.Environment.Clear( );
            foreach ( var entry in info.Environment )
            {
                clientInfo.Environment[entry.Key] = entry.Value;
            }

            clientInfo.Environment.Remove( "WAYLAND_DISPLAY" ); // Control clients must not connect to a compositor.
            clientInfo.ArgumentList.Add( typeof( LaunchOptions ).Assembly.Location );
            clientInfo.ArgumentList.Add( argument );
            using var client = Process.Start( clientInfo )!;
            Func<string> diagnostics = ( ) => File.Exists( log ) ? File.ReadAllText( log ) : "No owner log";
            await DaemonControlClient.WaitAsync( client, diagnostics, TestContext.Current.CancellationToken );
        }

        Task Activate( ) => controlClient ? Control( "--toggle" ) : Signal( child, "-USR1" );

        try
        {
            if ( daemon )
            {
                await WaitFor( ( ) => File.Exists( log ) && File.ReadAllText( log ).Contains( "Allocator tuning:", StringComparison.Ordinal ) );
                await Activate( );
            }

            await WaitFor( ( ) => server.Requests.Contains( "wl_surface.attach buffer" ) );
            server.RemoveGlobal( 105 );
            if ( daemon )
            {
                await WaitFor( ( ) => File
                    .ReadAllText( log )
                    .Contains( "hiding the daemon", StringComparison.Ordinal ) );

                Assert.False( child.HasExited );
                using var restored = new FakeWaylandCompositor( [
                    .. FakeWaylandCompositor.OverlayGlobals( ),
                    new( 105, "wl_output", 4, new( "TEST", 320, 200, 0, 0, 320,
                        200 ) )
                ] )
                { SurfaceSize = (320, 200) };

                File.Delete( server.SocketPath );
                File.CreateSymbolicLink( server.SocketPath, restored.SocketPath );
                await Task.Delay( 300, TestContext.Current.CancellationToken );
                await Activate( );
                await WaitFor( ( ) => restored.Requests.Contains( "wl_surface.attach buffer" ) );
                Assert.False( child.HasExited, "The second activation must map a new surface after output removal" );
                if ( controlClient )
                {
                    await Control( "--stop" );
                }
                else
                {
                    await Signal( child, "-TERM" );
                }
            }

            await child
                .WaitForExitAsync( TestContext.Current.CancellationToken )
                .WaitAsync( TimeSpan.FromSeconds( 10 ), TestContext.Current.CancellationToken );

            Assert.Equal( daemon ? 0 : 1, child.ExitCode );
        }
        finally
        {
            if ( !child.HasExited )
            {
                child.Kill( entireProcessTree: true );
                await child.WaitForExitAsync( CancellationToken.None );
            }

            await Task.WhenAll( errors, output );
            root.Delete( true );
        }
    }

    [System.Runtime.Versioning.SupportedOSPlatform( "linux" )]
    [Fact]
    public async Task EachDaemonShowOpensOnTheMonitorThatHasFocusNow( )
    {
        var cancel = TestContext.Current.CancellationToken;
        var root = Directory.CreateTempSubdirectory( "sharp-next-daemon-focus-" );

        FakeGlobal[] Globals( ) =>
        [
            .. FakeWaylandCompositor.OverlayGlobals( ),
            new( 105, "wl_output", 4, new( "LEFT", 320, 200, 0, 0, 320,
                200 ) ),
            new( 106, "wl_output", 4, new( "RIGHT", 320, 200, 320, 0, 320,
                200 ) )
        ];

        using var first = new FakeWaylandCompositor( Globals( ) ) { SurfaceSize = (320, 200) };
        using var second = new FakeWaylandCompositor( Globals( ) ) { SurfaceSize = (320, 200) };

        // A stand-in hyprctl reports whichever monitor the test says has focus.
        var focus = Path.Combine( root.FullName, "focused" );
        await File.WriteAllTextAsync( focus, "LEFT", cancel );
        var bin = Directory.CreateDirectory( Path.Combine( root.FullName, "bin" ) );
        var hyprctl = Path.Combine( bin.FullName, "hyprctl" );
        await File.WriteAllTextAsync( hyprctl,
            "#!/bin/sh\nf=$(cat '" +
            focus +
            "')\n" +
            "l=false; r=false; [ \"$f\" = LEFT ] && l=true; [ \"$f\" = RIGHT ] && r=true\n" +
            "printf '[{\"name\":\"LEFT\",\"focused\":%s},{\"name\":\"RIGHT\",\"focused\":%s}]' \"$l\" \"$r\"\n", cancel );

        File.SetUnixFileMode( hyprctl, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute );

        var log = Path.Combine( root.FullName, "overlay.log" );
        var config = Path.Combine( root.FullName, "config.json" );
        await File.WriteAllTextAsync( config, "{\"schemaVersion\":1,\"session\":{\"save\":false}}", cancel );
        var info = new ProcessStartInfo( Environment.GetEnvironmentVariable( "DOTNET_HOST_PATH" ) ?? "dotnet" )
        {
            UseShellExecute = false,
            RedirectStandardError = true,
            RedirectStandardOutput = true
        };

        info.Environment.Clear( );
        info.Environment["PATH"] = bin.FullName + ":" + Environment.GetEnvironmentVariable( "PATH" );
        info.Environment["LANG"] = "C.UTF-8";
        info.Environment["HYPRLAND_INSTANCE_SIGNATURE"] = "test";
        info.Environment["WAYLAND_DISPLAY"] = first.SocketPath;
        foreach ( var name in new[] { "HOME", "XDG_CONFIG_HOME", "XDG_STATE_HOME", "XDG_DATA_HOME", "XDG_CACHE_HOME", "XDG_RUNTIME_DIR" } )
        {
            var directory = Directory.CreateDirectory( Path.Combine( root.FullName, name ) );
            File.SetUnixFileMode( directory.FullName, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute );
            info.Environment[name] = directory.FullName;
        }

        foreach ( var argument in new[] { typeof( LaunchOptions ).Assembly.Location, "--daemon", "--config", config, "--log-file", log, "--verbose" } )
        {
            info.ArgumentList.Add( argument );
        }

        using var child = Process.Start( info )!;
        var errors = child.StandardError.ReadToEndAsync( cancel );
        var output = child.StandardOutput.ReadToEndAsync( cancel );

        async Task WaitFor( Func<bool> ready )
        {
            var deadline = Stopwatch.StartNew( );
            while ( !ready( ) && !child.HasExited && deadline.Elapsed < TimeSpan.FromSeconds( 10 ) )
            {
                await Task.Delay( 20, cancel );
            }

            Assert.True( ready( ), File.Exists( log ) ? File.ReadAllText( log ) : "Owner did not reach the expected state" );
        }

        try
        {
            await WaitFor( ( ) => File.Exists( log ) );
            await Signal( child, "-USR1" );
            await WaitFor( ( ) => first.Requests.Contains( "wl_surface.attach buffer" ) );
            Assert.Contains( "layer output LEFT", first.Requests );

            // Hide, then move focus to the other monitor; the next show reconnects (here to the second fake).
            await Task.Delay( 400, cancel );
            await Signal( child, "-USR1" );
            await Task.Delay( 600, cancel );
            File.Delete( first.SocketPath );
            File.CreateSymbolicLink( first.SocketPath, second.SocketPath );
            await File.WriteAllTextAsync( focus, "RIGHT", cancel );
            await Signal( child, "-USR1" );
            await WaitFor( ( ) => second.Requests.Contains( "wl_surface.attach buffer" ) );

            Assert.Contains( "layer output RIGHT", second.Requests );
            Assert.DoesNotContain( "layer output LEFT", second.Requests );
            await Signal( child, "-TERM" );
            await child
                .WaitForExitAsync( cancel )
                .WaitAsync( TimeSpan.FromSeconds( 10 ), cancel );

            Assert.Equal( 0, child.ExitCode );
        }
        finally
        {
            if ( !child.HasExited )
            {
                child.Kill( entireProcessTree: true );
                await child.WaitForExitAsync( cancel );
            }

            await Task.WhenAll( errors, output );
            root.Delete( true );
        }
    }

    [Fact]
    public void ActivationTogglesAtTheDebounceBoundaryAndTheFirstSignalIsNeverLost( )
    {
        var daemon = new DaemonPolicy( TimeSpan.FromMilliseconds( 250 ), 1000 );

        Assert.Equal( DaemonAction.Show, daemon.Toggle( 0, wanted: false ) );
        Assert.Equal( DaemonAction.None, daemon.Toggle( 249, wanted: true ) );
        Assert.Equal( DaemonAction.Hide, daemon.Toggle( 250, wanted: true ) );
        Assert.Equal( DaemonAction.Show, daemon.Toggle( 500, wanted: false ) );
        Assert.Equal( DaemonAction.Show, daemon.Toggle( 750, wanted: false ) );
    }

    [Fact]
    public void ASeparateDaemonFlagControlsStartupVisibility( )
    {
        var hidden = LaunchOptions.Parse( ["--daemon"] );
        Assert.True( hidden.Daemon );
        Assert.False( hidden.Active );
        var shown = LaunchOptions.Parse( ["--daemon", "--active"] );
        Assert.True( shown.Daemon );
        Assert.True( shown.Active );
    }

    [System.Runtime.Versioning.SupportedOSPlatform( "linux" )]
    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task AFailedShowKeepsOnlyTheDaemonAliveWithoutConnectingToTheDesktop( bool daemon )
    {
        var root = Directory.CreateTempSubdirectory( "sharp-next-daemon-show-" );
        var log = Path.Combine( root.FullName, "overlay.log" );
        var info = new ProcessStartInfo( Environment.GetEnvironmentVariable( "DOTNET_HOST_PATH" ) ?? "dotnet" )
        {
            UseShellExecute = false,
            RedirectStandardError = true,
            RedirectStandardOutput = true
        };

        info.Environment.Clear( );
        info.Environment["PATH"] = Environment.GetEnvironmentVariable( "PATH" );
        info.Environment["LANG"] = "C.UTF-8";
        foreach ( var key in new[] { "HOME", "XDG_CONFIG_HOME", "XDG_STATE_HOME", "XDG_DATA_HOME", "XDG_CACHE_HOME", "XDG_RUNTIME_DIR" } )
        {
            var directory = Directory.CreateDirectory( Path.Combine( root.FullName, key ) );
            File.SetUnixFileMode( directory.FullName, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute );
            info.Environment[key] = directory.FullName;
        }

        info.Environment["WAYLAND_DISPLAY"] = "missing-owned-socket";
        foreach ( var argument in new[] { typeof( LaunchOptions ).Assembly.Location, "--active", "--log-file", log, "--verbose" } )
        {
            info.ArgumentList.Add( argument );
        }

        if ( daemon )
        {
            info.ArgumentList.Add( "--daemon" );
        }

        using var child = Process.Start( info )!;
        var errors = child.StandardError.ReadToEndAsync( TestContext.Current.CancellationToken );
        var output = child.StandardOutput.ReadToEndAsync( TestContext.Current.CancellationToken );
        try
        {
            var until = DateTime.UtcNow + TimeSpan.FromSeconds( 10 );
            while ( !child.HasExited &&
                    (!File.Exists( log ) ||
                     !File
                         .ReadAllText( log )
                         .Contains( "wl_display_connect returned null", StringComparison.Ordinal )) &&
                    DateTime.UtcNow < until )
            {
                await Task.Delay( 20, TestContext.Current.CancellationToken );
            }

            if ( daemon )
            {
                Assert.False( child.HasExited, "A failed overlay show must leave the daemon ready for another activation" );
                Assert.Contains( "wl_display_connect returned null", File.ReadAllText( log ) );
                info.ArgumentList.Remove( "--daemon" );
                using var duplicate = Process.Start( info )!;
                var duplicateErrors = duplicate.StandardError.ReadToEndAsync( TestContext.Current.CancellationToken );
                var duplicateOutput = duplicate.StandardOutput.ReadToEndAsync( TestContext.Current.CancellationToken );
                await duplicate
                    .WaitForExitAsync( TestContext.Current.CancellationToken )
                    .WaitAsync( TimeSpan.FromSeconds( 10 ), TestContext.Current.CancellationToken );

                Assert.Equal( 0, duplicate.ExitCode );
                Assert.DoesNotContain( "already running", await duplicateErrors + await duplicateOutput );
                var failedBefore = File
                    .ReadAllText( log )
                    .Split( "Overlay show failed", StringSplitOptions.None ).Length;

                await Signal( child, "-USR1" );
                var deadline = Stopwatch.StartNew( );
                while ( File
                            .ReadAllText( log )
                            .Split( "Overlay show failed", StringSplitOptions.None )
                            .Length <=
                        failedBefore &&
                        deadline.Elapsed < TimeSpan.FromSeconds( 10 ) )
                {
                    await Task.Delay( 20, TestContext.Current.CancellationToken );
                }

                Assert.True( File
                                 .ReadAllText( log )
                                 .Split( "Overlay show failed", StringSplitOptions.None )
                                 .Length >
                             failedBefore );

                using var restored = new FakeWaylandCompositor( [
                    .. FakeWaylandCompositor.OverlayGlobals( ),
                    new( 105, "wl_output", 4, new( "TEST", 320, 200, 0, 0, 320,
                        200 ) )
                ] )
                { SurfaceSize = (320, 200) };

                File.CreateSymbolicLink( Path.Combine( info.Environment["XDG_RUNTIME_DIR"]!, "missing-owned-socket" ), restored.SocketPath );
                await Task.Delay( 300, TestContext.Current.CancellationToken );
                await Signal( child, "-USR1" );
                deadline.Restart( );
                while ( !restored.Requests.Contains( "wl_surface.attach buffer" ) && !child.HasExited && deadline.Elapsed < TimeSpan.FromSeconds( 10 ) )
                {
                    await Task.Delay( 20, TestContext.Current.CancellationToken );
                }

                Assert.Contains( "wl_surface.attach buffer", restored.Requests );
                Assert.False( child.HasExited, "The second signal must show the daemon after a failed show" );
                using var terminate = Process.Start( new ProcessStartInfo( "/bin/kill" )
                {
                    ArgumentList = { "-TERM", child.Id.ToString( System.Globalization.CultureInfo.InvariantCulture ) }
                } )!;

                await terminate.WaitForExitAsync( TestContext.Current.CancellationToken );
            }

            await child
                .WaitForExitAsync( TestContext.Current.CancellationToken )
                .WaitAsync( TimeSpan.FromSeconds( 10 ), TestContext.Current.CancellationToken );

            Assert.Equal( daemon ? 0 : 1, child.ExitCode );
        }
        finally
        {
            if ( !child.HasExited )
            {
                child.Kill( entireProcessTree: true );
                await child.WaitForExitAsync( TestContext.Current.CancellationToken );
            }

            await Task.WhenAll( errors, output );
            root.Delete( true );
        }
    }

    private static async Task Signal( Process child, string name )
    {
        if ( name == "-USR1" )
        {
            var deadline = Stopwatch.StartNew( );

            bool Registered( ) => !child.HasExited &&
                                  ulong.TryParse( File
                                      .ReadAllLines( "/proc/" + child.Id + "/status" )
                                      .Single( line => line.StartsWith( "SigCgt:", StringComparison.Ordinal ) )[7..]
                                      .Trim( ), System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture,
                                  out var mask ) &&
                                  (mask & 512) != 0;

            while ( !Registered( ) && !child.HasExited && deadline.Elapsed < TimeSpan.FromSeconds( 10 ) )
            {
                await Task.Delay( 20, TestContext.Current.CancellationToken );
            }

            Assert.True( Registered( ), "The owned daemon must register SIGUSR1 before the test sends it" );
        }

        using var signal = Process.Start( new ProcessStartInfo( "/bin/kill" )
        {
            ArgumentList = { name, child.Id.ToString( System.Globalization.CultureInfo.InvariantCulture ) }
        } )!;

        await signal.WaitForExitAsync( TestContext.Current.CancellationToken );
        Assert.Equal( 0, signal.ExitCode );
    }
}
