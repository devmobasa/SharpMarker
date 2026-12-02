using System.Diagnostics;
using SharpMarker.Tooling;

namespace SharpMarker.Tooling.Tests;

[Trait( "Category", "Linux" )]
public sealed class DaemonRestartTests
{
    [Fact]
    public async Task RestartSavesTheOldDaemonAndConfirmsTheNewReleaseWithItsOriginalArguments( )
    {
        using var work = new Workspace( );
        var releases = Path.Combine( work.Root, "releases" );
        var old = work.Write( "releases/release.old/wayscriber", "" );
        var next = work.Write( "releases/release.next/wayscriber", "" );
        File.Copy( "/bin/sh", old, overwrite: true );
        File.Copy( "/bin/sh", next, overwrite: true );
        Assert.Equal( 0, (await ToolProcess.Run( "/bin/chmod", ["755", old, next], cancellation: TestContext.Current.CancellationToken )).ExitCode );
        var launcher = Path.Combine( work.Root, "wayscriber" );
        File.CreateSymbolicLink( launcher, next );
        var ready = Path.Combine( work.Root, "ready" );
        var saved = Path.Combine( work.Root, "saved" );
        var arguments = new[]
        {
            "-c", "trap 'printf saved > \"$2\"; exit 0' TERM; printf ready > \"$1\"; while :; do /bin/sleep .05; done", "wayscriber", ready, saved,
            "--daemon", "--session", ""
        };

        var start = new ProcessStartInfo( old ) { UseShellExecute = false, WorkingDirectory = work.Root };
        start.Environment.Clear( );
        start.Environment["PATH"] = SetsidOnly( work );
        foreach ( var argument in arguments )
        {
            start.ArgumentList.Add( argument );
        }

        using var child = Process.Start( start )!;
        var proc = new ProcReader( );
        var lifecycle = new DaemonLifecycle( proc );
        try
        {
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource( TestContext.Current.CancellationToken );
            deadline.CancelAfter( TimeSpan.FromSeconds( 15 ) );
            while ( !File.Exists( ready ) )
            {
                await Task.Delay( 10, deadline.Token );
            }

            using var output = new StringWriter( System.Globalization.CultureInfo.InvariantCulture );
            Assert.Equal( 0, await lifecycle.Restart( releases, launcher, output: output, cancellation: deadline.Token ) );
            Assert.Equal( "saved", File.ReadAllText( saved ) );
            Assert.Contains( "Restarted the Wayscriber daemon", output.ToString( ) );
            var replacement = Assert.Single( proc.FindDaemons( releases ) );
            Assert.Equal( Path.GetDirectoryName( next ), replacement.Release );
            Assert.Equal( arguments, replacement.Arguments );
            Assert.Equal( work.Root, replacement.Directory );
        }
        finally
        {
            foreach ( var daemon in proc.FindDaemons( releases ) )
            {
                await lifecycle.Stop( daemon.Identity, TimeSpan.FromSeconds( 2 ), TestContext.Current.CancellationToken );
            }

            if ( !child.HasExited )
            {
                child.Kill( entireProcessTree: true );
            }

            await child.WaitForExitAsync( TestContext.Current.CancellationToken );
        }
    }

    private const string StandIn = "trap 'printf saved > \"$2\"; exit 0' TERM; printf ready > \"$1\"; while :; do /bin/sleep .05; done";

    /// <summary>Two copies of /bin/sh stand in for the old and new release binaries.</summary>
    private static async Task<(string Releases, string Old, string Next)> Releases( Workspace work )
    {
        var releases = Path.Combine( work.Root, "releases" );
        var old = work.Write( "releases/release.old/wayscriber", "" );
        var next = work.Write( "releases/release.next/wayscriber", "" );
        File.Copy( "/bin/sh", old, overwrite: true );
        File.Copy( "/bin/sh", next, overwrite: true );
        Assert.Equal( 0, (await ToolProcess.Run( "/bin/chmod", ["755", old, next], cancellation: TestContext.Current.CancellationToken )).ExitCode );

        return (releases, old, next);
    }

    private static Process StartOldDaemon( Workspace work, string old, string path, string prefix = "" )
    {
        var start = new ProcessStartInfo( "/bin/sh" ) { UseShellExecute = false, WorkingDirectory = work.Root };
        start.Environment.Clear( );
        start.Environment["PATH"] = path;
        foreach ( var argument in new[]
                 {
                     "-c", prefix + "exec \"$0\" \"$@\"", old, "-c", StandIn, "wayscriber", Path.Combine( work.Root, "ready" ),
                     Path.Combine( work.Root, "saved" ), "--daemon"
                 } )
        {
            start.ArgumentList.Add( argument );
        }

        return Process.Start( start )!;
    }

    private static async Task WaitForFile( string path, CancellationToken cancellation )
    {
        while ( !File.Exists( path ) )
        {
            await Task.Delay( 10, cancellation );
        }
    }

    private static async Task Cleanup( ProcReader proc, string releases, Process child )
    {
        foreach ( var daemon in proc.FindDaemons( releases ) )
        {
            await new DaemonLifecycle( proc ).Stop( daemon.Identity, TimeSpan.FromSeconds( 2 ), TestContext.Current.CancellationToken );
        }

        if ( !child.HasExited )
        {
            child.Kill( entireProcessTree: true );
        }

        await child.WaitForExitAsync( TestContext.Current.CancellationToken );
    }

    /// <summary>A PATH with the real setsid and no session launcher, so no test reaches the owner's uwsm session.</summary>
    private static string SetsidOnly( Workspace work )
    {
        var folder = Directory.CreateDirectory( Path.Combine( work.Root, "setsid-only" ) ).FullName;

        File.CreateSymbolicLink( Path.Combine( folder, "setsid" ), Executable( "setsid" ) );

        return folder;
    }

    private static string Executable( string name )
    {
        var directory = (Environment.GetEnvironmentVariable( "PATH" ) ?? "/usr/bin:/bin")
            .Split( ':' )
            .First( folder => Path.IsPathFullyQualified( folder ) && File.Exists( Path.Combine( folder, name ) ) );

        return Path.Combine( directory, name );
    }

    [Fact]
    public async Task ASlowReplacementOutsideTheToolsCleanupSurvivesTheToolExit( )
    {
        using var work = new Workspace( );
        var (releases, old, next) = await Releases( work );

        // The replacement chain takes well over a second before it execs the daemon: a slow setsid, then a slow launcher.
        var stubs = Path.Combine( work.Root, "stubs" );
        var setsid = work.Write( "stubs/setsid", "#!/bin/sh\n/bin/sleep 1.2\nexec '" + Executable( "setsid" ) + "' \"$@\"\n" );
        var launcher = work.Write( "releases/release.next/launch", "#!/bin/sh\n/bin/sleep 1.2\nexec '" + next + "' \"$@\"\n" );
        Assert.Equal( 0, (await ToolProcess.Run( "/bin/chmod", ["755", setsid, launcher], cancellation: TestContext.Current.CancellationToken )).ExitCode );
        using var child = StartOldDaemon( work, old, stubs );
        var proc = new ProcReader( );
        try
        {
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource( TestContext.Current.CancellationToken );
            deadline.CancelAfter( TimeSpan.FromSeconds( 30 ) );
            await WaitForFile( Path.Combine( work.Root, "ready" ), deadline.Token );

            // The tool runs under a private cleanup scope that kills every group still carrying its run token after it exits.
            var result = await ToolCliTests.Run( "daemon", "restart", "--release-root", releases, "--launcher", launcher );
            Assert.True( result.ExitCode == 0, result.Output + result.Error );
            Assert.Contains( "Restarted the Wayscriber daemon", result.Output );
            await Task.Delay( 300, deadline.Token );

            var replacement = Assert.Single( proc.FindDaemons( releases ) );
            Assert.Equal( Path.GetDirectoryName( next ), replacement.Release );
            Assert.Equal( replacement.Identity.Pid, replacement.Identity.Session );
            Assert.DoesNotContain( OwnedSessions.TokenVariable, replacement.Environment.Keys );
            Assert.Equal( "saved", File.ReadAllText( Path.Combine( work.Root, "saved" ) ) );
        }
        finally
        {
            await Cleanup( proc, releases, child );
        }
    }

    [Fact]
    public async Task AMissingSetsidKeepsTheOldDaemonRunningAndIsReported( )
    {
        using var work = new Workspace( );
        var (releases, old, next) = await Releases( work );
        var launcher = Path.Combine( work.Root, "wayscriber" );
        File.CreateSymbolicLink( launcher, next );
        var empty = Directory.CreateDirectory( Path.Combine( work.Root, "empty-path" ) ).FullName;

        using var child = StartOldDaemon( work, old, empty );
        var proc = new ProcReader( );
        try
        {
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource( TestContext.Current.CancellationToken );
            deadline.CancelAfter( TimeSpan.FromSeconds( 30 ) );
            await WaitForFile( Path.Combine( work.Root, "ready" ), deadline.Token );
            var dotnet = Path.IsPathFullyQualified( ToolProcess.Dotnet ) ? ToolProcess.Dotnet : Executable( ToolProcess.Dotnet );

            var result = await ToolProcess.Run( dotnet, [
                Path.Combine( Workspace.Repository, "tools/SharpMarker.Tool/bin/Release/net11.0/smtool.dll" ),
                "daemon", "restart", "--release-root", releases, "--launcher", launcher
            ], work.Root, new Dictionary<string, string> { ["PATH"] = empty, ["HOME"] = work.Root }, TimeSpan.FromSeconds( 20 ), deadline.Token );

            Assert.Equal( 1, result.ExitCode );
            Assert.Contains( "setsid was not found", result.Output );
            Assert.False( child.HasExited );
            Assert.False( File.Exists( Path.Combine( work.Root, "saved" ) ) );
            var daemon = Assert.Single( proc.FindDaemons( releases ) );
            Assert.Equal( child.Id, daemon.Identity.Pid );
        }
        finally
        {
            await Cleanup( proc, releases, child );
        }
    }

    [Fact]
    public async Task RestartDropsAndNamesOnlyEnvironmentEntriesThatAreNotUtf8( )
    {
        using var work = new Workspace( );
        var (releases, old, next) = await Releases( work );
        var launcher = Path.Combine( work.Root, "wayscriber" );
        File.CreateSymbolicLink( launcher, next );
        using var child = StartOldDaemon( work, old, SetsidOnly( work ), "BROKEN=$(printf '\\377'); KEPT=value; export BROKEN KEPT; " );
        var proc = new ProcReader( );
        try
        {
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource( TestContext.Current.CancellationToken );
            deadline.CancelAfter( TimeSpan.FromSeconds( 30 ) );
            await WaitForFile( Path.Combine( work.Root, "ready" ), deadline.Token );
            var original = Assert.Single( proc.FindDaemons( releases ) );
            Assert.Equal( new[] { "BROKEN" }, original.UnrepresentableEnvironment );

            using var output = new StringWriter( System.Globalization.CultureInfo.InvariantCulture );
            Assert.Equal( 0, await new DaemonLifecycle( proc ).Restart( releases, launcher, output: output, cancellation: deadline.Token ) );

            Assert.Contains( "omits environment entries that are not valid UTF-8: BROKEN", output.ToString( ) );
            var replacement = Assert.Single( proc.FindDaemons( releases ) );
            Assert.Equal( "value", replacement.Environment["KEPT"] );
            Assert.DoesNotContain( "BROKEN", replacement.Environment.Keys );
            Assert.Empty( replacement.UnrepresentableEnvironment );
        }
        finally
        {
            await Cleanup( proc, releases, child );
        }
    }

    [Fact]
    public async Task NoMatchingDaemonsIsSuccessfulAndSilent( )
    {
        using var work = new Workspace( );
        var result = await ToolCliTests.Run( "daemon", "restart", "--release-root", work.Root, "--launcher", work.Root + "/absent" );
        Assert.Equal( 0, result.ExitCode );
        Assert.Empty( result.Output );
        Assert.Empty( result.Error );
    }
}
