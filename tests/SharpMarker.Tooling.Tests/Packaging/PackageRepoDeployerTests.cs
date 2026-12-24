using SharpMarker.Tooling;

namespace SharpMarker.Tooling.Tests;

[Trait( "Category", "Linux" )]
public sealed class PackageRepoDeployerTests
{
    private const string DummyKey = "test-ssh-private-key-material";

    private const string DummyKnownHosts = "repos.example.invalid ssh-ed25519 AAAAC3NzaC1lZDI1NTE5AAAAITEST";

    [Fact]
    public async Task FailsWhenAptOrRpmDirectoryIsMissing( )
    {
        using var folder = new Workspace( );
        var input = Directory.CreateDirectory( Path.Combine( folder.Root, "repos" ) ).FullName;
        Directory.CreateDirectory( Path.Combine( input, "apt" ) );
        var environment = ValidEnvironment( folder.Root );

        await Assert.ThrowsAsync<DirectoryNotFoundException>( ( ) => PackageRepoDeployer.Deploy( input, environment ) );
    }

    [Theory]
    [InlineData( "PACKAGE_REPO_REMOTE_HOST" )]
    [InlineData( "PACKAGE_REPO_REMOTE_PATH" )]
    [InlineData( "PACKAGE_REPO_REMOTE_USER" )]
    [InlineData( "PACKAGE_REPO_SSH_KEY" )]
    public async Task FailsWhenRequiredEnvironmentVariableIsMissing( string variable )
    {
        using var folder = new Workspace( );
        var input = CreateRepoTree( folder );
        var environment = ValidEnvironment( folder.Root );
        environment.Remove( variable );

        var error = await Assert.ThrowsAsync<InvalidOperationException>( ( ) => PackageRepoDeployer.Deploy( input, environment ) );

        Assert.Contains( variable, error.Message );
    }

    [Fact]
    public async Task FailsWhenAptOrRpmTreeIsIncompleteOrUnsignedBeforeRunningSshOrRsync( )
    {
        string[] removals =
        [
            "apt/pool/main/w/wayscriber/wayscriber_1.2.3-1_amd64.deb",
            "apt/dists/stable/main/binary-amd64/Packages",
            "apt/dists/stable/main/binary-amd64/Packages.gz",
            "apt/dists/stable/Release",
            "apt/dists/stable/InRelease",
            "apt/dists/stable/Release.gpg",
            "apt/WAYSCRIBER-GPG-KEY.asc",
            "apt/WAYSCRIBER-GPG-KEY.gpg",
            "rpm/wayscriber-1.2.3-1.x86_64.rpm",
            "rpm/repodata/repomd.xml",
            "rpm/repodata/repomd.xml.asc",
            "rpm/RPM-GPG-KEY-wayscriber.asc",
            "rpm/RPM-GPG-KEY-wayscriber"
        ];

        foreach ( var removal in removals )
        {
            using var folder = new Workspace( );
            var input = CreateRepoTree( folder );
            File.Delete( Path.Combine( input, removal ) );
            var bin = Path.Combine( folder.Root, "bin" );
            var logPath = Path.Combine( folder.Root, "deploy.log" );
            WriteStubs( bin, logPath, Path.Combine( folder.Root, "key-path.txt" ) );
            var environment = ValidEnvironment( bin );

            await Assert.ThrowsAsync<InvalidDataException>( ( ) => PackageRepoDeployer.Deploy( input, environment ) );
            Assert.False( File.Exists( logPath ), $"Expected no ssh/rsync calls when {removal} is missing." );
        }
    }

    [Fact]
    public async Task FailsWhenRequiredFileIsEmptyBeforeRunningSshOrRsync( )
    {
        using var folder = new Workspace( );
        var input = CreateRepoTree( folder );
        File.WriteAllText( Path.Combine( input, "apt/dists/stable/InRelease" ), "" );
        var bin = Path.Combine( folder.Root, "bin" );
        var logPath = Path.Combine( folder.Root, "deploy.log" );
        WriteStubs( bin, logPath, Path.Combine( folder.Root, "key-path.txt" ) );
        var environment = ValidEnvironment( bin );

        await Assert.ThrowsAsync<InvalidDataException>( ( ) => PackageRepoDeployer.Deploy( input, environment ) );
        Assert.False( File.Exists( logPath ) );
    }

    [Theory]
    [InlineData( "PACKAGE_REPO_REMOTE_HOST", "host;rm -rf /" )]
    [InlineData( "PACKAGE_REPO_REMOTE_HOST", "-oProxyCommand=evil" )]
    [InlineData( "PACKAGE_REPO_REMOTE_HOST", "host<>" )]
    [InlineData( "PACKAGE_REPO_REMOTE_HOST", "host*" )]
    [InlineData( "PACKAGE_REPO_REMOTE_HOST", "host?" )]
    [InlineData( "PACKAGE_REPO_REMOTE_HOST", "host\n" )]
    [InlineData( "PACKAGE_REPO_REMOTE_USER", "user name" )]
    [InlineData( "PACKAGE_REPO_REMOTE_USER", "-admin" )]
    [InlineData( "PACKAGE_REPO_REMOTE_USER", "user(test)" )]
    [InlineData( "PACKAGE_REPO_REMOTE_PATH", "/srv/$(id)" )]
    [InlineData( "PACKAGE_REPO_REMOTE_PATH", "-/srv/repos" )]
    [InlineData( "PACKAGE_REPO_REMOTE_PATH", "/srv/repos*" )]
    [InlineData( "PACKAGE_REPO_REMOTE_PATH", "/srv/../etc" )]
    [InlineData( "PACKAGE_REPO_REMOTE_PATH", "/srv/repos\n" )]
    public async Task FailsOnUnsafeRemoteValues( string variable, string value )
    {
        using var folder = new Workspace( );
        var input = CreateRepoTree( folder );
        var environment = ValidEnvironment( folder.Root );
        environment[variable] = value;

        await Assert.ThrowsAsync<ArgumentException>( ( ) => PackageRepoDeployer.Deploy( input, environment ) );
    }

    [Fact]
    public async Task DeploysAptAndRpmWithProvidedKnownHostsAndPrivateTempCleanup( )
    {
        using var folder = new Workspace( );
        var input = CreateRepoTree( folder );
        var bin = Path.Combine( folder.Root, "bin" );
        var logPath = Path.Combine( folder.Root, "deploy.log" );
        var keyCapture = Path.Combine( folder.Root, "key-path.txt" );
        WriteStubs( bin, logPath, keyCapture );

        var environment = ValidEnvironment( bin );
        environment["PACKAGE_REPO_SSH_KNOWN_HOSTS"] = DummyKnownHosts;
        environment["PACKAGE_REPO_REMOTE_PATH"] = "/srv/repos/";

        await PackageRepoDeployer.Deploy( input, environment );

        var log = File.ReadAllText( logPath );
        var capturedKeyPath = File.ReadAllText( keyCapture ).Trim( );
        var tempRoot = Path.GetDirectoryName( capturedKeyPath );

        Assert.Contains( "ssh_mode=600", log );
        Assert.Contains( "known_hosts_mode=600", log );
        Assert.Contains( "-o IdentitiesOnly=yes -o BatchMode=yes -o StrictHostKeyChecking=yes", log );
        Assert.Contains( "deployer@repos.example.invalid mkdir -p /srv/repos/apt /srv/repos/rpm", log );
        Assert.Contains( "rsync -rlvz --omit-dir-times --delete --no-perms --no-owner --no-group -e ssh -i ", log );
        Assert.Contains( $"{Path.Combine( input, "apt" )}/ deployer@repos.example.invalid:/srv/repos/apt/", log );
        Assert.Contains( $"{Path.Combine( input, "rpm" )}/ deployer@repos.example.invalid:/srv/repos/rpm/", log );
        Assert.DoesNotContain( "ssh-keyscan", log );
        Assert.NotNull( tempRoot );
        Assert.False( Directory.Exists( tempRoot ), "Expected temporary directory to be cleaned up." );
    }

    [Fact]
    public async Task FallsBackToSshKeyscanWhenKnownHostsIsUnset( )
    {
        using var folder = new Workspace( );
        var input = CreateRepoTree( folder );
        var bin = Path.Combine( folder.Root, "bin" );
        var logPath = Path.Combine( folder.Root, "deploy.log" );
        var keyCapture = Path.Combine( folder.Root, "key-path.txt" );
        WriteStubs( bin, logPath, keyCapture );

        var environment = ValidEnvironment( bin );
        environment.Remove( "PACKAGE_REPO_SSH_KNOWN_HOSTS" );

        await PackageRepoDeployer.Deploy( input, environment );

        var log = File.ReadAllText( logPath );
        Assert.Contains( "ssh-keyscan -H repos.example.invalid", log );
        Assert.Contains( "known_hosts_mode=600", log );
    }

    private static string CreateRepoTree( Workspace folder )
    {
        var input = Path.Combine( folder.Root, "repos" );
        WriteFile( Path.Combine( input, "apt/pool/main/w/wayscriber/wayscriber_1.2.3-1_amd64.deb" ), "deb" );
        WriteFile( Path.Combine( input, "apt/dists/stable/main/binary-amd64/Packages" ), "Package: wayscriber\n" );
        WriteFile( Path.Combine( input, "apt/dists/stable/main/binary-amd64/Packages.gz" ), "gzip" );
        WriteFile( Path.Combine( input, "apt/dists/stable/Release" ), "Suite: stable\n" );
        WriteFile( Path.Combine( input, "apt/dists/stable/InRelease" ), "-----BEGIN PGP SIGNED MESSAGE-----\n" );
        WriteFile( Path.Combine( input, "apt/dists/stable/Release.gpg" ), "-----BEGIN PGP SIGNATURE-----\n" );
        WriteFile( Path.Combine( input, "apt/WAYSCRIBER-GPG-KEY.asc" ), "-----BEGIN PGP PUBLIC KEY BLOCK-----\n" );
        WriteFile( Path.Combine( input, "apt/WAYSCRIBER-GPG-KEY.gpg" ), "gpg-bytes" );
        WriteFile( Path.Combine( input, "rpm/wayscriber-1.2.3-1.x86_64.rpm" ), "rpm" );
        WriteFile( Path.Combine( input, "rpm/repodata/repomd.xml" ), "<repomd/>\n" );
        WriteFile( Path.Combine( input, "rpm/repodata/repomd.xml.asc" ), "-----BEGIN PGP SIGNATURE-----\n" );
        WriteFile( Path.Combine( input, "rpm/RPM-GPG-KEY-wayscriber.asc" ), "-----BEGIN PGP PUBLIC KEY BLOCK-----\n" );
        WriteFile( Path.Combine( input, "rpm/RPM-GPG-KEY-wayscriber" ), "-----BEGIN PGP PUBLIC KEY BLOCK-----\n" );

        return input;
    }

    private static void WriteFile( string path, string content )
    {
        Directory.CreateDirectory( Path.GetDirectoryName( path )! );
        File.WriteAllText( path, content );
    }

    private static Dictionary<string, string> ValidEnvironment( string bin )
    {
        var environment = PackagingSecrets.CurrentEnvironment( );
        environment["PATH"] = bin + Path.PathSeparator + environment.GetValueOrDefault( "PATH", "" );
        environment["PACKAGE_REPO_REMOTE_HOST"] = "repos.example.invalid";
        environment["PACKAGE_REPO_REMOTE_PATH"] = "/srv/repos";
        environment["PACKAGE_REPO_REMOTE_USER"] = "deployer";
        environment["PACKAGE_REPO_SSH_KEY"] = DummyKey;

        return environment;
    }

    private static void WriteStubs( string bin, string logPath, string keyCapture )
    {
        var sshScript = $$"""
                          #!/bin/sh
                          printf 'ssh %s\n' "$*" >> '{{logPath}}'
                          key=""
                          known=""
                          while [ $# -gt 0 ]; do
                              case "$1" in
                                  -i)
                                      key="$2"
                                      shift 2
                                      ;;
                                  UserKnownHostsFile=*)
                                      known="${1#UserKnownHostsFile=}"
                                      shift
                                      ;;
                                  *)
                                      shift
                                      ;;
                              esac
                          done
                          printf '%s\n' "$key" > '{{keyCapture}}'
                          printf 'ssh_mode=%s\n' "$(stat -c '%a' "$key")" >> '{{logPath}}'
                          printf 'known_hosts_mode=%s\n' "$(stat -c '%a' "$known")" >> '{{logPath}}'
                          """;

        var rsyncScript = $$"""
                            #!/bin/sh
                            printf 'rsync %s\n' "$*" >> '{{logPath}}'
                            """;

        var keyscanScript = $$"""
                              #!/bin/sh
                              printf 'ssh-keyscan %s\n' "$*" >> '{{logPath}}'
                              printf '%s\n' '{{DummyKnownHosts}}'
                              """;

        PackagingFixtures.WriteExecutable( Path.Combine( bin, "ssh" ), sshScript );
        PackagingFixtures.WriteExecutable( Path.Combine( bin, "rsync" ), rsyncScript );
        PackagingFixtures.WriteExecutable( Path.Combine( bin, "ssh-keyscan" ), keyscanScript );
    }
}
