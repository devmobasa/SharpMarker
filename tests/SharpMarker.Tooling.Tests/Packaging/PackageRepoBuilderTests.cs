using System.IO.Compression;
using System.Text;
using SharpMarker.Tooling;

namespace SharpMarker.Tooling.Tests;

[Trait( "Category", "Linux" )]
public sealed class PackageRepoBuilderTests
{
    private const string Version = PackagingFixtures.Version;

    private const string DebName = "wayscriber_1.2.3-1_amd64.deb";

    private const string RpmName = "wayscriber-1.2.3-1.x86_64.rpm";

    [Fact]
    public async Task RefusesUnsignedBuildWithoutAllowUnsignedFlag( )
    {
        using var folder = new Workspace( );
        var input = WriteReleaseInput( folder );
        var output = Path.Combine( folder.Root, "repos" );
        var environment = WithPath( folder.Root, removeGpgVars: true );

        var error = await Assert.ThrowsAsync<InvalidOperationException>( ( ) =>
            PackageRepoBuilder.Build( PackagingFixtures.Wayscriber, Version, input, output, allowUnsigned: false, environment ) );

        Assert.Contains( "PACKAGE_REPO_GPG_PRIVATE_KEY_B64", error.Message );
        Assert.Contains( PackageOptions.AllowUnsigned, error.Message );
        Assert.False( Directory.Exists( output ) );
    }

    [Fact]
    public async Task UnsignedBuildStagesAptAndRpmLayoutWithoutSignatureFiles( )
    {
        using var folder = new Workspace( );
        var input = WriteReleaseInput( folder );
        var output = Path.Combine( folder.Root, "repos" );
        var bin = Path.Combine( folder.Root, "bin" );
        var logPath = Path.Combine( folder.Root, "calls.log" );
        WriteAptAndRepoStubs( bin, logPath );
        var environment = WithPath( bin, removeGpgVars: true );

        await PackageRepoBuilder.Build( PackagingFixtures.Wayscriber, Version, input, output, allowUnsigned: true, environment );

        var aptRoot = Path.Combine( output, "apt" );
        var rpmRoot = Path.Combine( output, "rpm" );
        var poolDeb = Path.Combine( aptRoot, "pool", "main", "w", "wayscriber", DebName );
        var binaryDir = Path.Combine( aptRoot, "dists", "stable", "main", "binary-amd64" );
        var packagesPath = Path.Combine( binaryDir, "Packages" );
        var packagesGzPath = Path.Combine( binaryDir, "Packages.gz" );
        var releasePath = Path.Combine( aptRoot, "dists", "stable", "Release" );
        var stagedRpm = Path.Combine( rpmRoot, RpmName );
        var repomdPath = Path.Combine( rpmRoot, "repodata", "repomd.xml" );

        Assert.True( File.Exists( poolDeb ) );
        Assert.True( File.Exists( packagesPath ) );
        Assert.True( File.Exists( packagesGzPath ) );
        Assert.True( File.Exists( releasePath ) );
        Assert.True( File.Exists( stagedRpm ) );
        Assert.True( File.Exists( repomdPath ) );
        Assert.Equal( File.ReadAllText( packagesPath ), DecompressGzip( packagesGzPath ) );
        Assert.False( File.Exists( Path.Combine( aptRoot, "WAYSCRIBER-GPG-KEY.asc" ) ) );
        Assert.False( File.Exists( Path.Combine( aptRoot, "WAYSCRIBER-GPG-KEY.gpg" ) ) );
        Assert.False( File.Exists( Path.Combine( aptRoot, "dists", "stable", "InRelease" ) ) );
        Assert.False( File.Exists( Path.Combine( aptRoot, "dists", "stable", "Release.gpg" ) ) );
        Assert.False( File.Exists( Path.Combine( rpmRoot, "RPM-GPG-KEY-wayscriber.asc" ) ) );
        Assert.False( File.Exists( Path.Combine( rpmRoot, "RPM-GPG-KEY-wayscriber" ) ) );
        Assert.False( File.Exists( repomdPath + ".asc" ) );

        var log = File.ReadAllText( logPath );
        Assert.Contains( "apt-ftparchive packages pool", log );
        Assert.Contains( "APT::FTPArchive::Release::Origin=Wayscriber", log );
        Assert.Contains( "APT::FTPArchive::Release::Label=Wayscriber", log );
        Assert.Contains( "APT::FTPArchive::Release::Suite=stable", log );
        Assert.Contains( "APT::FTPArchive::Release::Codename=stable", log );
        Assert.Contains( "APT::FTPArchive::Release::Architectures=amd64", log );
        Assert.Contains( "APT::FTPArchive::Release::Components=main", log );
        Assert.Contains( "release dists/stable", log );
        Assert.Matches( @"createrepo_c --update [^\n]+/rpm\n", log );
    }

    [Fact]
    public async Task FailedBuildPreservesExistingAptAndRpmDirectories( )
    {
        using var folder = new Workspace( );
        var input = WriteReleaseInput( folder );
        var output = Path.Combine( folder.Root, "repos" );
        var existingApt = Directory.CreateDirectory( Path.Combine( output, "apt" ) ).FullName;
        var existingRpm = Directory.CreateDirectory( Path.Combine( output, "rpm" ) ).FullName;
        var aptSentinel = Path.Combine( existingApt, "sentinel.txt" );
        var rpmSentinel = Path.Combine( existingRpm, "sentinel.txt" );
        File.WriteAllText( aptSentinel, "keep-apt" );
        File.WriteAllText( rpmSentinel, "keep-rpm" );

        var bin = Path.Combine( folder.Root, "bin" );
        var logPath = Path.Combine( folder.Root, "calls.log" );
        WriteAptAndRepoStubs( bin, logPath, createRepoExitCode: 1 );
        var environment = WithPath( bin, removeGpgVars: true );

        await Assert.ThrowsAsync<IOException>( ( ) =>
            PackageRepoBuilder.Build( PackagingFixtures.Wayscriber, Version, input, output, allowUnsigned: true, environment ) );

        Assert.Equal( "keep-apt", File.ReadAllText( aptSentinel ) );
        Assert.Equal( "keep-rpm", File.ReadAllText( rpmSentinel ) );
        Assert.Empty( Directory.GetDirectories( folder.Root, "*smtool-repo-stage*" ) );
    }

    [Theory]
    [InlineData( "", "4.18.2", false )]
    [InlineData( "test-passphrase-value", "4.18.2", false )]
    [InlineData( "", "6.0.0", true )]
    [InlineData( "test-passphrase-value", "6.0.0", true )]
    public async Task SignedBuildCreatesKeysSignaturesAndMatchingRpmMacros( string passphrase, string rpmVersion, bool expectsRpm6 )
    {
        if ( !PackagingTools.Exist( "gpg" ) )
        {
            return;
        }

        using var folder = new Workspace( );
        var input = WriteReleaseInput( folder );
        var output = Path.Combine( folder.Root, "repos" );
        var bin = Path.Combine( folder.Root, "bin" );
        var logPath = Path.Combine( folder.Root, "calls.log" );
        var macrosCapture = Path.Combine( folder.Root, "captured.rpmmacros" );
        var (keyBase64, keyId) = await GenerateEphemeralKeyAsync( folder.Root, passphrase );
        WriteAptAndRepoStubs( bin, logPath );
        WriteRpmStubs( bin, logPath, rpmVersion, macrosCapture, exitCode: 0 );

        var environment = WithPath( bin, removeGpgVars: true );
        environment["PACKAGE_REPO_GPG_PRIVATE_KEY_B64"] = keyBase64;
        if ( passphrase.Length > 0 )
        {
            environment["PACKAGE_REPO_GPG_PASSPHRASE"] = passphrase;
        }

        await PackageRepoBuilder.Build( PackagingFixtures.Wayscriber, Version, input, output, allowUnsigned: false, environment );

        var aptRoot = Path.Combine( output, "apt" );
        var rpmRoot = Path.Combine( output, "rpm" );
        var ascKey = Path.Combine( aptRoot, "WAYSCRIBER-GPG-KEY.asc" );
        var binKey = Path.Combine( aptRoot, "WAYSCRIBER-GPG-KEY.gpg" );
        var inRelease = Path.Combine( aptRoot, "dists", "stable", "InRelease" );
        var releaseGpg = Path.Combine( aptRoot, "dists", "stable", "Release.gpg" );
        var rpmAscKey = Path.Combine( rpmRoot, "RPM-GPG-KEY-wayscriber.asc" );
        var rpmKey = Path.Combine( rpmRoot, "RPM-GPG-KEY-wayscriber" );
        var repomdAsc = Path.Combine( rpmRoot, "repodata", "repomd.xml.asc" );

        Assert.True( File.Exists( ascKey ) );
        Assert.True( File.Exists( binKey ) );
        Assert.True( new FileInfo( binKey ).Length > 0 );
        Assert.Contains( "BEGIN PGP PUBLIC KEY BLOCK", File.ReadAllText( ascKey ) );
        Assert.True( File.Exists( inRelease ) );
        Assert.Contains( "BEGIN PGP SIGNED MESSAGE", File.ReadAllText( inRelease ) );
        Assert.True( File.Exists( releaseGpg ) );
        Assert.Contains( "BEGIN PGP SIGNATURE", File.ReadAllText( releaseGpg ) );
        Assert.Equal( File.ReadAllText( ascKey ), File.ReadAllText( rpmAscKey ) );
        Assert.Equal( File.ReadAllText( ascKey ), File.ReadAllText( rpmKey ) );
        Assert.True( File.Exists( repomdAsc ) );
        Assert.Contains( "BEGIN PGP SIGNATURE", File.ReadAllText( repomdAsc ) );

        var macros = File.ReadAllText( macrosCapture );
        Assert.Contains( "%_signature gpg\n", macros );
        Assert.Contains( $"%_gpg_name {keyId}\n", macros );
        Assert.Contains( "%_gpg_path ", macros );
        Assert.Contains( "%__gpg ", macros );
        if ( expectsRpm6 )
        {
            Assert.Contains( $"%_openpgp_sign_id {keyId}\n", macros );
            Assert.Contains( "%_gpg_sign_cmd_extra_args --batch --pinentry-mode loopback", macros );
            Assert.DoesNotContain( "%__gpg_sign_cmd ", macros );
        }
        else
        {
            Assert.Contains( "%__gpg_sign_cmd %{__gpg} --batch --pinentry-mode loopback", macros );
            Assert.DoesNotContain( "%_openpgp_sign_id ", macros );
        }

        if ( passphrase.Length > 0 )
        {
            Assert.Contains( "--passphrase-file ", macros );
        }

        var log = File.ReadAllText( logPath );
        var signIndex = log.IndexOf( "rpmsign --addsign ", StringComparison.Ordinal );
        var createRepoIndex = log.IndexOf( "createrepo_c --update ", StringComparison.Ordinal );
        Assert.True( signIndex >= 0, "Expected rpmsign invocation in log." );
        Assert.True( createRepoIndex > signIndex, "Expected rpmsign to run before createrepo_c." );
    }

    [Fact]
    public async Task FailsLoudlyWhenConfiguredKeyIdDoesNotExistInKeyring( )
    {
        if ( !PackagingTools.Exist( "gpg" ) )
        {
            return;
        }

        using var folder = new Workspace( );
        var input = WriteReleaseInput( folder );
        var output = Path.Combine( folder.Root, "repos" );
        var bin = Path.Combine( folder.Root, "bin" );
        var logPath = Path.Combine( folder.Root, "calls.log" );
        var (keyBase64, _) = await GenerateEphemeralKeyAsync( folder.Root, "" );
        WriteAptAndRepoStubs( bin, logPath );

        var environment = WithPath( bin, removeGpgVars: true );
        environment["PACKAGE_REPO_GPG_PRIVATE_KEY_B64"] = keyBase64;
        environment["PACKAGE_REPO_GPG_KEY_ID"] = "DEADBEEFDEADBEEF";

        var error = await Assert.ThrowsAsync<InvalidDataException>( ( ) =>
            PackageRepoBuilder.Build( PackagingFixtures.Wayscriber, Version, input, output, allowUnsigned: false, environment ) );

        Assert.Contains( "DEADBEEFDEADBEEF", error.Message );
    }

    [Fact]
    public async Task FailsLoudlyWhenRpmsignExitsNonZero( )
    {
        if ( !PackagingTools.Exist( "gpg" ) )
        {
            return;
        }

        using var folder = new Workspace( );
        var input = WriteReleaseInput( folder );
        var output = Path.Combine( folder.Root, "repos" );
        var bin = Path.Combine( folder.Root, "bin" );
        var logPath = Path.Combine( folder.Root, "calls.log" );
        var macrosCapture = Path.Combine( folder.Root, "captured.rpmmacros" );
        var (keyBase64, _) = await GenerateEphemeralKeyAsync( folder.Root, "" );
        WriteAptAndRepoStubs( bin, logPath );
        WriteRpmStubs( bin, logPath, "4.18.2", macrosCapture, exitCode: 1 );

        var environment = WithPath( bin, removeGpgVars: true );
        environment["PACKAGE_REPO_GPG_PRIVATE_KEY_B64"] = keyBase64;

        var error = await Assert.ThrowsAsync<IOException>( ( ) =>
            PackageRepoBuilder.Build( PackagingFixtures.Wayscriber, Version, input, output, allowUnsigned: false, environment ) );

        Assert.Contains( "rpmsign --addsign exited 1", error.Message );
    }

    [Fact]
    public async Task FailsLoudlyOnChecksumMismatch( )
    {
        using var folder = new Workspace( );
        var input = WriteReleaseInput( folder, corruptChecksum: true );
        var output = Path.Combine( folder.Root, "repos" );

        var error = await Assert.ThrowsAsync<InvalidDataException>( ( ) =>
            PackageRepoBuilder.Build( PackagingFixtures.Wayscriber, Version, input, output, allowUnsigned: false,
                WithPath( folder.Root, removeGpgVars: true ) ) );

        Assert.Contains( ReleaseSums.FileName, error.Message );
    }

    [Fact]
    public async Task FailsLoudlyWhenDebOrRpmIsMissing( )
    {
        using var folder = new Workspace( );
        var input = WriteReleaseInput( folder );
        File.Delete( Path.Combine( input, RpmName ) );
        var output = Path.Combine( folder.Root, "repos" );

        var error = await Assert.ThrowsAsync<InvalidDataException>( ( ) =>
            PackageRepoBuilder.Build( PackagingFixtures.Wayscriber, Version, input, output, allowUnsigned: false,
                WithPath( folder.Root, removeGpgVars: true ) ) );

        Assert.Contains( ".rpm", error.Message );
    }

    [Fact]
    public async Task FailsLoudlyWhenDuplicateMatchingPackagesExist( )
    {
        using var folder = new Workspace( );
        var input = WriteReleaseInput( folder );
        File.WriteAllText( Path.Combine( input, "wayscriber_1.2.3-2_amd64.deb" ), "second deb" );
        var output = Path.Combine( folder.Root, "repos" );

        var error = await Assert.ThrowsAsync<InvalidDataException>( ( ) =>
            PackageRepoBuilder.Build( PackagingFixtures.Wayscriber, Version, input, output, allowUnsigned: false,
                WithPath( folder.Root, removeGpgVars: true ) ) );

        Assert.Contains( "found 2", error.Message );
    }

    private static string WriteReleaseInput( Workspace folder, bool corruptChecksum = false )
    {
        var input = Directory.CreateDirectory( Path.Combine( folder.Root, "input" ) ).FullName;
        var debPath = Path.Combine( input, DebName );
        var rpmPath = Path.Combine( input, RpmName );
        File.WriteAllText( debPath, "deb payload" );
        File.WriteAllText( rpmPath, "rpm payload" );

        var debHash = corruptChecksum ? new string( '0', 64 ) : ReleaseChecksums.Hash( debPath );
        var rpmHash = ReleaseChecksums.Hash( rpmPath );
        var sums = $"{debHash}  {DebName}\n{rpmHash}  {RpmName}\n";
        File.WriteAllText( Path.Combine( input, ReleaseSums.FileName ), sums );

        return input;
    }

    private static void WriteAptAndRepoStubs( string bin, string logPath, int createRepoExitCode = 0 )
    {
        var aptScript = $$"""
                          #!/bin/sh
                          printf 'apt-ftparchive %s\n' "$*" >> '{{logPath}}'
                          if [ "$1" = "packages" ]; then
                              printf 'Package: wayscriber\nVersion: 1.2.3-1\nArchitecture: amd64\n'
                              exit 0
                          fi
                          printf 'Origin: Wayscriber\nSuite: stable\n'
                          """;

        var repoScript = $$"""
                           #!/bin/sh
                           printf 'createrepo_c %s\n' "$*" >> '{{logPath}}'
                           if [ {{createRepoExitCode}} -ne 0 ]; then
                               printf 'createrepo_c failed\n' >&2
                               exit {{createRepoExitCode}}
                           fi
                           mkdir -p "$2/repodata"
                           printf '<repomd/>\n' > "$2/repodata/repomd.xml"
                           """;

        PackagingFixtures.WriteExecutable( Path.Combine( bin, "apt-ftparchive" ), aptScript );
        PackagingFixtures.WriteExecutable( Path.Combine( bin, "createrepo_c" ), repoScript );
    }

    private static void WriteRpmStubs( string bin, string logPath, string rpmVersion, string macrosCapture, int exitCode )
    {
        var rpmScript = $"""
                         #!/bin/sh
                         printf 'RPM version {rpmVersion}\n'
                         """;

        var rpmsignScript = $$"""
                              #!/bin/sh
                              printf 'rpmsign %s\n' "$*" >> '{{logPath}}'
                              cp "$HOME/.rpmmacros" '{{macrosCapture}}'
                              exit {{exitCode}}
                              """;

        PackagingFixtures.WriteExecutable( Path.Combine( bin, "rpm" ), rpmScript );
        PackagingFixtures.WriteExecutable( Path.Combine( bin, "rpmsign" ), rpmsignScript );
    }

    private static async Task<(string KeyBase64, string KeyId)> GenerateEphemeralKeyAsync( string root, string passphrase )
    {
        var gpgHome = PackagingSecrets.CreatePrivateDirectory( Path.Combine( root, "gen-gpg" ) );
        var environment = PackagingSecrets.CurrentEnvironment( );
        environment["GNUPGHOME"] = gpgHome;

        List<string> genArgs = ["--batch", "--pinentry-mode", "loopback"];
        if ( passphrase.Length > 0 )
        {
            var passFile = Path.Combine( root, "gen-pass" );
            PackagingSecrets.WriteSecretFile( passFile, PackagingSecrets.EnsureTrailingNewline( passphrase ) );
            genArgs.AddRange( ["--passphrase-file", passFile] );
        }
        else
        {
            genArgs.AddRange( ["--passphrase", ""] );
        }

        genArgs.AddRange( ["--quick-gen-key", "Wayscriber Test <test@example.invalid>", "ed25519", "sign", "1d"] );

        var generated = await ToolProcess.Run( "gpg", genArgs, environment: environment );
        Assert.True( generated.ExitCode == 0, generated.Error );

        var listed = await ToolProcess.Run( "gpg", ["--batch", "--list-secret-keys", "--with-colons"], environment: environment );
        Assert.True( listed.ExitCode == 0, listed.Error );

        var secLine = listed.Output
            .Split( '\n' )
            .First( line => line.StartsWith( "sec:", StringComparison.Ordinal ) );

        var keyId = secLine.Split( ':' )[4];
        var exportedKey = Path.Combine( root, "exported-secret.gpg" );
        List<string> exportArgs = ["--batch", "--pinentry-mode", "loopback"];
        if ( passphrase.Length > 0 )
        {
            exportArgs.AddRange( ["--passphrase-file", Path.Combine( root, "gen-pass" )] );
        }

        exportArgs.AddRange( ["--export-secret-keys", "--armor", "-o", exportedKey, keyId] );

        var exported = await ToolProcess.Run( "gpg", exportArgs, environment: environment );
        Assert.True( exported.ExitCode == 0, exported.Error );

        return (Convert.ToBase64String( File.ReadAllBytes( exportedKey ) ), keyId);
    }

    private static Dictionary<string, string> WithPath( string bin, bool removeGpgVars )
    {
        var environment = PackagingSecrets.CurrentEnvironment( );
        environment["PATH"] = bin + Path.PathSeparator + environment.GetValueOrDefault( "PATH", "" );
        if ( removeGpgVars )
        {
            environment.Remove( "PACKAGE_REPO_GPG_PRIVATE_KEY_B64" );
            environment.Remove( "PACKAGE_REPO_GPG_PASSPHRASE" );
            environment.Remove( "PACKAGE_REPO_GPG_KEY_ID" );
        }

        return environment;
    }

    private static string DecompressGzip( string path )
    {
        using var file = File.OpenRead( path );
        using var gzip = new GZipStream( file, CompressionMode.Decompress );
        using var reader = new StreamReader( gzip, Encoding.UTF8 );

        return reader.ReadToEnd( );
    }
}
