using SharpMarker.Tooling;

namespace SharpMarker.Tooling.Tests;

[Trait( "Category", "Linux" )]
public sealed class ServiceRestartTests
{
    private const int PreviousPid = 2147483000;

    [Theory]
    [InlineData( false, false, false )]
    [InlineData( true, false, false )]
    [InlineData( false, true, false )]
    [InlineData( false, false, true )]
    public async Task ServiceOwnedDaemonsUseTheirManagerAndNeverFallBackToDetachedLaunch( bool stopOnly, bool fail, bool missing )
    {
        using var work = new Workspace( );
        var (systemctl, next, proc) = await Setup( work );
        if ( fail )
        {
            File.WriteAllText( systemctl + ".fail", "fail" );
        }

        if ( missing )
        {
            File.Delete( systemctl );
        }

        using var output = new StringWriter( System.Globalization.CultureInfo.InvariantCulture );
        var result = await new DaemonLifecycle( proc ).Restart( Path.Combine( work.Root, "releases" ), next, stopOnly, output,
            TestContext.Current.CancellationToken );

        Assert.Equal( fail || missing ? 1 : 0, result );
        Assert.False( File.Exists( Path.Combine( work.Root, "detached" ) ) );
        if ( missing )
        {
            Assert.Contains( "systemctl was not found", output.ToString( ) );
            Assert.False( File.Exists( systemctl + ".calls" ) );

            return;
        }

        Assert.Equal( new[] { "--user " + (stopOnly ? "stop" : "restart") + " wayscriber.service" }, File.ReadAllLines( systemctl + ".calls" ) );
        Assert.Contains( fail ? "private-manager-failure" : "wayscriber.service", output.ToString( ) );
        Assert.Equal( !stopOnly && !fail, proc
            .FindDaemons( Path.Combine( work.Root, "releases" ) )
            .Any( daemon => daemon.Release == Path.GetDirectoryName( next ) ) );
    }

    [Theory]
    [InlineData( "missing" )]
    [InlineData( "old" )]
    [InlineData( "zombie" )]
    public async Task AServiceRestartMustProduceARunningDaemonOnTheNewRelease( string replacement )
    {
        using var work = new Workspace( );
        var (systemctl, next, proc) = await Setup( work, replacement );
        using var output = new StringWriter( System.Globalization.CultureInfo.InvariantCulture );
        var result = await new DaemonLifecycle( proc ).Restart( Path.Combine( work.Root, "releases" ), next, output: output,
            cancellation: TestContext.Current.CancellationToken );

        Assert.Equal( 1, result );
        Assert.Contains( "did not report running", output.ToString( ) );
        Assert.Equal( new[] { "--user restart wayscriber.service" }, File.ReadAllLines( systemctl + ".calls" ) );
        Assert.False( File.Exists( Path.Combine( work.Root, "detached" ) ) );
    }

    [Theory]
    [InlineData( "missing" )]
    [InlineData( "empty" )]
    [InlineData( "malformed" )]
    [InlineData( "directory" )]
    [InlineData( "zombie" )]
    public async Task UncertainOrExitedCandidatesNeverStartADetachedReplacement( string metadata )
    {
        using var work = new Workspace( );
        var (systemctl, next, proc) = await Setup( work, "missing" );
        Assert.Single( proc.FindDaemons( Path.Combine( work.Root, "releases" ) ) );
        var cgroup = proc.Entry( PreviousPid, "cgroup" );
        File.Delete( cgroup );
        if ( metadata == "zombie" )
        {
            File.WriteAllText( cgroup, "0::/\n" );
            var stat = proc.Entry( PreviousPid, "stat" );
            File.WriteAllText( stat, File
                .ReadAllText( stat )
                .Replace( ") S ", ") Z ", StringComparison.Ordinal ) );
        }
        else if ( metadata == "directory" )
        {
            Directory.CreateDirectory( cgroup );
        }
        else if ( metadata != "missing" )
        {
            File.WriteAllText( cgroup, metadata == "empty" ? "" : "unavailable metadata\n" );
        }

        using var output = new StringWriter( System.Globalization.CultureInfo.InvariantCulture );
        Assert.Equal( metadata == "zombie" ? 0 : 1,
            await new DaemonLifecycle( proc ).Restart( Path.Combine( work.Root, "releases" ), next, output: output,
                cancellation: TestContext.Current.CancellationToken ) );

        Assert.False( File.Exists( Path.Combine( work.Root, "detached" ) ) );
        Assert.Contains( metadata == "zombie" ? "exited" : "cgroup metadata", output.ToString( ) );
        Assert.False( File.Exists( systemctl + ".calls" ) );
    }

    private static async Task<(string Systemctl, string Next, ProcReader Proc)> Setup( Workspace work, string replacement = "running" )
    {
        var systemctl = work.Write( "bin/systemctl", """
                                                     #!/bin/sh
                                                     printf '%s\n' "$*" >> "$0.calls"
                                                     if [ -f "$0.fail" ]; then echo private-manager-failure >&2; exit 1; fi
                                                     if [ "$2" = restart ] && [ -d "$REPLACEMENT_SOURCE" ]; then /bin/mv -- "$REPLACEMENT_SOURCE" "$REPLACEMENT_TARGET"; fi
                                                     """ );

        var old = work.Write( "releases/release.old/wayscriber", "" );
        var next = work.Write( "releases/release.next/wayscriber", "#!/bin/sh\nprintf detached > \"$DETACHED_MARKER\"\n" );
        Assert.Equal( 0, (await ToolProcess.Run( "/bin/chmod", ["755", systemctl, next], cancellation: TestContext.Current.CancellationToken )).ExitCode );
        var environment = "PATH=" +
                          Path.GetDirectoryName( systemctl ) +
                          "\0XDG_RUNTIME_DIR=" +
                          work.Root +
                          "\0DETACHED_MARKER=" +
                          Path.Combine( work.Root, "detached" ) +
                          "\0REPLACEMENT_SOURCE=" +
                          Path.Combine( work.Root, "proc/pending" ) +
                          "\0REPLACEMENT_TARGET=" +
                          Path.Combine( work.Root, "proc/2147483001" ) +
                          "\0";

        Daemon( work, "proc/2147483000", PreviousPid, old, environment );
        if ( replacement != "missing" )
        {
            Daemon( work, "proc/pending", PreviousPid + 1, replacement == "old" ? old : next, environment, replacement == "zombie" ? 'Z' : 'S' );
        }

        return (systemctl, next, new ProcReader( Path.Combine( work.Root, "proc" ) ));
    }

    private static void Daemon( Workspace work, string folder, int pid, string binary, string environment, char state = 'S' )
    {
        work.Write( folder + "/stat", $"{pid} (private daemon) {state} 1 {pid} {pid} " + string.Join( ' ', Enumerable.Repeat( "0", 15 ) ) + " 1234 0\n" );
        work.Write( folder + "/cmdline", binary + "\0--daemon\0" );
        work.Write( folder + "/environ", environment );
        work.Write( folder + "/cgroup", "0::/user.slice/user-999.slice/user@999.service/app.slice/wayscriber.service\n" );
        File.CreateSymbolicLink( Path.Combine( work.Root, folder, "exe" ), binary );
        Directory.CreateSymbolicLink( Path.Combine( work.Root, folder, "cwd" ), work.Root );
    }
}
