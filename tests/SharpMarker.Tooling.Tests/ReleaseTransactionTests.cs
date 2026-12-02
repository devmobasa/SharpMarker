using SharpMarker.Tooling;

namespace SharpMarker.Tooling.Tests;

[Trait( "Category", "Linux" )]
public sealed class ReleaseTransactionTests
{
    private static Task<CommandResult> Helper( Workspace work, string script ) => ToolProcess.Run( "/bin/sh", [
        "-c", ". \"$1\"; sm_dotnet=$3; sm_tool_dll=$4; " + script, "proof",
        Path.Combine( Workspace.Repository, "tools/local-release.sh" ), work.Root, ToolProcess.Dotnet,
        Path.Combine( Workspace.Repository, "tools/SharpMarker.Tool/bin/Release/net11.0/smtool.dll" )
    ], timeout: TimeSpan.FromSeconds( 10 ), cancellation: TestContext.Current.CancellationToken );

    private static async Task<string> Release( Workspace work, string name, string version )
    {
        var binary = work.Write( "lib/wayscriber/releases/" + name + "/wayscriber", "#!/bin/sh\nprintf '%s\\n' '" + version + "'\n" );
        Assert.Equal( 0, (await ToolProcess.Run( "/bin/chmod", ["755", binary], cancellation: TestContext.Current.CancellationToken )).ExitCode );
        var folder = Path.GetDirectoryName( binary )!;
        File.WriteAllText( Path.Combine( folder, ReleaseBundle.Marker ), "" );

        return folder;
    }

    [Fact]
    public async Task AbsoluteLauncherWorksWhenBinIsASymlink( )
    {
        using var work = new Workspace( );
        Directory.CreateDirectory( Path.Combine( work.Root, "actual-bin" ) );
        Directory.CreateSymbolicLink( Path.Combine( work.Root, "bin" ), Path.Combine( work.Root, "actual-bin" ) );
        var release = await Release( work, "release.new", "next" );
        var result = await Helper( work, "sm_activate_release \"$2/bin/wayscriber\" \"$2/lib/wayscriber/releases/release.new\" next" );
        Assert.True( result.ExitCode == 0, result.Error );
        Assert.Equal( release + "/wayscriber", LinuxFiles.Resolve( work.Root + "/bin/wayscriber" ) );
        Assert.Equal( "next\n",
            (await ToolProcess.Run( work.Root + "/bin/wayscriber", ["--version"], cancellation: TestContext.Current.CancellationToken )).Output );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task FailedAndInterruptedVerificationRestoreThePreviousLauncher( bool signal )
    {
        using var work = new Workspace( );
        Directory.CreateDirectory( work.Root + "/bin" );
        var old = await Release( work, "release.old", "old" );
        var next = await Release( work, "release.new", "wrong" );
        File.CreateSymbolicLink( work.Root + "/bin/wayscriber", old + "/wayscriber" );
        if ( signal )
        {
            File.WriteAllText( next + "/wayscriber", "#!/bin/sh\nkill -TERM \"$PPID\"\nexit 0\n" );
        }

        var script = "sm_test_root=$2; trap 'sm_rollback_activation; " +
                     "sm_remove_inactive_release \"$sm_test_root/bin/wayscriber\" \"$sm_test_root/lib/wayscriber/releases/release.new\"' EXIT; " +
                     "trap 'exit 143' TERM; sm_activate_release \"$2/bin/wayscriber\" \"$2/lib/wayscriber/releases/release.new\" expected";

        var result = await Helper( work, script );
        Assert.Equal( signal ? 143 : 1, result.ExitCode );
        Assert.Equal( old + "/wayscriber", LinuxFiles.Resolve( work.Root + "/bin/wayscriber" ) );
        Assert.False( Directory.Exists( next ) );
        Assert.Empty( Directory.EnumerateFileSystemEntries( work.Root + "/bin", ".wayscriber-backup.*" ) );
    }

    [Fact]
    public async Task PruneRetainsActiveModifiedAndUnownedFolders( )
    {
        using var work = new Workspace( );
        Directory.CreateDirectory( work.Root + "/bin" );
        var old = await Release( work, "release.old", "old" );
        var current = await Release( work, "release.current", "next" );
        var unknown = await Release( work, "release.unknown", "unknown" );
        Directory.CreateDirectory( unknown + "/nested.so" );
        var modified = await Release( work, "release.modified", "modified" );
        foreach ( var folder in new[] { old, modified } )
        {
            Directory.CreateDirectory( folder + "/configurator" );
            File.WriteAllText( folder + "/configurator/wayscriber-configurator", "companion" );
            ReleaseBundle.Record( folder );
        }

        File.WriteAllText( modified + "/configurator/owner-note", "retain" );
        File.CreateSymbolicLink( work.Root + "/bin/wayscriber", current + "/wayscriber" );
        var result = await Helper( work, "sm_prune_releases \"$2/lib/wayscriber/releases\" \"$2/bin/wayscriber\"" );
        Assert.True( result.ExitCode == 0, result.Error );
        Assert.False( Directory.Exists( old ) );
        Assert.True( Directory.Exists( current ) );
        Assert.True( Directory.Exists( unknown ) );
        Assert.Equal( "retain", File.ReadAllText( modified + "/configurator/owner-note" ) );
    }
}
