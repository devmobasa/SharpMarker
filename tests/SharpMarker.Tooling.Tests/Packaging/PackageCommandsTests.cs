using SharpMarker.Tooling;

namespace SharpMarker.Tooling.Tests;

public sealed class PackageCommandsTests
{
    private const string Archive = "wayscriber-v1.2.3-linux-x86_64.tar.gz";

    [Fact]
    [Trait( "Category", "WindowsKnownFailure" )]
    public async Task AurPinsTheRecipeAfterCheckingTheArchiveAgainstItsChecksum( )
    {
        using var folder = new Workspace( );
        var release = WriteRelease( folder );
        var output = Path.Combine( folder.Root, "aur" );

        var exit = await Run( ToolOperation.Aur, "--identity", release.Identity, "--version", PackagingFixtures.Version,
            "--checksums", release.Checksums, "--archive", release.Archive, "--output", output );

        var hash = ReleaseChecksums.Hash( release.Archive );

        Assert.Equal( 0, exit );
        Assert.Contains( $"sha256sums_x86_64=('{hash}')\n", File.ReadAllText( Path.Combine( output, "PKGBUILD" ) ) );
        Assert.Contains( $"\tsha256sums_x86_64 = {hash}\n", File.ReadAllText( Path.Combine( output, ".SRCINFO" ) ) );
    }

    [Fact]
    public async Task AnArchiveThatDiffersFromItsListedChecksumIsRefused( )
    {
        using var folder = new Workspace( );
        var release = WriteRelease( folder );
        var listing = folder.Write( "wrong.txt", $"{new string( '0', 64 )}  {Archive}\n" );

        var error = await Assert.ThrowsAsync<InvalidDataException>( ( ) => Run( ToolOperation.Aur, "--identity", release.Identity, "--version",
            PackagingFixtures.Version, "--checksums", listing, "--archive", release.Archive, "--output", folder.Root ) );

        Assert.Contains( $"{Archive} hashes to {ReleaseChecksums.Hash( release.Archive )}, but checksums.txt lists {new string( '0', 64 )}", error.Message );
    }

    [Fact]
    public async Task AnArchiveAloneCannotPinARecipe( )
    {
        using var folder = new Workspace( );
        var release = WriteRelease( folder );

        await Assert.ThrowsAsync<ArgumentException>( ( ) => Run( ToolOperation.Nix, "--identity", release.Identity, "--version", PackagingFixtures.Version,
            "--archive", release.Archive, "--output", Path.Combine( folder.Root, "package.nix" ) ) );
    }

    [Fact]
    public async Task NixWritesThePinnedRecipeToTheGivenFile( )
    {
        using var folder = new Workspace( );
        var release = WriteRelease( folder );
        var output = Path.Combine( folder.Root, "nix", "package.nix" );

        var exit = await Run( ToolOperation.Nix, "--identity", release.Identity, "--version", PackagingFixtures.Version, "--checksums",
            release.Checksums, "--output", output );

        Assert.Equal( 0, exit );
        Assert.Contains( $"      hash = \"{NixRecipe.SriHash( ReleaseChecksums.Hash( release.Archive ) )}\";\n", File.ReadAllText( output ) );
    }

    [Theory]
    [InlineData( "0" )]
    [InlineData( "-1" )]
    [InlineData( "one" )]
    public async Task APackageReleaseCountsFromOne( string release )
    {
        using var folder = new Workspace( );
        var identity = PackagingFixtures.WriteIdentity( folder, PackagingFixtures.Default );

        await Assert.ThrowsAsync<ArgumentException>( ( ) => Run( ToolOperation.Aur, "--identity", identity, "--version", PackagingFixtures.Version,
            "--release", release, "--output", folder.Root ) );
    }

    [Fact]
    [Trait( "Category", "Linux" )]
    public async Task AReleaseNamesItsTagAndRepositoryAndReadsItsFileNames( )
    {
        using var folder = new Workspace( );
        var text = File.ReadAllText( PackagingFixtures.WriteIdentity( folder, PackagingFixtures.Wayscriber ) );
        var identity = folder.Write( "release.json", text.Replace( "{", "{\"version\":\"1.0.0\",", StringComparison.Ordinal ) );
        string[] release = ["package", "identity", "--identity", identity];

        var printed = await ToolCliTests.Run( [.. release, "--tag", "v1.0.0", "--repository", "devmobasa/wayscriber"] );
        var otherTag = await ToolCliTests.Run( [.. release, "--tag", "v1.0.1"] );
        var otherRepository = await ToolCliTests.Run( [.. release, "--repository", "devmobasa/sharpmarker-next"] );

        Assert.True( printed.ExitCode == 0, printed.Error );
        Assert.Contains( "\nlinuxArchive=wayscriber-v1.0.0-linux-x86_64.tar.gz\n", printed.Output );
        Assert.Contains( "\nwindowsArchive=wayscriber-v1.0.0-windows-x64.zip\n" +
                         "windowsInstaller=wayscriber-v1.0.0-windows-x64-setup.exe\n" +
                         "windowsFolder=wayscriber-v1.0.0-windows-x64\n", printed.Output );
        Assert.Contains( "\nhomebrewTap=devmobasa/homebrew-tap\nhomebrewCask=packaging/homebrew/wayscriber.rb\n", printed.Output );
        Assert.Equal( 2, otherTag.ExitCode );
        Assert.Contains( "v1.0.1 does not match the release version 1.0.0", otherTag.Error );
        Assert.Equal( 2, otherRepository.ExitCode );
        Assert.Contains( "devmobasa/sharpmarker-next does not publish https://github.com/devmobasa/wayscriber/releases", otherRepository.Error );
    }

    [Fact]
    [Trait( "Category", "Linux" )]
    public async Task AReleaseOfOneZeroOnThisProjectsOwnPageIsRefused( )
    {
        using var folder = new Workspace( );
        var ownPage = PackagingFixtures.Wayscriber with { Releases = "https://github.com/devmobasa/sharpmarker-next/releases" };
        var text = File.ReadAllText( PackagingFixtures.WriteIdentity( folder, ownPage ) );
        var identity = folder.Write( "release.json", text.Replace( "{", "{\"version\":\"1.0.0\",", StringComparison.Ordinal ) );

        var result = await ToolCliTests.Run( "package", "identity", "--identity", identity, "--tag", "v1.0.0" );

        Assert.Equal( 2, result.ExitCode );
        Assert.Contains( "wayscriber 1.0.0 must read https://github.com/devmobasa/wayscriber/releases", result.Error );
    }

    private sealed record Release( string Identity, string Archive, string Checksums );

    private static Release WriteRelease( Workspace folder )
    {
        var identity = PackagingFixtures.Default;
        var archive = Path.Combine( folder.Root, Archive );
        var top = ReleaseArchive.TopDirectory( identity, PackagingFixtures.Version, ReleaseArchive.X8664 );
        PackagingFixtures.WriteArchive( archive, top, PackagingFixtures.Contract( identity ) );

        var checksums = folder.Write( "checksums.txt", $"{ReleaseChecksums.Hash( archive )}  {Archive}\n" );

        return new Release( PackagingFixtures.WriteIdentity( folder, identity ), archive, checksums );
    }

    private static Task<int> Run( ToolOperation operation, params string[] arguments )
    {
        var invocation = new ToolInvocation( ToolCommand.Package, operation );

        return PackageCommands.Run( operation, CliCommands.Options( invocation, arguments ) );
    }
}
