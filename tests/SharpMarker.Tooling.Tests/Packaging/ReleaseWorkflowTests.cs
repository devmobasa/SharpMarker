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
    public void RepositoryAndAurPublishingAreGuardedByRepositoryAndSecrets( )
    {
        var text = File.ReadAllText( Path.Combine( Workspace.Repository, Workflow ) );
        var channelsIndex = text.IndexOf( "\n  channels:\n", StringComparison.Ordinal );
        Assert.True( channelsIndex >= 0, Workflow + " has no channels job." );

        var channelsJob = text[channelsIndex..];
        const string repoGuard = "        if: env.PUBLISH_REPOSITORY == 'true' && env.REPO_SECRETS == 'true'\n";
        const string aurGuard = "        if: env.PUBLISH_REPOSITORY == 'true' && env.AUR_SECRETS == 'true'\n";
        const string repoSkipGuard = "        if: env.PUBLISH_REPOSITORY != 'true' || env.REPO_SECRETS != 'true'\n";
        const string aurSkipGuard = "        if: env.PUBLISH_REPOSITORY != 'true' || env.AUR_SECRETS != 'true'\n";

        Assert.Contains( "      PUBLISH_REPOSITORY: ${{ github.repository == 'devmobasa/wayscriber' }}\n", channelsJob );
        Assert.Contains(
            "      REPO_SECRETS: >-\n" +
            "        ${{ secrets.PACKAGE_REPO_GPG_PRIVATE_KEY_B64 != '' && secrets.PACKAGE_REPO_REMOTE_HOST != '' &&\n" +
            "        secrets.PACKAGE_REPO_REMOTE_PATH != '' && secrets.PACKAGE_REPO_REMOTE_USER != '' && secrets.PACKAGE_REPO_SSH_KEY != '' }}\n",
            channelsJob );
        Assert.Contains(
            "      AUR_SECRETS: >-\n" +
            "        ${{ secrets.AUR_SSH_PRIVATE_KEY != '' && secrets.AUR_SSH_KNOWN_HOSTS != '' &&\n" +
            "        secrets.AUR_GIT_USERNAME != '' && secrets.AUR_GIT_EMAIL != '' }}\n",
            channelsJob );
        Assert.Contains( "          PACKAGE_REPO_SSH_KNOWN_HOSTS: ${{ secrets.PACKAGE_REPO_SSH_KNOWN_HOSTS }}\n", channelsJob );
        Assert.Contains( "      - name: Install APT and RPM repository tools\n" + repoGuard, channelsJob );
        Assert.Contains( "      - name: Build APT and RPM repositories\n" + repoGuard, channelsJob );
        Assert.Contains( "      - name: Upload package repositories\n" + repoGuard, channelsJob );
        Assert.Contains( "      - name: Deploy APT and RPM repositories\n" + repoGuard, channelsJob );
        Assert.Contains( "      - name: Put the package into AUR\n" + aurGuard, channelsJob );
        Assert.Contains( "      - name: Without APT and RPM repository publishing\n" + repoSkipGuard, channelsJob );
        Assert.Contains( "      - name: Without AUR publishing\n" + aurSkipGuard, channelsJob );
        Assert.Contains( "::notice::Skipping APT and RPM repository publishing because this repository is not devmobasa/wayscriber.", channelsJob );
        Assert.Contains( "::notice::Skipping APT and RPM repository publishing because one or more required PACKAGE_REPO_* secrets are not set.", channelsJob );
        Assert.Contains( "::notice::Skipping AUR publishing because this repository is not devmobasa/wayscriber.", channelsJob );
        Assert.Contains( "::notice::Skipping AUR publishing because one or more required AUR_* secrets are not set.", channelsJob );
    }

    [Fact]
    public void ChannelsPublishesRepositoriesAndAurAndDraftNeverDoes( )
    {
        var text = File.ReadAllText( Path.Combine( Workspace.Repository, Workflow ) );
        var planIndex = text.IndexOf( "\n  plan:\n", StringComparison.Ordinal );
        var channelsIndex = text.IndexOf( "\n  channels:\n", StringComparison.Ordinal );
        Assert.True( planIndex >= 0 && planIndex < channelsIndex, Workflow + " must place plan before channels." );

        var draftJobs = text[planIndex..channelsIndex];
        var channelsJob = text[channelsIndex..];

        Assert.Contains( "sudo apt-get update && sudo apt-get install -y apt-utils createrepo-c rpm gnupg rsync openssh-client", channelsJob );
        Assert.Contains( "gh release download \"$TAG\" --pattern '*.deb' --pattern '*.rpm' --dir \"$RUNNER_TEMP/published\" --clobber", channelsJob );
        Assert.Contains( "dotnet \"$SMTOOL\" package repos --identity \"$IDENTITY\" --version \"$VERSION\"", channelsJob );
        Assert.Contains( "          name: package-repos\n", channelsJob );
        Assert.Contains( "dotnet \"$SMTOOL\" package deploy-repos --input \"$RUNNER_TEMP/repo-out\"", channelsJob );
        Assert.Contains(
            "dotnet \"$SMTOOL\" package aur-push --identity \"$IDENTITY\" --input \"packaging/aur/$PACKAGE-bin\" --version \"$VERSION\"",
            channelsJob );
        Assert.DoesNotContain( "package repos", draftJobs );
        Assert.DoesNotContain( "package deploy-repos", draftJobs );
        Assert.DoesNotContain( "package aur-push", draftJobs );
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

        Assert.Equal( 26, secrets.Length );
        Assert.All( secrets, secret => Assert.Contains( $"| `{secret}` |", document ) );
    }

    [Fact]
    public void TheWindowsJobBuildsSignsVerifiesAndChecksumsTheSetupInstaller( )
    {
        var text = File.ReadAllText( Path.Combine( Workspace.Repository, Workflow ) );
        var seal = text.IndexOf( "- name: Seal the bundle\n", StringComparison.Ordinal );
        var build = text.IndexOf( "- name: Build the Windows setup installer\n", StringComparison.Ordinal );
        var sign = text.IndexOf( "- name: Sign the Windows setup installer\n", StringComparison.Ordinal );
        var verify = text.IndexOf( "- name: Verify the Windows setup installer signature and write its checksum\n", StringComparison.Ordinal );
        var upload = text.IndexOf( "          name: windows-files\n", StringComparison.Ordinal );
        var verifyBlock = text[verify..upload];
        var bundleCheck = verifyBlock.IndexOf( "if ($env:BUNDLE_SIGNED -ne 'true')", StringComparison.Ordinal );
        var signedOutput = verifyBlock.IndexOf( "'signed=true' >> $env:GITHUB_OUTPUT", StringComparison.Ordinal );

        Assert.Contains( "      windows-installer: ${{ steps.identity.outputs.windowsInstaller }}\n", text );
        Assert.Contains( "      INSTALLER: ${{ needs.plan.outputs.windows-installer }}\n", text );
        Assert.Contains( "      signed: ${{ steps.installer-signature.outputs.signed }}\n", text );
        Assert.True( seal >= 0 && seal < build, "The bundle must be sealed before building the setup installer." );
        Assert.True( build < sign, "The setup installer must be built before signing." );
        Assert.True( sign < verify, "The setup installer must be signed before verification and checksumming." );
        Assert.True( verify < upload, "The setup installer must be verified and checksummed before upload." );
        Assert.Contains( "packaging\\windows\\wayscriber.iss", text );
        Assert.Contains( "https://github.com/jrsoftware/issrc/releases/download/is-6_7_3/innosetup-6.7.3.exe", text );
        Assert.Contains( "9c73c3bae7ed48d44112a0f48e66742c00090bdb5bef71d9d3c056c66e97b732", text );
        Assert.DoesNotContain( "choco install innosetup", text );
        Assert.Contains( "BUNDLE_SIGNED: ${{ steps.signatures.outputs.signed }}", verifyBlock );
        Assert.True( bundleCheck >= 0 && bundleCheck < signedOutput, "BUNDLE_SIGNED must be checked before writing signed=true." );
        Assert.Contains( "New-Object System.Text.UTF8Encoding($false)", text );
    }

    [Fact]
    public void TheWindowsInstallerScriptGuardsDirectoryVersionAndRunningApps( )
    {
        var script = File.ReadAllText( Path.Combine( Workspace.Repository, "packaging/windows/wayscriber.iss" ) );

        Assert.Contains( "DisableDirPage=yes", script );
        Assert.Contains( "MinVersion=10.0.22000", script );
        Assert.Contains( "CloseApplications=no", script );
        Assert.Contains( "PrepareToInstall", script );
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
