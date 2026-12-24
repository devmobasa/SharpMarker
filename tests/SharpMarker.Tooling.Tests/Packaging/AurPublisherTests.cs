using SharpMarker.Tooling;

namespace SharpMarker.Tooling.Tests;

[Trait( "Category", "Linux" )]
public sealed class AurPublisherTests
{
    private const string Version = PackagingFixtures.Version;

    private const string DummyKey = "test-aur-ssh-key";

    private const string DummyKnownHosts = "aur.archlinux.org ssh-ed25519 AAAAC3NzaC1lZDI1NTE5AAAAITEST";

    private static readonly string Pin = new( 'a', 64 );

    [Fact]
    public async Task RefusesMissingRecipeFiles( )
    {
        using var folder = new Workspace( );
        var input = Directory.CreateDirectory( Path.Combine( folder.Root, "aur" ) ).FullName;
        var environment = ValidEnvironment( folder.Root );

        await Assert.ThrowsAsync<FileNotFoundException>( ( ) =>
            AurPublisher.Push( PackagingFixtures.Wayscriber, input, Version, dryRun: false, environment ) );
    }

    [Fact]
    public async Task RefusesVersionMismatch( )
    {
        using var folder = new Workspace( );
        var input = WritePinnedRecipe( folder, "1.2.4", Pin );
        var environment = ValidEnvironment( folder.Root );

        var error = await Assert.ThrowsAsync<InvalidDataException>( ( ) =>
            AurPublisher.Push( PackagingFixtures.Wayscriber, input, Version, dryRun: false, environment ) );

        Assert.Contains( "does not match expected version 1.2.3", error.Message );
    }

    [Fact]
    public async Task RefusesUnpinnedSkipRecipe( )
    {
        using var folder = new Workspace( );
        var input = WritePinnedRecipe( folder, Version, sha256: null );
        var environment = ValidEnvironment( folder.Root );

        var error = await Assert.ThrowsAsync<InvalidDataException>( ( ) =>
            AurPublisher.Push( PackagingFixtures.Wayscriber, input, Version, dryRun: false, environment ) );

        Assert.Contains( "SKIP", error.Message );
    }

    [Fact]
    public async Task RefusesMismatchedSourceInfo( )
    {
        using var folder = new Workspace( );
        var input = WritePinnedRecipe( folder, Version, Pin );
        File.AppendAllText( Path.Combine( input, AurRecipe.SourceInfoFileName ), "\tprovides = rogue\n" );
        var environment = ValidEnvironment( folder.Root );

        var error = await Assert.ThrowsAsync<InvalidDataException>( ( ) =>
            AurPublisher.Push( PackagingFixtures.Wayscriber, input, Version, dryRun: false, environment ) );

        Assert.Contains( ".SRCINFO", error.Message );
    }

    [Theory]
    [InlineData( "AUR_SSH_PRIVATE_KEY" )]
    [InlineData( "AUR_SSH_KNOWN_HOSTS" )]
    [InlineData( "AUR_GIT_USERNAME" )]
    [InlineData( "AUR_GIT_EMAIL" )]
    public async Task RefusesMissingRequiredEnvironmentVariable( string variable )
    {
        using var folder = new Workspace( );
        var input = WritePinnedRecipe( folder, Version, Pin );
        var environment = ValidEnvironment( folder.Root );
        environment.Remove( variable );

        var error = await Assert.ThrowsAsync<InvalidOperationException>( ( ) =>
            AurPublisher.Push( PackagingFixtures.Wayscriber, input, Version, dryRun: false, environment ) );

        Assert.Contains( variable, error.Message );
    }

    [Fact]
    public async Task PushesUpdatesRemovesLegacyInstallFileAndSkipsUnchangedRecipe( )
    {
        using var folder = new Workspace( );
        var remote = await CreateBareRemoteWithLegacyFileAsync( folder );
        var input = WritePinnedRecipe( folder, Version, Pin );
        var envLog = Path.Combine( folder.Root, "git-env.log" );
        var bin = Path.Combine( folder.Root, "bin" );
        WriteGitWrapper( bin, envLog );
        var environment = ValidEnvironment( bin );

        var pushed = await AurPublisher.Push( PackagingFixtures.Wayscriber, input, Version, dryRun: false, environment, remote );
        var pushedAgain = await AurPublisher.Push( PackagingFixtures.Wayscriber, input, Version, dryRun: false, environment, remote );

        Assert.True( pushed );
        Assert.False( pushedAgain );

        var commitLog = await PackagingTools.Output( "git", "-C", remote, "log", "--format=%s|%an|%ae", "-n", "5" );
        var lines = commitLog.Split( '\n', StringSplitOptions.RemoveEmptyEntries );
        Assert.Equal( 2, lines.Length );
        Assert.Equal( "wayscriber-bin 1.2.3|Wayscriber Bot|bot@example.invalid", lines[0] );
        Assert.Equal( "initial|Seed|seed@example.invalid", lines[1] );

        var tree = await PackagingTools.Output( "git", "-C", remote, "ls-tree", "--name-only", "HEAD" );
        Assert.Contains( "PKGBUILD", tree );
        Assert.Contains( ".SRCINFO", tree );
        Assert.DoesNotContain( "wayscriber-bin.install", tree );

        var recorded = File.ReadAllText( envLog );
        Assert.Contains( "IdentitiesOnly=yes", recorded );
        Assert.Contains( "StrictHostKeyChecking=yes", recorded );
        Assert.Contains( "BatchMode=yes", recorded );
        Assert.Contains( "UserKnownHostsFile=", recorded );
        Assert.Contains( "key_mode=600", recorded );
        Assert.Contains( "known_hosts_mode=600", recorded );
    }

    [Fact]
    public async Task DryRunCommitsWithoutPushingAndConfiguresAskpassForPassphrase( )
    {
        using var folder = new Workspace( );
        var remote = await CreateBareRemoteWithLegacyFileAsync( folder );
        var input = WritePinnedRecipe( folder, Version, Pin );
        var envLog = Path.Combine( folder.Root, "git-env.log" );
        var bin = Path.Combine( folder.Root, "bin" );
        WriteGitWrapper( bin, envLog );

        var environment = ValidEnvironment( bin );
        environment["AUR_SSH_PASSPHRASE"] = "aur-test-passphrase";

        var wouldPush = await AurPublisher.Push( PackagingFixtures.Wayscriber, input, Version, dryRun: true, environment, remote );

        Assert.True( wouldPush );

        var commitLog = await PackagingTools.Output( "git", "-C", remote, "log", "--format=%s", "-n", "5" );
        var lines = commitLog.Split( '\n', StringSplitOptions.RemoveEmptyEntries );
        Assert.Single( lines );
        Assert.Equal( "initial", lines[0] );

        var recorded = File.ReadAllText( envLog );
        Assert.Contains( "SSH_ASKPASS=", recorded );
        Assert.Contains( "SSH_ASKPASS_REQUIRE=force", recorded );
        Assert.Contains( "DISPLAY=:0", recorded );
        Assert.Contains( "askpass_mode=700", recorded );
        Assert.DoesNotContain( "BatchMode=yes", recorded );
        Assert.DoesNotContain( "aur-test-passphrase", recorded );
    }

    private static string WritePinnedRecipe( Workspace folder, string version, string? sha256 )
    {
        var input = Directory.CreateDirectory( Path.Combine( folder.Root, "aur-" + version ) ).FullName;
        var source = new ArchiveSource( ReleaseArchive.X8664, sha256 );
        var recipe = new AurRecipe( PackagingFixtures.Wayscriber, version, AurRecipe.FirstRelease, [source] );
        File.WriteAllText( Path.Combine( input, AurRecipe.BuildFileName ), recipe.BuildFile( ) );
        File.WriteAllText( Path.Combine( input, AurRecipe.SourceInfoFileName ), recipe.SourceInfo( ) );

        return input;
    }

    private static async Task<string> CreateBareRemoteWithLegacyFileAsync( Workspace folder )
    {
        var remote = Path.Combine( folder.Root, "remote.git" );
        var seed = Directory.CreateDirectory( Path.Combine( folder.Root, "seed" ) ).FullName;

        await PackagingTools.Output( "git", "init", "--bare", remote );
        await PackagingTools.Output( "git", "clone", remote, seed );
        File.WriteAllText( Path.Combine( seed, "wayscriber-bin.install" ), "legacy install script\n" );
        await PackagingTools.Output( "git", "-C", seed, "add", "wayscriber-bin.install" );
        await PackagingTools.Output( "git", "-C", seed, "-c", "user.name=Seed", "-c", "user.email=seed@example.invalid",
            "-c", "commit.gpgsign=false", "commit", "-m", "initial" );

        await PackagingTools.Output( "git", "-C", seed, "push", "origin", "HEAD" );

        return remote;
    }

    private static Dictionary<string, string> ValidEnvironment( string bin )
    {
        var environment = PackagingSecrets.CurrentEnvironment( );
        environment["PATH"] = bin + Path.PathSeparator + environment.GetValueOrDefault( "PATH", "" );
        environment["AUR_SSH_PRIVATE_KEY"] = DummyKey;
        environment["AUR_SSH_KNOWN_HOSTS"] = DummyKnownHosts;
        environment["AUR_GIT_USERNAME"] = "Wayscriber Bot";
        environment["AUR_GIT_EMAIL"] = "bot@example.invalid";

        return environment;
    }

    private static void WriteGitWrapper( string bin, string envLog )
    {
        var realGit = PackagingSecrets.FindExecutable( "git", PackagingSecrets.CurrentEnvironment( ) );
        Assert.NotNull( realGit );

        var script = $$"""
                       #!/bin/sh
                       if [ -n "${GIT_SSH_COMMAND:-}" ]; then
                           printf 'GIT_SSH_COMMAND=%s\n' "$GIT_SSH_COMMAND" >> '{{envLog}}'
                           key="$(printf '%s' "$GIT_SSH_COMMAND" | sed -n "s/.*-i '\([^']*\)'.*/\1/p")"
                           known="$(printf '%s' "$GIT_SSH_COMMAND" | sed -n "s/.*UserKnownHostsFile='\([^']*\)'.*/\1/p")"
                           if [ -n "$key" ] && [ -f "$key" ]; then
                               printf 'key_mode=%s\n' "$(stat -c '%a' "$key")" >> '{{envLog}}'
                           fi
                           if [ -n "$known" ] && [ -f "$known" ]; then
                               printf 'known_hosts_mode=%s\n' "$(stat -c '%a' "$known")" >> '{{envLog}}'
                           fi
                       fi
                       if [ -n "${SSH_ASKPASS:-}" ]; then
                           printf 'SSH_ASKPASS=%s\n' "$SSH_ASKPASS" >> '{{envLog}}'
                           printf 'SSH_ASKPASS_REQUIRE=%s\n' "${SSH_ASKPASS_REQUIRE:-}" >> '{{envLog}}'
                           printf 'DISPLAY=%s\n' "${DISPLAY:-}" >> '{{envLog}}'
                           if [ -f "$SSH_ASKPASS" ]; then
                               printf 'askpass_mode=%s\n' "$(stat -c '%a' "$SSH_ASKPASS")" >> '{{envLog}}'
                           fi
                       fi
                       exec '{{realGit}}' "$@"
                       """;

        PackagingFixtures.WriteExecutable( Path.Combine( bin, "git" ), script );
    }
}
