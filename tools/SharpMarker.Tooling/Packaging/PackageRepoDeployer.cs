using System.Text.RegularExpressions;

namespace SharpMarker.Tooling;

/// <summary>Deploys validated, signed <c>apt</c> and <c>rpm</c> repository trees to a remote host over SSH and rsync.</summary>
public static partial class PackageRepoDeployer
{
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

        ValidateAptRepository( Path.Combine( inputRoot, LocalNames.AptFolder ) );
        ValidateRpmRepository( Path.Combine( inputRoot, LocalNames.RpmFolder ) );

        var host = RequireRemoteValue( environment, LocalNames.HostVariable, HostPattern( ) );
        var user = RequireRemoteValue( environment, LocalNames.UserVariable, UserPattern( ) );
        var rawPath = RequireRemotePath( environment, LocalNames.PathVariable );
        var sshKey = PackagingSecrets.RequireSetting( environment, LocalNames.SshKeyVariable );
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
            var source = $"{Path.Combine( inputRoot, kind )}{Path.DirectorySeparatorChar}";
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

    private static void ValidateAptRepository( string aptRoot )
    {
        var poolDir = Path.Combine( aptRoot, LocalNames.PoolFolder );
        RequireMatchingNonEmptyFile( poolDir, "*.deb", SearchOption.AllDirectories, "APT repository is missing a non-empty .deb package under pool/." );

        var stableDir = Path.Combine( aptRoot, LocalNames.DistsFolder, LocalNames.StableSuite );
        var binaryDir = Path.Combine( stableDir, LocalNames.MainComponent, LocalNames.BinaryAmd64 );

        RequireNonEmptyFile( Path.Combine( binaryDir, LocalNames.PackagesFile ), "dists/stable/main/binary-amd64/Packages" );
        RequireNonEmptyFile( Path.Combine( binaryDir, LocalNames.PackagesGzFile ), "dists/stable/main/binary-amd64/Packages.gz" );
        RequireNonEmptyFile( Path.Combine( stableDir, LocalNames.ReleaseFile ), "dists/stable/Release" );
        RequireNonEmptyFile( Path.Combine( stableDir, LocalNames.InReleaseFile ), "dists/stable/InRelease" );
        RequireNonEmptyFile( Path.Combine( stableDir, LocalNames.ReleaseGpgFile ), "dists/stable/Release.gpg" );

        RequireMatchingNonEmptyFile( aptRoot, $"*{LocalNames.AptKeyAscSuffix}", SearchOption.TopDirectoryOnly,
            $"APT repository is missing a non-empty *{LocalNames.AptKeyAscSuffix} key at its root." );
        RequireMatchingNonEmptyFile( aptRoot, $"*{LocalNames.AptKeyGpgSuffix}", SearchOption.TopDirectoryOnly,
            $"APT repository is missing a non-empty *{LocalNames.AptKeyGpgSuffix} key at its root." );
    }

    private static void ValidateRpmRepository( string rpmRoot )
    {
        RequireMatchingNonEmptyFile( rpmRoot, "*.rpm", SearchOption.TopDirectoryOnly, "RPM repository is missing a non-empty .rpm package at its root." );

        var repodataDir = Path.Combine( rpmRoot, LocalNames.RepodataFolder );
        RequireNonEmptyFile( Path.Combine( repodataDir, LocalNames.RepomdFile ), "repodata/repomd.xml" );
        RequireNonEmptyFile( Path.Combine( repodataDir, $"{LocalNames.RepomdFile}.asc" ), "repodata/repomd.xml.asc" );

        var ascKeys = Directory
            .EnumerateFiles( rpmRoot, $"{LocalNames.RpmKeyPrefix}*.asc", SearchOption.TopDirectoryOnly )
            .Where( IsNonEmptyFile )
            .ToArray( );

        var hasMatchedPair = ascKeys.Any( ascKey => IsNonEmptyFile( Path.Combine( rpmRoot, Path.GetFileNameWithoutExtension( ascKey ) ) ) );
        if ( !hasMatchedPair )
        {
            throw new InvalidDataException(
                $"RPM repository is missing a non-empty {LocalNames.RpmKeyPrefix}*.asc key and matching {LocalNames.RpmKeyPrefix}* key at its root." );
        }
    }

    private static void RequireNonEmptyFile( string path, string label )
    {
        if ( !IsNonEmptyFile( path ) )
        {
            throw new InvalidDataException( $"Repository tree is missing a non-empty required file: {label}" );
        }
    }

    private static void RequireMatchingNonEmptyFile( string directory, string pattern, SearchOption option, string message )
    {
        var hasMatch = Directory.Exists( directory ) && Directory
            .EnumerateFiles( directory, pattern, option )
            .Any( IsNonEmptyFile );

        if ( !hasMatch )
        {
            throw new InvalidDataException( message );
        }
    }

    private static bool IsNonEmptyFile( string path ) => File.Exists( path ) && new FileInfo( path ).Length > 0;

    private static string RequireRemoteValue( IReadOnlyDictionary<string, string> environment, string name, Regex allowlist )
    {
        var value = PackagingSecrets.RequireSetting( environment, name );
        if ( !allowlist.IsMatch( value ) )
        {
            throw new ArgumentException( $"Environment variable {name} contains invalid characters." );
        }

        return value;
    }

    private static string RequireRemotePath( IReadOnlyDictionary<string, string> environment, string name )
    {
        var value = RequireRemoteValue( environment, name, RemotePathPattern( ) );
        if ( HasParentTraversal( value ) )
        {
            throw new ArgumentException( $"Environment variable {name} must not contain '..' path segments." );
        }

        return value;
    }

    private static bool HasParentTraversal( string path ) => path
        .Split( '/' )
        .Contains( "..", StringComparer.Ordinal );

    private static string TrimTrailingSlash( string path )
    {
        if ( path == "/" )
        {
            return path;
        }

        var trimmed = path.TrimEnd( '/' );

        return trimmed.Length == 0 ? "/" : trimmed;
    }

    private static string RemoteSubpath( string basePath, string kind ) => basePath == "/" ? $"/{kind}" : $"{basePath}/{kind}";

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

    [GeneratedRegex( @"\A[A-Za-z0-9][A-Za-z0-9._:-]*\z", RegexOptions.CultureInvariant )]
    private static partial Regex HostPattern( );

    [GeneratedRegex( @"\A[A-Za-z0-9_][A-Za-z0-9._-]*\z", RegexOptions.CultureInvariant )]
    private static partial Regex UserPattern( );

    [GeneratedRegex( @"\A(?:/|[A-Za-z0-9_])[A-Za-z0-9._/-]*\z", RegexOptions.CultureInvariant )]
    private static partial Regex RemotePathPattern( );
}

file static class LocalNames
{
    internal const string HostVariable = "PACKAGE_REPO_REMOTE_HOST";

    internal const string PathVariable = "PACKAGE_REPO_REMOTE_PATH";

    internal const string UserVariable = "PACKAGE_REPO_REMOTE_USER";

    internal const string SshKeyVariable = "PACKAGE_REPO_SSH_KEY";

    internal const string KnownHostsVariable = "PACKAGE_REPO_SSH_KNOWN_HOSTS";

    internal const string AptFolder = "apt";

    internal const string RpmFolder = "rpm";

    internal const string PoolFolder = "pool";

    internal const string DistsFolder = "dists";

    internal const string MainComponent = "main";

    internal const string StableSuite = "stable";

    internal const string BinaryAmd64 = "binary-amd64";

    internal const string PackagesFile = "Packages";

    internal const string PackagesGzFile = "Packages.gz";

    internal const string ReleaseFile = "Release";

    internal const string InReleaseFile = "InRelease";

    internal const string ReleaseGpgFile = "Release.gpg";

    internal const string AptKeyAscSuffix = "-GPG-KEY.asc";

    internal const string AptKeyGpgSuffix = "-GPG-KEY.gpg";

    internal const string RpmKeyPrefix = "RPM-GPG-KEY-";

    internal const string RepodataFolder = "repodata";

    internal const string RepomdFile = "repomd.xml";

    internal const string TempPrefix = "smtool-repo-deploy-";

    internal const string KeyFile = "id_ssh";

    internal const string KnownHostsFile = "known_hosts";

    internal const string SshExecutable = "ssh";

    internal const string RsyncExecutable = "rsync";

    internal const string KeyscanExecutable = "ssh-keyscan";
}
