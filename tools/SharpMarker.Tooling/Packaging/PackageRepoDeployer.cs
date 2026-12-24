namespace SharpMarker.Tooling;

/// <summary>Deploys built <c>apt</c> and <c>rpm</c> repository trees to a remote host over SSH and rsync.</summary>
public static class PackageRepoDeployer
{
    private static readonly char[] ForbiddenChars = ['\'', '"', ';', '&', '|', '$', '`', '\r', '\n'];

    private static readonly string[] RepoKinds = ["apt", "rpm"];

    public static async Task<int> Run( CommandArguments options )
    {
        ArgumentNullException.ThrowIfNull( options );

        PackagingSecrets.RequireLinux( );

        var input = options.Require( PackageOptions.Input );
        await Deploy( input )
            .ConfigureAwait( false );

        Console.WriteLine( $"Deployed APT and RPM repositories from {Path.GetFullPath( input )}" );

        return 0;
    }

    internal static async Task Deploy( string input, IReadOnlyDictionary<string, string>? environment = null )
    {
        PackagingSecrets.RequireLinux( );

        environment ??= PackagingSecrets.CurrentEnvironment( );
        var inputRoot = Path.GetFullPath( input );
        foreach ( var kind in RepoKinds )
        {
            var folder = Path.Combine( inputRoot, kind );
            if ( !Directory.Exists( folder ) )
            {
                throw new DirectoryNotFoundException( $"Repository directory not found: {folder}" );
            }
        }

        var host = RequireRemoteValue( environment, LocalNames.HostVariable );
        var user = RequireRemoteValue( environment, LocalNames.UserVariable );
        var rawPath = RequireRemoteValue( environment, LocalNames.PathVariable );
        var sshKey = RequireSetting( environment, LocalNames.SshKeyVariable );
        var remotePath = TrimTrailingSlash( rawPath );

        using var temp = new PackagingSecrets.PrivateTempDirectory( LocalNames.TempPrefix );
        var keyPath = Path.Combine( temp.Root, LocalNames.KeyFile );
        var knownHostsPath = Path.Combine( temp.Root, LocalNames.KnownHostsFile );

        PackagingSecrets.WriteSecretFile( keyPath, PackagingSecrets.EnsureTrailingNewline( sshKey ) );
        await WriteKnownHostsAsync( knownHostsPath, host, environment )
            .ConfigureAwait( false );

        var target = $"{user}@{host}";
        string[] mkdirArguments =
        [
            "-i", keyPath,
            "-o", "IdentitiesOnly=yes",
            "-o", "BatchMode=yes",
            "-o", "StrictHostKeyChecking=yes",
            "-o", $"UserKnownHostsFile={knownHostsPath}",
            target,
            "mkdir", "-p", RemoteSubpath( remotePath, RepoKinds[0] ), RemoteSubpath( remotePath, RepoKinds[1] )
        ];

        await RunCheckedAsync( LocalNames.SshExecutable, mkdirArguments, environment )
            .ConfigureAwait( false );

        var sshCommand = BuildSshCommand( keyPath, knownHostsPath );
        foreach ( var kind in RepoKinds )
        {
            var source = Path.Combine( inputRoot, kind ) + Path.DirectorySeparatorChar;
            var destination = $"{target}:{RemoteSubpath( remotePath, kind )}/";
            string[] rsyncArguments =
            [
                "-rlvz", "--omit-dir-times", "--delete", "--no-perms", "--no-owner", "--no-group",
                "-e", sshCommand,
                source,
                destination
            ];

            await RunCheckedAsync( LocalNames.RsyncExecutable, rsyncArguments, environment )
                .ConfigureAwait( false );
        }
    }

    private static string RequireSetting( IReadOnlyDictionary<string, string> environment, string name )
    {
        var value = environment.GetValueOrDefault( name );
        if ( string.IsNullOrWhiteSpace( value ) )
        {
            throw new InvalidOperationException( $"Missing required environment variable: {name}" );
        }

        return value;
    }

    private static string RequireRemoteValue( IReadOnlyDictionary<string, string> environment, string name )
    {
        var value = RequireSetting( environment, name );
        if ( HasUnsafeCharacters( value ) )
        {
            throw new ArgumentException( $"Environment variable {name} contains unsafe characters or whitespace." );
        }

        return value;
    }

    private static bool HasUnsafeCharacters( string value ) =>
        value.Any( character => char.IsControl( character ) || char.IsWhiteSpace( character ) || ForbiddenChars.Contains( character ) );

    private static string TrimTrailingSlash( string path )
    {
        if ( path == "/" )
        {
            return path;
        }

        var trimmed = path.TrimEnd( '/' );

        return trimmed.Length == 0 ? "/" : trimmed;
    }

    private static string RemoteSubpath( string basePath, string kind ) => basePath == "/" ? "/" + kind : basePath + "/" + kind;

    private static async Task WriteKnownHostsAsync( string knownHostsPath, string host, IReadOnlyDictionary<string, string> environment )
    {
        var configured = environment.GetValueOrDefault( LocalNames.KnownHostsVariable );
        if ( !string.IsNullOrWhiteSpace( configured ) )
        {
            PackagingSecrets.WriteSecretFile( knownHostsPath, PackagingSecrets.EnsureTrailingNewline( configured ) );

            return;
        }

        var scan = await RunCheckedAsync( LocalNames.KeyscanExecutable, ["-H", host], environment )
            .ConfigureAwait( false );

        if ( string.IsNullOrWhiteSpace( scan.Output ) )
        {
            throw new IOException( $"{LocalNames.KeyscanExecutable} returned no host keys for {host}." );
        }

        PackagingSecrets.WriteSecretFile( knownHostsPath, PackagingSecrets.EnsureTrailingNewline( scan.Output ) );
    }

    private static string BuildSshCommand( string keyPath, string knownHostsPath )
    {
        var quotedKey = PackagingSecrets.ShellQuote( keyPath );
        var quotedKnownHosts = PackagingSecrets.ShellQuote( knownHostsPath );

        return $"{LocalNames.SshExecutable} -i {quotedKey} -o IdentitiesOnly=yes -o BatchMode=yes " +
               $"-o StrictHostKeyChecking=yes -o UserKnownHostsFile={quotedKnownHosts}";
    }

    private static async Task<CommandResult> RunCheckedAsync( string executable, IEnumerable<string> arguments,
        IReadOnlyDictionary<string, string> environment )
    {
        var result = await ToolProcess
            .Run( executable, arguments, environment: environment )
            .ConfigureAwait( false );

        if ( result.ExitCode != 0 )
        {
            throw new IOException( $"{executable} exited {result.ExitCode}: {result.Error.Trim( )}" );
        }

        return result;
    }
}

file static class LocalNames
{
    internal const string HostVariable = "PACKAGE_REPO_REMOTE_HOST";

    internal const string PathVariable = "PACKAGE_REPO_REMOTE_PATH";

    internal const string UserVariable = "PACKAGE_REPO_REMOTE_USER";

    internal const string SshKeyVariable = "PACKAGE_REPO_SSH_KEY";

    internal const string KnownHostsVariable = "PACKAGE_REPO_SSH_KNOWN_HOSTS";

    internal const string TempPrefix = "smtool-repo-deploy-";

    internal const string KeyFile = "id_ssh";

    internal const string KnownHostsFile = "known_hosts";

    internal const string SshExecutable = "ssh";

    internal const string RsyncExecutable = "rsync";

    internal const string KeyscanExecutable = "ssh-keyscan";
}
