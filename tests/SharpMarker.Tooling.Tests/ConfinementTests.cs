using SharpMarker.Tooling;

namespace SharpMarker.Tooling.Tests;

public sealed class ConfinementTests
{
    [Fact]
    [Trait( "Category", "Linux" )]
    public void OnlyPrivateProfileDirectoriesAreWritableAndSymlinksCannotEscape( )
    {
        using var space = new Workspace( );
        var environment = Confinement.Writable.ToDictionary( name => name, name => Path.Combine( space.Root, name ) );
        foreach ( var path in environment.Values )
        {
            Directory.CreateDirectory( path );
        }

        var command = Confinement.Command( ["app", "--active"], environment, space.Root );
        Assert.Equal( new[] { "bwrap", "--die-with-parent", "--unshare-net", "--ro-bind", "/", "/", "--dev", "/dev" }, command.Take( 8 ) );
        Assert.Equal( new[] { "--", "app", "--active" }, command.TakeLast( 3 ) );
        Assert.Equal( environment.Values, command
            .Select( ( value, index ) => (value, index) )
            .Where( item => item.value == "--bind" )
            .Select( item => command[item.index + 1] ) );

        environment["HOME"] = space.Root;
        Assert.Throws<ArgumentException>( ( ) => Confinement.Command( ["app"], environment, space.Root ) );
        Directory.CreateSymbolicLink( Path.Combine( space.Root, "outside" ), "/tmp" );
        environment["HOME"] = Path.Combine( space.Root, "outside", "nested" );
        Assert.Throws<ArgumentException>( ( ) => Confinement.Command( ["app"], environment, space.Root ) );
    }

    [Fact]
    [Trait( "Category", "Unix" )]
    public void OnlyARequestForTheGpuBindsItsDevices( )
    {
        using var space = new Workspace( );
        var environment = Confinement.Writable.ToDictionary( name => name, name => Path.Combine( space.Root, name ) );
        foreach ( var path in environment.Values )
        {
            Directory.CreateDirectory( path );
        }

        var plain = Confinement.Command( ["app"], environment, space.Root );
        var gpu = Confinement.Command( ["app"], environment, space.Root, gpu: true );

        Assert.DoesNotContain( "/dev/dri", plain );
        Assert.Equal( new[] { "--dev-bind", "/dev/dri", "/dev/dri" }, gpu.Skip( 8 ).Take( 3 ) );
    }

    [Fact]
    public async Task PrivateDevicesSupportNullAndSharedMemoryWithoutHostWrites( )
    {
        await RequireBubblewrap( );

        using var space = new Workspace( );
        var environment = Confinement.Writable.ToDictionary( name => name, name => Path.Combine( space.Root, name ) );
        foreach ( var path in environment.Values )
        {
            Directory.CreateDirectory( path );
        }

        var filename = "smtool-" +
                       Guid
                           .NewGuid( )
                           .ToString( "N" );

        var command = Confinement.Command( ["/bin/sh", "-c", $"cat </dev/null >/dev/null; printf shared > /dev/shm/{filename}; cat /dev/shm/{filename}"],
            environment, space.Root );

        var result = await ToolProcess.Run( command[0], command.Skip( 1 ), cancellation: TestContext.Current.CancellationToken );

        Assert.Equal( 0, result.ExitCode );
        Assert.Equal( "shared", result.Output );
        Assert.False( File.Exists( Path.Combine( "/dev/shm", filename ) ) );
    }

    [Fact]
    public async Task AConfinedChildOutlivesTheThreadThatAskedForIt( )
    {
        await RequireBubblewrap( );
        using var work = new Workspace( );
        var environment = Confinement.Writable.ToDictionary( name => name, name => Path.Combine( work.Root, name ) );
        foreach ( var path in environment.Values )
        {
            Directory.CreateDirectory( path );
        }

        var sessions = new OwnedSessions( work.Write( "registry", "" ), Guid
            .NewGuid( )
            .ToString( "N" ) );

        environment["PATH"] = "/usr/bin:/bin";
        environment[OwnedSessions.TokenVariable] = sessions.Token;
        environment[OwnedSessions.RegistryVariable] = sessions.Registry;
        var command = Confinement.Command( ["/bin/sleep", "30"], environment, work.Root );
        System.Diagnostics.Process? child = null;

        // --die-with-parent kills the sandbox when the thread that forked it exits; this thread exits at once.
        var caller = new Thread( ( ) => child = sessions.Start( command[0], command.Skip( 1 ), work.Root, environment ) );
        caller.Start( );
        caller.Join( );
        try
        {
            await Task.Delay( 500, TestContext.Current.CancellationToken );

            Assert.False( child!.HasExited, "The sandbox died with the thread that started it." );
        }
        finally
        {
            sessions.Kill( );
            child?.Dispose( );
        }
    }

    /// <summary>Hosts without bubblewrap or unprivileged namespaces cannot run the real confinement.</summary>
    private static async Task RequireBubblewrap( )
    {
        var probe = File.Exists( "/usr/bin/bwrap" ) || File.Exists( "/bin/bwrap" )
            ? await ToolProcess.Run( "bwrap", ["--unshare-net", "--ro-bind", "/", "/", "--dev", "/dev", "/bin/true"],
                cancellation: TestContext.Current.CancellationToken )
            : null;

        if ( probe is not { ExitCode: 0 } )
        {
            Assert.Skip( "Needs bubblewrap with unprivileged user and network namespaces for the real confinement probe" );
        }
    }
}
