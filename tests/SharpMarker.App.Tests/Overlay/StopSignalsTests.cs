using System.Diagnostics;
using System.Globalization;
using System.Runtime.Versioning;
using SharpMarker.App;
using SharpMarker.Services.Persistence;
using SharpMarker.TestSupport;

namespace SharpMarker.App.Tests;

/// <summary>The signals that end the application: each runs the ordinary shutdown, so the page made just before it is saved.</summary>
[SupportedOSPlatform( "linux" )]
public sealed class StopSignalsTests
{
    private const uint OutputGlobal = 105;

    private static readonly string Host = Environment.GetEnvironmentVariable( "DOTNET_HOST_PATH" ) ?? "dotnet";

    private static readonly TimeSpan StepTimeout = TimeSpan.FromSeconds( 15 );

    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds( 20 );

    /// <summary>A terminal that closes hangs up the programs it started; that must not lose what was drawn since the last autosave.</summary>
    [Theory]
    [InlineData( "-HUP" )]
    [InlineData( "-TERM" )]
    [InlineData( "-INT" )]
    public async Task AStopSignalSavesTheSessionBeforeTheProcessEnds( string signal )
    {
        using var server = new FakeWaylandCompositor( [
            .. FakeWaylandCompositor.OverlayGlobals( ),
            new( OutputGlobal, "wl_output", 4, new( "TEST", 320, 200, 0, 0, 320, 200 ) )
        ] )
        { SurfaceSize = (320, 200) };

        var root = Directory.CreateTempSubdirectory( "sm-stop-signal-" );
        var session = Path.Combine( root.FullName, "drawing.smsession" );
        var log = Path.Combine( root.FullName, "overlay.log" );
        var config = await WriteConfig( root, session );
        var info = Isolated( root, ["--daemon", "--config", config, "--log-file", log] );
        info.Environment["WAYLAND_DISPLAY"] = server.SocketPath;
        try
        {
            using var child = Process.Start( info )!;
            var diagnostics = Drain( child );
            try
            {
                await WaitForLog( child, log, "Allocator tuning:" );
                await Client( info, ["--do", "new_scene", "--wait"], log );

                await Send( child, signal );
                await child
                    .WaitForExitAsync( TestContext.Current.CancellationToken )
                    .WaitAsync( StepTimeout, TestContext.Current.CancellationToken );

                Assert.Equal( 0, child.ExitCode );
            }
            finally
            {
                await Stop( child );
                await diagnostics;
            }

            using var store = new SessionStore( session );
            using var saved = store.Load( ).Value;

            Assert.NotNull( saved );
            Assert.Equal( 2, saved.Session.Document.Scenes.Length );
        }
        finally
        {
            root.Delete( true );
        }
    }

    /// <summary>An autosave wait far longer than the test, so only the shutdown can have saved the page.</summary>
    internal static async Task<string> WriteConfig( DirectoryInfo root, string session )
    {
        var settings = $$$"""
            {"schemaVersion":1,"overlay":{"preferredOutput":"TEST"},"daemon":{"tray":false},
             "session":{"save":true,"path":"{{{session}}}","autosaveIdleMs":600000,"autosaveSeconds":600}}
            """;

        var path = Path.Combine( root.FullName, "config.json" );
        await File.WriteAllTextAsync( path, settings, TestContext.Current.CancellationToken );

        return path;
    }

    /// <summary>A shell starts its background jobs with SIGINT ignored, and a child inherits that, so env restores the default first.</summary>
    internal static ProcessStartInfo Isolated( DirectoryInfo root, string[] arguments )
    {
        var info = new ProcessStartInfo( "env" )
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

        info.ArgumentList.Add( "--default-signal=INT" );
        info.ArgumentList.Add( Host );
        info.ArgumentList.Add( typeof( LaunchOptions ).Assembly.Location );
        foreach ( var argument in arguments )
        {
            info.ArgumentList.Add( argument );
        }

        return info;
    }

    internal static async Task Client( ProcessStartInfo daemon, string[] arguments, string log )
    {
        var info = new ProcessStartInfo( Host ) { UseShellExecute = false, RedirectStandardError = true, RedirectStandardOutput = true };
        info.Environment.Clear( );
        foreach ( var entry in daemon.Environment )
        {
            info.Environment[entry.Key] = entry.Value;
        }

        info.Environment.Remove( "WAYLAND_DISPLAY" ); // Control clients must not connect to a compositor.
        info.ArgumentList.Add( typeof( LaunchOptions ).Assembly.Location );
        foreach ( var argument in arguments )
        {
            info.ArgumentList.Add( argument );
        }

        using var client = Process.Start( info )!;
        await DaemonControlClient.WaitAsync( client, ( ) => File.ReadAllText( log ), TestContext.Current.CancellationToken );
    }

    internal static async Task WaitForLog( Process child, string log, string text )
    {
        var waited = Stopwatch.StartNew( );
        while ( !Logged( log, text ) && !child.HasExited && waited.Elapsed < StepTimeout )
        {
            await Task.Delay( PollInterval, TestContext.Current.CancellationToken );
        }

        Assert.True( Logged( log, text ), File.Exists( log ) ? File.ReadAllText( log ) : "The daemon wrote no log." );
    }

    private static bool Logged( string log, string text ) => File.Exists( log ) && File
        .ReadAllText( log )
        .Contains( text, StringComparison.Ordinal );

    internal static async Task Send( Process child, string signal )
    {
        var id = child.Id.ToString( CultureInfo.InvariantCulture );
        using var kill = Process.Start( new ProcessStartInfo( "/bin/kill" ) { ArgumentList = { signal, id } } )!;
        await kill.WaitForExitAsync( TestContext.Current.CancellationToken );

        Assert.Equal( 0, kill.ExitCode );
    }

    internal static Task Drain( Process child ) =>
        Task.WhenAll( child.StandardError.ReadToEndAsync( CancellationToken.None ), child.StandardOutput.ReadToEndAsync( CancellationToken.None ) );

    internal static async Task Stop( Process child )
    {
        if ( !child.HasExited )
        {
            child.Kill( entireProcessTree: true );
        }

        await child.WaitForExitAsync( CancellationToken.None );
    }
}
