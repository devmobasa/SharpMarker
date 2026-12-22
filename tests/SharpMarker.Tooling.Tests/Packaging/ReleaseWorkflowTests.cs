namespace SharpMarker.Tooling.Tests;

/// <summary>
/// The release workflow runs only when the owner starts it by hand, and it only ever makes a draft. Its draft is built before the tag
/// exists, from every platform's files, after the pull request checks and the clean-install test pass on the same commit. Its channels
/// stage runs on the tag only after the release is published.
/// </summary>
public sealed class ReleaseWorkflowTests
{
    private const string Workflow = ".github/workflows/release.yml";

    [Fact]
    public void OnlyRunWorkflowStartsTheRelease( )
    {
        var triggers = Triggers( File.ReadAllLines( Path.Combine( Workspace.Repository, Workflow ) ) );

        Assert.Equal( ["workflow_dispatch:"], triggers );
    }

    [Fact]
    public void TheReleaseItCreatesIsADraft( )
    {
        var text = File.ReadAllText( Path.Combine( Workspace.Repository, Workflow ) );

        Assert.Contains( "gh release create \"$TAG\" dist/* --draft --target \"$GITHUB_SHA\"", text );
        Assert.DoesNotContain( "--draft=false", text );
        Assert.DoesNotContain( "push:", text );
    }

    [Fact]
    public void TheDraftIsBuiltBeforeItsTagFromTheCommitItPackages( )
    {
        var text = File.ReadAllText( Path.Combine( Workspace.Repository, Workflow ) );

        Assert.Contains( "git ls-remote --exit-code --tags origin \"refs/tags/$TAG\"", text );
        Assert.Contains( "package archive --identity \"$IDENTITY\" --version \"$VERSION\" --revision \"$GITHUB_SHA\"", text );
        Assert.Contains( "package identity --identity \"$IDENTITY\" --tag \"$TAG\" --repository \"$REPOSITORY\"", text );
    }

    [Fact]
    public void OneDraftCarriesEveryPlatformsFilesAndTheirSums( )
    {
        var text = File.ReadAllText( Path.Combine( Workspace.Repository, Workflow ) );

        Assert.Contains( "    needs: [plan, validate, linux, windows, macos]\n", text );
        Assert.All( ["linux-files", "windows-files", "macos-files"], name => Assert.Contains( $"          name: {name}\n", text ) );
        Assert.Contains( "          pattern: '*-files'\n", text );
        Assert.Contains( "package sums --identity \"$IDENTITY\" --version \"$VERSION\" --input dist", text );
        Assert.Contains( "    runs-on: windows-2025\n", text );
        Assert.Contains( "    runs-on: macos-26\n", text );
    }

    [Fact]
    public void TheDraftRunsTheChecksOfAPullRequestOnItsOwnCommit( )
    {
        var text = File.ReadAllText( Path.Combine( Workspace.Repository, Workflow ) );
        var checks = Triggers( File.ReadAllLines( Path.Combine( Workspace.Repository, ".github/workflows/validate.yml" ) ) );

        Assert.Contains( "    needs: plan\n    uses: ./.github/workflows/validate.yml\n", text );
        Assert.Contains( "workflow_call:", checks );
        Assert.Contains( "pull_request:", checks );
    }

    [Fact]
    public void ThePackagesInstallOnCleanSystemsBeforeTheyLeaveTheLinuxJob( )
    {
        var text = File.ReadAllText( Path.Combine( Workspace.Repository, Workflow ) );

        var sums = text.IndexOf( "sha256sum --check --strict checksums.txt", StringComparison.Ordinal );
        var install = text.IndexOf( "package install-test --identity \"$IDENTITY\" --version \"$VERSION\" --input", StringComparison.Ordinal );
        var upload = text.IndexOf( "          name: linux-files\n", StringComparison.Ordinal );

        Assert.True( sums >= 0 && sums < install, "The install test must run on checked files." );
        Assert.True( install < upload, "The install test must pass before the Linux files are uploaded." );
    }

    [Fact]
    public void SigningAndTheTapRunOnlyWhenTheirSecretsExist( )
    {
        var text = File.ReadAllText( Path.Combine( Workspace.Repository, Workflow ) );

        Assert.Contains( "        if: env.SIGNING == 'true'\n        uses: azure/artifact-signing-action@", text );
        Assert.Contains( "        if: env.NOTARIZE == 'true'\n", text );
        Assert.Contains( "        if: env.TAP_TOKEN == 'true'\n", text );
        Assert.Contains( "--sign \"$SIGNING_IDENTITY\" --keychain \"$KEYCHAIN\"", text );
    }

    [Fact]
    public void TheChannelsRunOnThePublishedTagAndCheckItsRecipes( )
    {
        var text = File.ReadAllText( Path.Combine( Workspace.Repository, Workflow ) );

        Assert.Contains( "    if: inputs.stage == 'channels'\n", text );
        Assert.Contains( "          ref: refs/tags/${{ inputs.tag }}\n", text );
        Assert.Contains( "isDraft --jq .isDraft)\" != false", text );
        Assert.Contains( "diff -u packaging/nixpkgs/package.nix \"$check/package.nix\"", text );
        Assert.Contains( "diff -u \"$CASK\" \"$check/cask.rb\"", text );
    }

    [Fact]
    public void EverySecretTheWorkflowReadsIsDocumentedForTheOwner( )
    {
        var workflow = File.ReadAllText( Path.Combine( Workspace.Repository, Workflow ) );
        var document = File.ReadAllText( Path.Combine( Workspace.Repository, "docs/release.md" ) );

        var secrets = System.Text.RegularExpressions.Regex
            .Matches( workflow, "secrets\\.([A-Z0-9_]+)" )
            .Select( match => match.Groups[1].Value )
            .Distinct( StringComparer.Ordinal )
            .ToArray( );

        Assert.Equal( 13, secrets.Length );
        Assert.All( secrets, secret => Assert.Contains( $"| `{secret}` |", document ) );
    }

    /// <summary>The events directly under <c>on:</c>, one level of indentation in.</summary>
    private static string[] Triggers( string[] lines )
    {
        var start = Array.IndexOf( lines, "on:" );
        Assert.True( start >= 0, Workflow + " has no on: block." );

        return lines
            .Skip( start + 1 )
            .TakeWhile( line => line.Length == 0 || line.StartsWith( ' ' ) )
            .Where( line => line.StartsWith( "  ", StringComparison.Ordinal ) && !line.StartsWith( "   ", StringComparison.Ordinal ) )
            .Select( line => line.Trim( ) )
            .Where( line => !line.StartsWith( '#' ) )
            .ToArray( );
    }
}
