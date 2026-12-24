namespace SharpMarker.Tooling;

/// <summary>Validates a rendered AUR <c>-bin</c> recipe and pushes it to the AUR Git repository over SSH.</summary>
public static class AurPublisher
{
    public static async Task<int> Run( CommandArguments options )
    {
        ArgumentNullException.ThrowIfNull( options );

        PackagingSecrets.RequireLinux( );

        var identity = PackageIdentity.Load( options.Require( PackageOptions.Identity ) );
        var version = PackageCommands.Version( options, identity );
        var input = options.Require( PackageOptions.Input );
        var dryRun = options.Has( PackageOptions.DryRun );

        await Push( identity, input, version, dryRun )
            .ConfigureAwait( false );

        return 0;
    }

    internal static async Task<bool> Push( PackageIdentity identity, string input, string version, bool dryRun,
        IReadOnlyDictionary<string, string>? environment = null, string? remoteUrl = null )
    {
        ArgumentNullException.ThrowIfNull( identity );

        PackagingSecrets.RequireLinux( );

        environment ??= PackagingSecrets.CurrentEnvironment( );
        var inputRoot = Path.GetFullPath( input );
        var (buildFilePath, sourceInfoPath) = ValidateRecipe( identity, inputRoot, version );

        var sshKey = PackagingSecrets.RequireSetting( environment, LocalNames.SshKeyVariable );
        var knownHosts = PackagingSecrets.RequireSetting( environment, LocalNames.KnownHostsVariable );
        var username = PackagingSecrets.RequireSetting( environment, LocalNames.GitUsernameVariable );
        var email = PackagingSecrets.RequireSetting( environment, LocalNames.GitEmailVariable );
        var passphrase = environment.GetValueOrDefault( LocalNames.SshPassphraseVariable );

        using var temp = new PackagingSecrets.PrivateTempDirectory( LocalNames.TempPrefix );
        var gitEnvironment = PrepareGitEnvironment( temp.Root, sshKey, knownHosts, passphrase, environment );
        var targetRemote = remoteUrl ?? $"ssh://aur@aur.archlinux.org/{identity.Package}-bin.git";
        var repoDir = Path.Combine( temp.Root, LocalNames.RepoFolder );

        var committed = await CloneStageAndCommitAsync( repoDir, targetRemote, identity, version, buildFilePath, sourceInfoPath, username, email,
                gitEnvironment )
            .ConfigureAwait( false );

        if ( !committed )
        {
            return false;
        }

        if ( dryRun )
        {
            Console.WriteLine( $"Dry run: committed {identity.Package}-bin {version} locally without pushing." );

            return true;
        }

        await RunGitAsync( ["-C", repoDir, "push", "origin", "HEAD"], gitEnvironment )
            .ConfigureAwait( false );

        Console.WriteLine( $"Pushed {identity.Package}-bin {version} to {targetRemote}." );

        return true;
    }

    private static async Task<bool> CloneStageAndCommitAsync( string repoDir, string targetRemote, PackageIdentity identity, string version,
        string buildFilePath, string sourceInfoPath, string username, string email, IReadOnlyDictionary<string, string> gitEnvironment )
    {
        await RunGitAsync( ["clone", targetRemote, repoDir], gitEnvironment )
            .ConfigureAwait( false );

        File.Copy( buildFilePath, Path.Combine( repoDir, AurRecipe.BuildFileName ), overwrite: true );
        File.Copy( sourceInfoPath, Path.Combine( repoDir, AurRecipe.SourceInfoFileName ), overwrite: true );

        await RemoveObsoleteInstallFileAsync( repoDir, identity, gitEnvironment )
            .ConfigureAwait( false );

        await RunGitAsync( ["-C", repoDir, "add", "--", AurRecipe.BuildFileName, AurRecipe.SourceInfoFileName], gitEnvironment )
            .ConfigureAwait( false );

        var hasChanges = await HasStagedChangesAsync( repoDir, gitEnvironment )
            .ConfigureAwait( false );

        if ( !hasChanges )
        {
            Console.WriteLine( $"AUR package {identity.Package}-bin is already up to date at {version}." );

            return false;
        }

        string[] commitArguments =
        [
            "-C", repoDir,
            "-c", $"user.name={username}",
            "-c", $"user.email={email}",
            "-c", "commit.gpgsign=false",
            "commit", "-m", $"{identity.Package}-bin {version}"
        ];

        await RunGitAsync( commitArguments, gitEnvironment )
            .ConfigureAwait( false );

        return true;
    }

    private static (string BuildFilePath, string SourceInfoPath) ValidateRecipe( PackageIdentity identity, string inputRoot, string version )
    {
        var buildFilePath = Path.Combine( inputRoot, AurRecipe.BuildFileName );
        var sourceInfoPath = Path.Combine( inputRoot, AurRecipe.SourceInfoFileName );
        if ( !File.Exists( buildFilePath ) )
        {
            throw new FileNotFoundException( $"Missing {AurRecipe.BuildFileName} in {inputRoot}.", buildFilePath );
        }

        if ( !File.Exists( sourceInfoPath ) )
        {
            throw new FileNotFoundException( $"Missing {AurRecipe.SourceInfoFileName} in {inputRoot}.", sourceInfoPath );
        }

        var buildFile = File.ReadAllText( buildFilePath );
        var sourceInfo = File.ReadAllText( sourceInfoPath );
        var recipe = AurRecipe.Parse( identity, buildFile );
        if ( recipe.Version != version )
        {
            throw new InvalidDataException( $"{AurRecipe.BuildFileName} version {recipe.Version} does not match expected version {version}." );
        }

        if ( recipe.Sources.Any( source => source.Sha256 is null ) )
        {
            throw new InvalidDataException( $"Refusing to push unpinned {AurRecipe.UnpinnedChecksum} recipe for {identity.Package}-bin {version}." );
        }

        var problems = recipe
            .Problems( buildFile, sourceInfo )
            .ToArray( );

        if ( problems.Length > 0 )
        {
            throw new InvalidDataException( $"AUR recipe validation failed:\n{string.Join( '\n', problems )}" );
        }

        return (buildFilePath, sourceInfoPath);
    }

    private static Dictionary<string, string> PrepareGitEnvironment( string tempRoot, string sshKey, string knownHosts, string? passphrase,
        IReadOnlyDictionary<string, string> environment )
    {
        var keyPath = Path.Combine( tempRoot, LocalNames.KeyFile );
        var knownHostsPath = Path.Combine( tempRoot, LocalNames.KnownHostsFile );
        PackagingSecrets.WriteSecretFile( keyPath, PackagingSecrets.EnsureTrailingNewline( sshKey ) );
        PackagingSecrets.WriteSecretFile( knownHostsPath, PackagingSecrets.EnsureTrailingNewline( knownHosts ) );

        var quotedKey = PackagingSecrets.ShellQuote( keyPath );
        var quotedKnownHosts = PackagingSecrets.ShellQuote( knownHostsPath );
        var hasPassphrase = !string.IsNullOrEmpty( passphrase );
        var batchMode = hasPassphrase ? "" : " -o BatchMode=yes";
        var sshCommand = $"ssh -i {quotedKey} -o IdentitiesOnly=yes -o StrictHostKeyChecking=yes -o UserKnownHostsFile={quotedKnownHosts}{batchMode}";

        var gitEnvironment = new Dictionary<string, string>( environment, StringComparer.Ordinal )
        {
            [LocalNames.GitSshCommandVariable] = sshCommand
        };

        if ( hasPassphrase )
        {
            var passphrasePath = Path.Combine( tempRoot, LocalNames.PassphraseFile );
            var askpassPath = Path.Combine( tempRoot, LocalNames.AskpassScript );
            PackagingSecrets.WriteSecretFile( passphrasePath, PackagingSecrets.EnsureTrailingNewline( passphrase! ) );
            PackagingSecrets.WriteExecutableScript( askpassPath, $"#!/bin/sh\nexec cat {PackagingSecrets.ShellQuote( passphrasePath )}\n" );

            gitEnvironment[LocalNames.SshAskpassVariable] = askpassPath;
            gitEnvironment[LocalNames.SshAskpassRequireVariable] = "force";
            gitEnvironment[LocalNames.DisplayVariable] = ":0";
        }

        return gitEnvironment;
    }

    private static async Task RemoveObsoleteInstallFileAsync( string repoDir, PackageIdentity identity, IReadOnlyDictionary<string, string> gitEnvironment )
    {
        var obsolete = $"{identity.Package}-bin.install";
        var tracked = await ToolProcess
            .Run( LocalNames.GitExecutable, ["-C", repoDir, "ls-files", "--error-unmatch", obsolete], environment: gitEnvironment )
            .ConfigureAwait( false );

        if ( tracked.ExitCode == 0 )
        {
            await RunGitAsync( ["-C", repoDir, "rm", "-f", "--ignore-unmatch", obsolete], gitEnvironment )
                .ConfigureAwait( false );
        }
        else
        {
            var path = Path.Combine( repoDir, obsolete );
            if ( File.Exists( path ) )
            {
                File.Delete( path );
            }
        }
    }

    private static async Task<bool> HasStagedChangesAsync( string repoDir, IReadOnlyDictionary<string, string> gitEnvironment )
    {
        var diff = await ToolProcess
            .Run( LocalNames.GitExecutable, ["-C", repoDir, "diff", "--cached", "--quiet"], environment: gitEnvironment )
            .ConfigureAwait( false );

        if ( diff.ExitCode == 0 )
        {
            return false;
        }

        if ( diff.ExitCode == 1 )
        {
            return true;
        }

        throw new IOException( $"git diff --cached --quiet exited {diff.ExitCode}: {diff.Error.Trim( )}" );
    }

    private static async Task RunGitAsync( IEnumerable<string> arguments, IReadOnlyDictionary<string, string> gitEnvironment )
    {
        var result = await ToolProcess
            .Run( LocalNames.GitExecutable, arguments, environment: gitEnvironment )
            .ConfigureAwait( false );

        if ( result.ExitCode != 0 )
        {
            throw new IOException( $"git exited {result.ExitCode}: {result.Error.Trim( )}" );
        }
    }
}

file static class LocalNames
{
    internal const string SshKeyVariable = "AUR_SSH_PRIVATE_KEY";

    internal const string KnownHostsVariable = "AUR_SSH_KNOWN_HOSTS";

    internal const string GitUsernameVariable = "AUR_GIT_USERNAME";

    internal const string GitEmailVariable = "AUR_GIT_EMAIL";

    internal const string SshPassphraseVariable = "AUR_SSH_PASSPHRASE";

    internal const string GitSshCommandVariable = "GIT_SSH_COMMAND";

    internal const string SshAskpassVariable = "SSH_ASKPASS";

    internal const string SshAskpassRequireVariable = "SSH_ASKPASS_REQUIRE";

    internal const string DisplayVariable = "DISPLAY";

    internal const string TempPrefix = "smtool-aur-push-";

    internal const string RepoFolder = "repo";

    internal const string KeyFile = "id_ssh";

    internal const string KnownHostsFile = "known_hosts";

    internal const string PassphraseFile = "passphrase";

    internal const string AskpassScript = "askpass.sh";

    internal const string GitExecutable = "git";
}
