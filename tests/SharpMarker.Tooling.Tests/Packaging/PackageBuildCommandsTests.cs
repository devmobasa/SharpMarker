using SharpMarker.Tooling;

namespace SharpMarker.Tooling.Tests;

/// <summary><c>smtool package archive</c> refuses what it cannot release before it starts the long Native AOT publishes.</summary>
public sealed class PackageBuildCommandsTests
{
    private const string Properties = "<Project><PropertyGroup><SharpMarkerProductVersion>1.2.3</SharpMarkerProductVersion></PropertyGroup></Project>";

    [Fact]
    public async Task AVersionTheBinariesWouldNotReportIsRefused( )
    {
        using var folder = new Workspace( );
        var identity = PackagingFixtures.WriteIdentity( folder, PackagingFixtures.Wayscriber );

        var error = await Assert.ThrowsAsync<ArgumentException>( ( ) => PackagingTools.Package( ToolOperation.Archive, "--identity", identity,
            "--version", "9.9.9", "--output", Path.Combine( folder.Root, "dist" ), "--root", Workspace.Repository ) );

        Assert.Contains( "--version 9.9.9 differs from the release version 0.1.0", error.Message );
    }

    [Fact]
    [Trait( "Category", "Linux" )]
    public async Task AModifiedTreeIsRefusedWithoutADevelopmentBuild( )
    {
        using var folder = new Workspace( );
        var identity = PackagingFixtures.WriteIdentity( folder, PackagingFixtures.Default );
        var source = Path.Combine( folder.Root, "source" );
        folder.Write( "source/Directory.Build.props", Properties );
        await Git( source, "init", "--quiet" );
        await Git( source, "add", "--all" );
        await Git( source, "-c", "user.name=Release Test", "-c", "user.email=release@example.invalid", "-c", "commit.gpgsign=false", "commit", "--quiet",
            "-m", "first" );

        folder.Write( "source/untracked.txt", "a change" );

        var error = await Assert.ThrowsAsync<InvalidOperationException>( ( ) => PackagingTools.Package( ToolOperation.Archive, "--identity", identity,
            "--output", Path.Combine( folder.Root, "dist" ), "--root", source ) );

        Assert.Contains( "uncommitted change(s)", error.Message );
        Assert.False( Directory.Exists( Path.Combine( folder.Root, "dist", ".wayscriber-v1.2.3-linux-x86_64.work" ) ) );
    }

    private static async Task Git( string directory, params string[] arguments )
    {
        var result = await ToolProcess.Run( "git", arguments, directory, cancellation: TestContext.Current.CancellationToken );

        Assert.True( result.ExitCode == 0, result.Error );
    }
}
