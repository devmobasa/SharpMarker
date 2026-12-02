using SharpMarker.Tooling;

namespace SharpMarker.Tooling.Tests;

/// <summary>A release archive comes only from a clean tree that is tagged or named; anything else is a marked development build.</summary>
[Trait( "Category", "Linux" )]
public sealed class SourceRevisionTests
{
    [Fact]
    public async Task ACleanTaggedTreeIsAReleaseOfItsTag( )
    {
        using var folder = new Workspace( );
        var commit = await Repository( folder );
        await Git( folder, "tag", "v1.2.3" );

        var source = await SourceRevision.Read( folder.Root, "1.2.3", named: null, development: false );

        Assert.Equal( commit, source.Commit );
        Assert.Equal( "v1.2.3", source.Tag );
        Assert.False( source.Development );
        Assert.Equal( DateTimeOffset.FromUnixTimeSeconds( 1_700_000_000 ), source.CommitTime );
    }

    [Fact]
    public async Task AnUntaggedTreeMustBeNamed( )
    {
        using var folder = new Workspace( );
        var commit = await Repository( folder );

        var refused = await Assert.ThrowsAsync<InvalidOperationException>( ( ) => SourceRevision.Read( folder.Root, "1.2.3", null, false ) );
        var named = await SourceRevision.Read( folder.Root, "1.2.3", "main", development: false );

        Assert.Contains( "is not tagged v1.2.3; name the revision to package with --revision", refused.Message );
        Assert.Equal( commit, named.Commit );
        Assert.Null( named.Tag );
    }

    [Fact]
    public async Task ANameThatIsNotTheTreesCommitIsRefused( )
    {
        using var folder = new Workspace( );
        await Repository( folder );
        await Git( folder, "tag", "older" );
        folder.Write( "second.txt", "second" );
        await Git( folder, "add", "second.txt" );
        await Git( folder, "commit", "--quiet", "-m", "second" );

        var error = await Assert.ThrowsAsync<InvalidOperationException>( ( ) => SourceRevision.Read( folder.Root, "1.2.3", "older", false ) );

        Assert.Contains( "--revision older is", error.Message );
    }

    [Theory]
    [InlineData( "modified.txt" )]
    [InlineData( "untracked.txt" )]
    public async Task AModifiedTreeIsRefusedUnlessADevelopmentBuildIsAskedFor( string changed )
    {
        using var folder = new Workspace( );
        await Repository( folder );
        await Git( folder, "tag", "v1.2.3" );
        folder.Write( changed, "changed" );

        var refused = await Assert.ThrowsAsync<InvalidOperationException>( ( ) => SourceRevision.Read( folder.Root, "1.2.3", null, false ) );
        var development = await SourceRevision.Read( folder.Root, "1.2.3", named: null, development: true );

        Assert.Contains( "uncommitted change(s)", refused.Message );
        Assert.Contains( "--development", refused.Message );
        Assert.Contains( changed, refused.Message );
        Assert.True( development.Development );
    }

    [Fact]
    public async Task AnIgnoredFileDoesNotMakeTheTreeDirty( )
    {
        using var folder = new Workspace( );
        folder.Write( ".gitignore", "artifacts/\n" );
        await Repository( folder );
        await Git( folder, "tag", "v1.2.3" );
        folder.Write( "artifacts/dist/archive.tar.gz", "output" );

        Assert.Empty( await SourceRevision.Changes( folder.Root ) );
    }

    /// <summary>A repository on <c>main</c> with one commit at a fixed time, whose id it returns.</summary>
    private static async Task<string> Repository( Workspace folder )
    {
        folder.Write( "modified.txt", "first" );
        await Git( folder, "init", "--quiet", "--initial-branch=main" );
        await Git( folder, "add", "--all" );
        await Git( folder, "commit", "--quiet", "-m", "first" );

        return (await Git( folder, "rev-parse", "HEAD" )).Trim( );
    }

    private static async Task<string> Git( Workspace folder, params string[] arguments )
    {
        var environment = new Dictionary<string, string>( StringComparer.Ordinal )
        {
            ["PATH"] = Environment.GetEnvironmentVariable( "PATH" ) ?? "/usr/bin:/bin",
            ["HOME"] = folder.Root,
            ["GIT_CONFIG_NOSYSTEM"] = "1",
            ["GIT_AUTHOR_NAME"] = "Release Test",
            ["GIT_AUTHOR_EMAIL"] = "release@example.invalid",
            ["GIT_AUTHOR_DATE"] = "@1700000000 +0000",
            ["GIT_COMMITTER_NAME"] = "Release Test",
            ["GIT_COMMITTER_EMAIL"] = "release@example.invalid",
            ["GIT_COMMITTER_DATE"] = "@1700000000 +0000"
        };

        var result = await ToolProcess.Run( "git", ["-c", "commit.gpgsign=false", "-c", "tag.gpgsign=false", .. arguments], folder.Root, environment,
            cancellation: TestContext.Current.CancellationToken );

        Assert.True( result.ExitCode == 0, result.Error );

        return result.Output;
    }
}
