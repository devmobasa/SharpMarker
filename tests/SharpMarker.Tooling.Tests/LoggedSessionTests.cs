using SharpMarker.Tooling;

namespace SharpMarker.Tooling.Tests;

[Trait( "Category", "Linux" )]
public sealed class LoggedSessionTests
{
    [Fact]
    public async Task PlannedTimingDestinationNeverFallsBackToDiskBasedOnFileVisibility( )
    {
        using var root = new TemporaryDirectory( );
        using var processes = new HarnessProcesses( root.Root, root.Root );
        var child = processes.Spawn( ["/bin/sleep", "30"], "client", new Dictionary<string, string> { ["PATH"] = "/usr/bin:/bin" }, wire: true );

        // The child execs setsid, sh and sleep in turn; /proc can show an empty environment while an exec is in progress.
        var proc = new ProcReader( );
        string? path = null;
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource( TestContext.Current.CancellationToken );
        deadline.CancelAfter( TimeSpan.FromSeconds( 5 ) );
        while ( !proc
                   .Environment( child.Id )
                   .TryGetValue( "SMTOOL_STDERR", out path ) )
        {
            await Task.Delay( 10, deadline.Token );
        }

        Assert.StartsWith( "/dev/shm/", path );
        File.Delete( path );
        Assert.Equal( path, processes.TracePath( "client", wire: true ) );
    }

    [Fact]
    public async Task CombinedLogUsesOneDescriptorAndDoesNotOverwriteEarlierOutput( )
    {
        using var root = new TemporaryDirectory( );
        var sessions = new OwnedSessions( Path.Combine( root.Root, "registry" ), Guid
            .NewGuid( )
            .ToString( "N" ) );

        var log = Path.Combine( root.Root, "combined.trace" );
        using var child = sessions.StartLogged( "/bin/sh", ["-c", "printf first; printf second >&2; printf third"], root.Root,
            new Dictionary<string, string> { ["PATH"] = "/usr/bin:/bin" }, log, log );

        await child
            .WaitForExitAsync( TestContext.Current.CancellationToken )
            .WaitAsync( TimeSpan.FromSeconds( 5 ), TestContext.Current.CancellationToken );

        Assert.Equal( "firstsecondthird", File.ReadAllText( log ) );
    }

    [Fact]
    public async Task LogsDirectlyAndPreservesArgumentsWithoutShellExpansion( )
    {
        using var root = new TemporaryDirectory( );
        var sessions = new OwnedSessions( Path.Combine( root.Root, "registry" ), Guid
            .NewGuid( )
            .ToString( "N" ) );

        var output = Path.Combine( root.Root, "with space.trace" );
        var error = Path.Combine( root.Root, "error.trace" );
        using var child = sessions.StartLogged( "/bin/sh", ["-c", "printf '%s\\n' \"$1\" \"$2\"; printf error >&2", "test", "", "$(touch forbidden)"],
            root.Root, new Dictionary<string, string> { ["PATH"] = "/usr/bin:/bin" }, output, error );

        await child
            .WaitForExitAsync( TestContext.Current.CancellationToken )
            .WaitAsync( TimeSpan.FromSeconds( 5 ), TestContext.Current.CancellationToken );

        Assert.Equal( 0, child.ExitCode );
        Assert.Equal( "\n$(touch forbidden)\n", File.ReadAllText( output ) );
        Assert.Equal( "error", File.ReadAllText( error ) );
        Assert.False( File.Exists( Path.Combine( root.Root, "forbidden" ) ) );
    }

    [Fact]
    public async Task ClosingInputAllowsTheHelperToReleaseBeforePrivateCleanup( )
    {
        using var root = new TemporaryDirectory( );
        var sessions = new OwnedSessions( Path.Combine( root.Root, "registry" ), Guid
            .NewGuid( )
            .ToString( "N" ) );

        var log = Path.Combine( root.Root, "helper.trace" );
        using var child = sessions.StartLogged( "/bin/sh", ["-c", "cat; printf released"], root.Root,
            new Dictionary<string, string> { ["PATH"] = "/usr/bin:/bin" }, log, log, input: true );

        await child.StandardInput.WriteLineAsync( "mods none" );
        child.StandardInput.Close( );
        await child
            .WaitForExitAsync( TestContext.Current.CancellationToken )
            .WaitAsync( TimeSpan.FromSeconds( 5 ), TestContext.Current.CancellationToken );

        Assert.Equal( "mods none\nreleased", File.ReadAllText( log ) );
        Assert.Empty( OwnedSessions.EligibleGroups( sessions.Registry, sessions.Token ) );
    }
}
