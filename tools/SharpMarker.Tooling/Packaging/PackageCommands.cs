using System.Globalization;
using System.Text.Json;

namespace SharpMarker.Tooling;

/// <summary>
/// The packaging channels of <c>smtool package</c>: <c>identity</c> prints the release identity, <c>aur</c> and <c>nix</c> render the
/// AUR <c>-bin</c> recipe and the Nix recipe for a version from the release's checksums (checking the archive they point at when it is
/// given), <c>homebrew</c> renders the cask of the macOS archive, and <c>aur-check</c> checks a rendered AUR recipe against its rendering,
/// <c>makepkg --printsrcinfo</c> and the checksums.
/// Unpinned renderings, without checksums, are the committed templates. <c>archive</c>, <c>deb</c> and <c>rpm</c> build the release files
/// themselves (<see cref="PackageBuildCommands"/>), and <c>install-test</c> installs them on clean distributions in containers.
/// </summary>
public static class PackageCommands
{
    /// <summary>The release's checksums.txt and, when given, the archive it lists.</summary>
    private sealed record Published( ReleaseChecksums Checksums, string? Archive );

    public static async Task<int> Run( ToolOperation operation, CommandArguments options )
    {
        switch ( operation )
        {
            case ToolOperation.Identity:
                return Identity( options );
            case ToolOperation.Aur:
                return Aur( options );
            case ToolOperation.AurCheck:
                return await AurCheck( options )
                    .ConfigureAwait( false );
            case ToolOperation.AurPush:
                return await AurPublisher
                    .Run( options )
                    .ConfigureAwait( false );
            case ToolOperation.Nix:
                return Nix( options );
            case ToolOperation.Homebrew:
                return Homebrew( options );
            case ToolOperation.Sums:
                return Sums( options );
            case ToolOperation.Notes:
                return Notes( options );
            case ToolOperation.Archive:
                return await PackageBuildCommands
                    .Archive( options )
                    .ConfigureAwait( false );
            case ToolOperation.Deb:
                return await PackageBuildCommands
                    .Package( options, ReleaseManifest.DebianKind )
                    .ConfigureAwait( false );
            case ToolOperation.Rpm:
                return await PackageBuildCommands
                    .Package( options, ReleaseManifest.RpmKind )
                    .ConfigureAwait( false );
            case ToolOperation.Repos:
                return await PackageRepoBuilder
                    .Run( options )
                    .ConfigureAwait( false );
            case ToolOperation.DeployRepos:
                return await PackageRepoDeployer
                    .Run( options )
                    .ConfigureAwait( false );
            case ToolOperation.InstallTest:
                return await PackageInstallTest
                    .Run( options )
                    .ConfigureAwait( false );
        }

        throw new ArgumentException( "Unknown package command: " + operation );
    }

    /// <summary>
    /// One <c>key=value</c> line per identity name, the version and the release's file names, which a workflow can append to its step
    /// outputs. A release names its tag and repository, which must be <c>v</c> and the version, and the identity's release page.
    /// </summary>
    private static int Identity( CommandArguments options )
    {
        var identity = PackageIdentity.Load( options.Require( PackageOptions.Identity ) );
        var version = identity.ReleaseVersion( Root( options ) );
        RequireRelease( identity, version, options.Optional( PackageOptions.Tag ), options.Optional( PackageOptions.Repository ) );
        foreach ( var (key, value) in identity.Fields( ) )
        {
            Console.WriteLine( JsonNamingPolicy.CamelCase.ConvertName( key ) + "=" + value );
        }

        Console.WriteLine( LocalNames.VersionKey + "=" + version );
        Console.WriteLine( LocalNames.LinuxArchiveKey + "=" + ReleaseArchive.FileName( identity, version, ReleaseArchive.X8664 ) );
        Console.WriteLine( LocalNames.WindowsArchiveKey + "=" + ReleaseAssets.WindowsArchive( identity, version ) );
        Console.WriteLine( LocalNames.WindowsInstallerKey + "=" + ReleaseAssets.WindowsInstaller( identity, version ) );
        Console.WriteLine( LocalNames.WindowsFolderKey + "=" + ReleaseAssets.WindowsFolder( identity, version ) );
        Console.WriteLine( LocalNames.HomebrewTapKey + "=" + HomebrewCask.TapRepository( identity ) );
        Console.WriteLine( LocalNames.HomebrewCaskKey + "=" + HomebrewCask.DefaultPath( identity ) );

        return 0;
    }

    /// <summary>A release's tag is <c>v</c> and its version, and it is published on the identity's release page.</summary>
    private static void RequireRelease( PackageIdentity identity, string version, string? tag, string? repository )
    {
        if ( tag is not null && tag != LocalNames.TagPrefix + version )
        {
            throw new ArgumentException( $"{tag} does not match the release version {version} (the identity's version, else SharpMarkerProductVersion)." );
        }

        if ( repository is not null && identity.Releases != $"{LocalNames.GitHub}{repository}{LocalNames.ReleasesPath}" )
        {
            throw new ArgumentException( $"{repository} does not publish {identity.Releases}, which every recipe and the update check name." );
        }

        var feed = identity
            .FeedProblems( version )
            .ToArray( );

        if ( tag is not null && feed.Length > 0 )
        {
            throw new ArgumentException( string.Join( '\n', feed ) );
        }
    }

    /// <summary>Writes SHA256SUMS over every file of the release in the input folder, after checking the folder holds exactly them.</summary>
    private static int Sums( CommandArguments options )
    {
        var identity = PackageIdentity.Load( options.Require( PackageOptions.Identity ) );
        var version = Version( options, identity );
        var path = ReleaseSums.Write( options.Require( PackageOptions.Input ), identity, version );

        Console.WriteLine( $"Wrote {path}" );

        return 0;
    }

    private static int Notes( CommandArguments options )
    {
        var identity = PackageIdentity.Load( options.Require( PackageOptions.Identity ) );
        var version = Version( options, identity );
        var text = ReleaseNotes.Render( identity, version, options.Require( PackageOptions.Input ), options.Has( PackageOptions.WindowsSigned ) );
        var output = Path.GetFullPath( options.Require( CliOptions.Output ) );

        File.WriteAllText( output, text );
        Console.WriteLine( $"Wrote the release notes to {output}" );

        return 0;
    }

    private static int Aur( CommandArguments options )
    {
        var identity = PackageIdentity.Load( options.Require( PackageOptions.Identity ) );
        var version = Version( options, identity );
        var recipe = new AurRecipe( identity, version, Release( options ), Sources( options, identity, version ) );
        var output = options.Require( CliOptions.Output );

        Directory.CreateDirectory( output );
        File.WriteAllText( Path.Combine( output, AurRecipe.BuildFileName ), recipe.BuildFile( ) );
        File.WriteAllText( Path.Combine( output, AurRecipe.SourceInfoFileName ), recipe.SourceInfo( ) );

        Console.WriteLine( $"Wrote {recipe.Name} {recipe.Version}-{recipe.Release} to {output}" );

        return 0;
    }

    private static async Task<int> AurCheck( CommandArguments options )
    {
        var identity = PackageIdentity.Load( options.Require( PackageOptions.Identity ) );
        var folder = options.Require( PackageOptions.Input );
        var buildFile = File.ReadAllText( Path.Combine( folder, AurRecipe.BuildFileName ) );
        var sourceInfo = File.ReadAllText( Path.Combine( folder, AurRecipe.SourceInfoFileName ) );
        var recipe = AurRecipe.Parse( identity, buildFile );

        var printed = await PrintedSourceInfoProblems( folder, sourceInfo )
            .ConfigureAwait( false );

        var problems = recipe
            .Problems( buildFile, sourceInfo )
            .ToList( );

        problems.AddRange( printed );
        problems.AddRange( ReleaseProblems( ReadPublished( options ), recipe ) );

        foreach ( var problem in problems )
        {
            Console.Error.WriteLine( "FAIL " + problem );
        }

        if ( problems.Count > 0 )
        {
            return 1;
        }

        Console.WriteLine( $"PASS {recipe.Name} {recipe.Version}-{recipe.Release}: rendering, makepkg --printsrcinfo, relations" );

        return 0;
    }

    private static int Nix( CommandArguments options )
    {
        var identity = PackageIdentity.Load( options.Require( PackageOptions.Identity ) );
        var version = Version( options, identity );
        var recipe = new NixRecipe( identity, version, Sources( options, identity, version ) );
        var output = Path.GetFullPath( options.Require( CliOptions.Output ) );

        Directory.CreateDirectory( Path.GetDirectoryName( output )! );
        File.WriteAllText( output, recipe.Text( ) );

        Console.WriteLine( $"Wrote the Nix recipe for {identity.Package}-bin {version} to {output}" );

        return 0;
    }

    /// <summary>The cask of the release's macOS archive that the checksums list, or the unpinned cask without them.</summary>
    private static int Homebrew( CommandArguments options )
    {
        var identity = PackageIdentity.Load( options.Require( PackageOptions.Identity ) );
        var version = Version( options, identity );
        var listing = options.Optional( PackageOptions.Checksums );
        var cask = listing is null
            ? HomebrewCask.Unpinned( identity, version )
            : HomebrewCask.Pinned( ReleaseChecksums.Load( listing ), identity, version );

        var output = Path.GetFullPath( options.Require( CliOptions.Output ) );

        Directory.CreateDirectory( Path.GetDirectoryName( output )! );
        File.WriteAllText( output, cask.Text( ) );

        Console.WriteLine( $"Wrote the Homebrew cask {cask.Name} {version} to {output}" );

        return 0;
    }

    /// <summary>Unpinned without checksums; otherwise every archive checksums.txt lists, after checking the archive when it is given.</summary>
    private static IReadOnlyList<ArchiveSource> Sources( CommandArguments options, PackageIdentity identity, string version )
    {
        var published = ReadPublished( options );
        if ( published is null )
        {
            return ArchiveSource.Unpinned;
        }

        if ( published.Archive is not null )
        {
            RequireArchive( published.Archive, identity, version, published.Checksums );
        }

        return ArchiveSource.Pinned( published.Checksums, identity, version );
    }

    /// <summary>The release files the options name, or null without checksums. An archive alone cannot pin a recipe.</summary>
    private static Published? ReadPublished( CommandArguments options )
    {
        var listing = options.Optional( PackageOptions.Checksums );
        var archive = options.Optional( PackageOptions.Archive );
        if ( listing is null && archive is not null )
        {
            throw new ArgumentException( PackageOptions.Archive + " needs " + PackageOptions.Checksums + ", which pins the recipe." );
        }

        if ( listing is null )
        {
            return null;
        }

        return new Published( ReleaseChecksums.Load( listing ), archive );
    }

    private static IEnumerable<string> ReleaseProblems( Published? published, AurRecipe recipe )
    {
        if ( published is null )
        {
            return [];
        }

        var problems = recipe
            .ChecksumProblems( published.Checksums )
            .ToList( );

        if ( published.Archive is not null )
        {
            problems.AddRange( ArchiveProblems( published.Archive, recipe.Identity, recipe.Version, published.Checksums ) );
        }

        return problems;
    }

    private static void RequireArchive( string archive, PackageIdentity identity, string version, ReleaseChecksums checksums )
    {
        var problems = ArchiveProblems( archive, identity, version, checksums );
        if ( problems.Count > 0 )
        {
            throw new InvalidDataException( "The release archive does not meet the packaging contract:\n" + string.Join( '\n', problems ) );
        }
    }

    /// <summary>The archive is one of this release's, checksums.txt lists its real hash, and its layout meets the contract.</summary>
    private static List<string> ArchiveProblems( string archive, PackageIdentity identity, string version, ReleaseChecksums checksums )
    {
        var name = Path.GetFileName( archive );
        var architecture = ReleaseArchive.ArchitectureOf( identity, version, name );
        if ( architecture is null )
        {
            return [$"{name} is not a {identity.Package} {version} release archive name"];
        }

        var problems = ReleaseArchiveLayout
            .Problems( archive, identity, version, architecture )
            .ToList( );

        var listed = checksums.Find( name );
        var actual = ReleaseChecksums.Hash( archive );
        if ( listed != actual )
        {
            problems.Add( $"{name} hashes to {actual}, but {ReleaseArchive.ChecksumsFile} lists {listed ?? "nothing"}" );
        }

        return problems;
    }

    /// <summary>makepkg itself agrees with the rendered .SRCINFO. It only reads the PKGBUILD here; it builds and installs nothing.</summary>
    private static async Task<IReadOnlyList<string>> PrintedSourceInfoProblems( string folder, string sourceInfo )
    {
        var printed = await ToolProcess
            .Run( LocalNames.Makepkg, ["--printsrcinfo"], folder )
            .ConfigureAwait( false );

        if ( printed.ExitCode != 0 )
        {
            return [$"makepkg --printsrcinfo exited {printed.ExitCode}: {printed.Error.Trim( )}"];
        }

        return printed.Output == sourceInfo ? [] : [$"{AurRecipe.SourceInfoFileName} differs from `makepkg --printsrcinfo`"];
    }

    internal static string Root( CommandArguments options ) => options.Optional( CliOptions.Root ) ?? Environment.CurrentDirectory;

    /// <summary>The version <c>--version</c> names, else the identity's release version.</summary>
    internal static string Version( CommandArguments options, PackageIdentity identity )
    {
        var version = options.Optional( CliOptions.Version ) ?? identity.ReleaseVersion( Root( options ) );

        return PackageIdentity.RequireVersion( version );
    }

    internal static int Release( CommandArguments options )
    {
        var text = options.Optional( PackageOptions.Release );
        if ( text is null )
        {
            return AurRecipe.FirstRelease;
        }

        if ( !TryParseRelease( text, out var release ) )
        {
            throw new ArgumentException( PackageOptions.Release + " takes a package release from 1: " + text );
        }

        return release;
    }

    private static bool TryParseRelease( string text, out int release ) =>
        int.TryParse( text, NumberStyles.None, CultureInfo.InvariantCulture, out release ) && release >= AurRecipe.FirstRelease;
}

file static class LocalNames
{
    internal const string Makepkg = "makepkg";

    internal const string VersionKey = "version";

    internal const string LinuxArchiveKey = "linuxArchive";

    internal const string WindowsArchiveKey = "windowsArchive";

    internal const string WindowsInstallerKey = "windowsInstaller";

    internal const string WindowsFolderKey = "windowsFolder";

    internal const string HomebrewTapKey = "homebrewTap";

    internal const string HomebrewCaskKey = "homebrewCask";

    internal const string TagPrefix = "v";

    internal const string GitHub = "https://github.com/";

    internal const string ReleasesPath = "/releases";
}
