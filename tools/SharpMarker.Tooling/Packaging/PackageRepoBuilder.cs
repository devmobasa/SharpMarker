using System.IO.Compression;
using System.Text.RegularExpressions;

namespace SharpMarker.Tooling;

/// <summary>Builds APT and RPM repository trees from verified release packages, requiring GPG signing unless explicitly allowed unsigned.</summary>
public static class PackageRepoBuilder
{
    public static async Task<int> Run( CommandArguments options )
    {
        ArgumentNullException.ThrowIfNull( options );

        PackagingSecrets.RequireLinux( );

        var identity = PackageIdentity.Load( options.Require( PackageOptions.Identity ) );
        var version = PackageCommands.Version( options, identity );
        var input = options.Require( PackageOptions.Input );
        var output = options.Require( CliOptions.Output );
        var allowUnsigned = options.Has( PackageOptions.AllowUnsigned );

        await Build( identity, version, input, output, allowUnsigned )
            .ConfigureAwait( false );

        Console.WriteLine( $"Built APT and RPM repositories for {identity.Package} {version} in {Path.GetFullPath( output )}" );

        return 0;
    }

    internal static async Task Build( PackageIdentity identity, string version, string input, string output,
        bool allowUnsigned = false, IReadOnlyDictionary<string, string>? environment = null )
    {
        ArgumentNullException.ThrowIfNull( identity );

        PackagingSecrets.RequireLinux( );

        environment ??= PackagingSecrets.CurrentEnvironment( );
        var inputRoot = Path.GetFullPath( input );
        var outputRoot = Path.TrimEndingDirectorySeparator( Path.GetFullPath( output ) );
        var checksums = ReleaseChecksums.Load( Path.Combine( inputRoot, ReleaseSums.FileName ) );
        var debPath = FindSinglePackage( inputRoot, DebPattern( identity.Package, version ), ".deb" );
        var rpmPath = FindSinglePackage( inputRoot, RpmPattern( identity.Package, version ), ".rpm" );

        VerifyChecksum( checksums, debPath );
        VerifyChecksum( checksums, rpmPath );

        using var signing = await PackageRepoSigning
            .CreateAsync( environment )
            .ConfigureAwait( false );

        if ( signing is null )
        {
            if ( !allowUnsigned )
            {
                throw new InvalidOperationException(
                    $"Missing required environment variable {PackageRepoSigning.PrivateKeyVariable}. " +
                    $"Configure it to sign repositories, or pass {PackageOptions.AllowUnsigned} for an unsigned build." );
            }

            Console.Error.WriteLine(
                $"WARNING: {PackageRepoSigning.PrivateKeyVariable} is not set; building unsigned APT and RPM repositories " +
                $"because {PackageOptions.AllowUnsigned} was passed." );
        }

        var stagingRoot = CreateStagingDirectory( outputRoot );
        try
        {
            var stagedApt = CreateDirectory( Path.Combine( stagingRoot, LocalNames.AptFolder ) );
            var stagedRpm = CreateDirectory( Path.Combine( stagingRoot, LocalNames.RpmFolder ) );

            await BuildAptRepositoryAsync( identity, debPath, stagedApt, signing, environment )
                .ConfigureAwait( false );

            await BuildRpmRepositoryAsync( identity, rpmPath, stagedRpm, signing, environment )
                .ConfigureAwait( false );

            ReplaceRepositoryDirectories( stagingRoot, outputRoot );
        }
        finally
        {
            if ( Directory.Exists( stagingRoot ) )
            {
                Directory.Delete( stagingRoot, recursive: true );
            }
        }
    }

    private static async Task BuildAptRepositoryAsync( PackageIdentity identity, string debPath, string aptRoot, PackageRepoSigning? signing,
        IReadOnlyDictionary<string, string> environment )
    {
        var package = identity.Package;
        var prefix = char
            .ToLowerInvariant( package[0] )
            .ToString( );

        var poolDir = Path.Combine( aptRoot, LocalNames.PoolFolder, LocalNames.MainComponent, prefix, package );
        var binaryDir = Path.Combine( aptRoot, LocalNames.DistsFolder, LocalNames.StableSuite, LocalNames.MainComponent, LocalNames.BinaryAmd64 );
        var stableDir = Path.Combine( aptRoot, LocalNames.DistsFolder, LocalNames.StableSuite );

        Directory.CreateDirectory( poolDir );
        Directory.CreateDirectory( binaryDir );
        File.Copy( debPath, Path.Combine( poolDir, Path.GetFileName( debPath ) ), overwrite: true );

        var packagesResult = await RunToolAsync( LocalNames.AptFtpArchive, ["packages", LocalNames.PoolFolder], aptRoot, environment )
            .ConfigureAwait( false );

        var packagesPath = Path.Combine( binaryDir, LocalNames.PackagesFile );
        File.WriteAllText( packagesPath, packagesResult.Output, PackagingSecrets.Utf8NoBom );
        WriteGzipFile( Path.Combine( binaryDir, LocalNames.PackagesGzFile ), PackagingSecrets.Utf8NoBom.GetBytes( packagesResult.Output ) );

        string[] releaseArguments =
        [
            "-o", $"APT::FTPArchive::Release::Origin={identity.DisplayName}",
            "-o", $"APT::FTPArchive::Release::Label={identity.DisplayName}",
            "-o", $"APT::FTPArchive::Release::Suite={LocalNames.StableSuite}",
            "-o", $"APT::FTPArchive::Release::Codename={LocalNames.StableSuite}",
            "-o", $"APT::FTPArchive::Release::Architectures={LocalNames.Amd64}",
            "-o", $"APT::FTPArchive::Release::Components={LocalNames.MainComponent}",
            "release", $"{LocalNames.DistsFolder}/{LocalNames.StableSuite}"
        ];

        var releaseResult = await RunToolAsync( LocalNames.AptFtpArchive, releaseArguments, aptRoot, environment )
            .ConfigureAwait( false );

        var releasePath = Path.Combine( stableDir, LocalNames.ReleaseFile );
        File.WriteAllText( releasePath, releaseResult.Output, PackagingSecrets.Utf8NoBom );

        if ( signing is not null )
        {
            var upperPackage = package.ToUpperInvariant( );
            File.Copy( signing.ArmoredPublicKeyPath, Path.Combine( aptRoot, $"{upperPackage}{LocalNames.AptKeyAscSuffix}" ), overwrite: true );
            File.Copy( signing.BinaryPublicKeyPath, Path.Combine( aptRoot, $"{upperPackage}{LocalNames.AptKeyGpgSuffix}" ), overwrite: true );

            await signing
                .ClearSign( releasePath, Path.Combine( stableDir, LocalNames.InReleaseFile ) )
                .ConfigureAwait( false );

            await signing
                .DetachSignAscii( releasePath, Path.Combine( stableDir, LocalNames.ReleaseGpgFile ) )
                .ConfigureAwait( false );
        }
    }

    private static async Task BuildRpmRepositoryAsync( PackageIdentity identity, string rpmPath, string rpmRoot, PackageRepoSigning? signing,
        IReadOnlyDictionary<string, string> environment )
    {
        var stagedRpm = Path.Combine( rpmRoot, Path.GetFileName( rpmPath ) );
        File.Copy( rpmPath, stagedRpm, overwrite: true );

        if ( signing is not null )
        {
            await signing
                .SignRpm( stagedRpm )
                .ConfigureAwait( false );

            var keyBase = $"{LocalNames.RpmKeyPrefix}{identity.Package}";
            File.Copy( signing.ArmoredPublicKeyPath, Path.Combine( rpmRoot, $"{keyBase}.asc" ), overwrite: true );
            File.Copy( signing.ArmoredPublicKeyPath, Path.Combine( rpmRoot, keyBase ), overwrite: true );
        }

        await RunToolAsync( LocalNames.CreateRepo, ["--update", rpmRoot], rpmRoot, environment )
            .ConfigureAwait( false );

        var repomdPath = Path.Combine( rpmRoot, LocalNames.RepodataFolder, LocalNames.RepomdFile );
        if ( !File.Exists( repomdPath ) )
        {
            throw new IOException( $"{LocalNames.CreateRepo} did not create {repomdPath}." );
        }

        if ( signing is not null )
        {
            await signing
                .DetachSignAscii( repomdPath, $"{repomdPath}.asc" )
                .ConfigureAwait( false );
        }
    }

    private static string CreateStagingDirectory( string outputRoot )
    {
        var parentDir = Path.GetDirectoryName( outputRoot );
        if ( string.IsNullOrEmpty( parentDir ) )
        {
            parentDir = outputRoot;
        }

        Directory.CreateDirectory( parentDir );
        var folderName = Path.GetFileName( outputRoot );
        var stagingName = string.IsNullOrEmpty( folderName )
            ? $".{LocalNames.StagingPrefix}-{Guid.NewGuid( ):N}"
            : $".{folderName}-{LocalNames.StagingPrefix}-{Guid.NewGuid( ):N}";

        return CreateDirectory( Path.Combine( parentDir, stagingName ) );
    }

    private static string CreateDirectory( string path )
    {
        Directory.CreateDirectory( path );

        return path;
    }

    private static void ReplaceRepositoryDirectories( string stagingRoot, string outputRoot )
    {
        Directory.CreateDirectory( outputRoot );

        var backupRoot = CreateDirectory( Path.Combine( stagingRoot, LocalNames.BackupFolder ) );
        var stagedApt = Path.Combine( stagingRoot, LocalNames.AptFolder );
        var stagedRpm = Path.Combine( stagingRoot, LocalNames.RpmFolder );
        var targetApt = Path.Combine( outputRoot, LocalNames.AptFolder );
        var targetRpm = Path.Combine( outputRoot, LocalNames.RpmFolder );
        var backupApt = Path.Combine( backupRoot, LocalNames.AptFolder );
        var backupRpm = Path.Combine( backupRoot, LocalNames.RpmFolder );

        var movedOldApt = MoveIfExists( targetApt, backupApt );
        var movedOldRpm = false;
        var movedNewApt = false;
        try
        {
            movedOldRpm = MoveIfExists( targetRpm, backupRpm );
            Directory.Move( stagedApt, targetApt );
            movedNewApt = true;
            Directory.Move( stagedRpm, targetRpm );
        }
        catch
        {
            if ( movedNewApt && Directory.Exists( targetApt ) )
            {
                Directory.Move( targetApt, stagedApt );
            }

            if ( movedOldApt && Directory.Exists( backupApt ) && !Directory.Exists( targetApt ) )
            {
                Directory.Move( backupApt, targetApt );
            }

            if ( movedOldRpm && Directory.Exists( backupRpm ) && !Directory.Exists( targetRpm ) )
            {
                Directory.Move( backupRpm, targetRpm );
            }

            throw;
        }
    }

    private static bool MoveIfExists( string source, string destination )
    {
        if ( !Directory.Exists( source ) )
        {
            return false;
        }

        Directory.Move( source, destination );

        return true;
    }

    private static string FindSinglePackage( string folder, Regex pattern, string kind )
    {
        var matches = Directory
            .EnumerateFiles( folder )
            .Where( path => pattern.IsMatch( Path.GetFileName( path ) ) )
            .Order( StringComparer.Ordinal )
            .ToArray( );

        if ( matches.Length != 1 )
        {
            throw new InvalidDataException( $"Expected exactly one {kind} matching {pattern} in {folder}, found {matches.Length}." );
        }

        return matches[0];
    }

    private static void VerifyChecksum( ReleaseChecksums checksums, string filePath )
    {
        var fileName = Path.GetFileName( filePath );
        var expected = checksums.Require( fileName );
        var actual = ReleaseChecksums.Hash( filePath );
        if ( !string.Equals( expected, actual, StringComparison.Ordinal ) )
        {
            throw new InvalidDataException( $"{fileName} hashes to {actual}, but {ReleaseSums.FileName} lists {expected}." );
        }
    }

    private static Regex DebPattern( string package, string version ) =>
        new( $"^{Regex.Escape( package )}_{Regex.Escape( version )}-[0-9]+_amd64\\.deb$", RegexOptions.CultureInvariant );

    private static Regex RpmPattern( string package, string version ) =>
        new( $"^{Regex.Escape( package )}-{Regex.Escape( version )}-[0-9]+\\.x86_64\\.rpm$", RegexOptions.CultureInvariant );

    private static void WriteGzipFile( string path, byte[] bytes )
    {
        using var file = File.Create( path );
        using var gzip = new GZipStream( file, CompressionLevel.Optimal );
        gzip.Write( bytes );
    }

    private static async Task<CommandResult> RunToolAsync( string tool, IEnumerable<string> arguments, string directory,
        IReadOnlyDictionary<string, string> environment )
    {
        var result = await ToolProcess
            .Run( tool, arguments, directory, environment )
            .ConfigureAwait( false );

        if ( result.ExitCode != 0 )
        {
            throw new IOException( $"{tool} exited {result.ExitCode}: {result.Error.Trim( )}" );
        }

        return result;
    }
}

file static class LocalNames
{
    internal const string AptFolder = "apt";

    internal const string RpmFolder = "rpm";

    internal const string PoolFolder = "pool";

    internal const string DistsFolder = "dists";

    internal const string MainComponent = "main";

    internal const string StableSuite = "stable";

    internal const string Amd64 = "amd64";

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

    internal const string AptFtpArchive = "apt-ftparchive";

    internal const string CreateRepo = "createrepo_c";

    internal const string StagingPrefix = "smtool-repo-stage";

    internal const string BackupFolder = "backup";
}
