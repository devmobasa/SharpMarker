namespace SharpMarker.Tooling;

/// <summary>A clean distribution the install test uses: its public base image, the local name it is kept under, and its package kind.</summary>
public sealed record TestDistribution( string Name, string Upstream, string Image, string Kind );

/// <summary>
/// <c>smtool package install-test</c>: installs a release's deb on Ubuntu and Debian and its rpm on Fedora, each in a throwaway
/// container with no .NET, and runs <c>packaging/checks/install-check.sh</c> there. The release workflow runs it before it creates the
/// draft; it is not part of the test lane, because it needs a container runtime and the distributions' package mirrors. Containers are
/// named <c>sm-compositor-pkg-*</c> and removed; base images are kept as <c>localhost/sharpmarker-compositor-pkg-*</c>, and an upstream
/// tag this command pulled is removed again.
/// </summary>
public static class PackageInstallTest
{
    public const string CheckScript = "packaging/checks/install-check.sh";

    public const string ContainerPrefix = "sm-compositor-pkg-";

    public const string ImagePrefix = "localhost/sharpmarker-compositor-pkg-";

    private const string AllDistributions = "all";

    private const string ReleaseMount = "/release";

    private const string ScriptMount = "/check/install-check.sh";

    private static readonly TimeSpan CheckTimeout = TimeSpan.FromMinutes( 30 );

    private static readonly TimeSpan PullTimeout = TimeSpan.FromMinutes( 10 );

    public static IReadOnlyList<TestDistribution> Distributions { get; } =
    [
        new( "ubuntu", "docker.io/library/ubuntu:24.04", ImagePrefix + "ubuntu:24.04", ReleaseManifest.DebianKind ),
        new( "debian-13", "docker.io/library/debian:13", ImagePrefix + "debian:13", ReleaseManifest.DebianKind ),
        new( "ubuntu-26.04", "docker.io/library/ubuntu:26.04", ImagePrefix + "ubuntu:26.04", ReleaseManifest.DebianKind ),
        new( "fedora", "registry.fedoraproject.org/fedora:45", ImagePrefix + "fedora:45", ReleaseManifest.RpmKind )
    ];

    public static async Task<int> Run( CommandArguments options )
    {
        var identity = PackageIdentity.Load( options.Require( PackageOptions.Identity ) );
        var version = PackageCommands.Version( options, identity );
        var input = Path.GetFullPath( options.Require( PackageOptions.Input ) );
        var script = Path.GetFullPath( Path.Combine( PackageCommands.Root( options ), CheckScript ) );
        var selected = Selected( options.Optional( PackageOptions.Distribution ) ?? AllDistributions );
        var manifest = ReleaseManifest.Load( Path.Combine( input, ReleaseArchive.ManifestFile ) );
        if ( !manifest.IsFor( identity, version ) )
        {
            throw new InvalidDataException( $"{input} holds {manifest.Identity.Package} {manifest.Version}, not {identity.Package} {version}." );
        }

        RequireChecksums( input );

        var runtime = await ContainerRuntime( )
            .ConfigureAwait( false );

        var failed = 0;
        foreach ( var distribution in selected )
        {
            var passed = await Check( runtime, distribution, manifest, input, script )
                .ConfigureAwait( false );

            failed += passed ? 0 : 1;
        }

        return failed == 0 ? 0 : 1;
    }

    /// <summary>The environment the check script reads, from the identity and the release files of the distribution's kind.</summary>
    public static IReadOnlyDictionary<string, string> CheckEnvironment( ReleaseManifest manifest, TestDistribution distribution )
    {
        var identity = manifest.Identity;
        var architecture = ReleaseArchive.X8664;
        var package = manifest.Find( distribution.Kind, architecture );

        return new Dictionary<string, string>( StringComparer.Ordinal )
        {
            ["KIND"] = distribution.Kind,
            ["PACKAGE_FILE"] = package.Name,
            ["PACKAGE"] = identity.Package,
            ["BINARY"] = identity.Binary,
            ["CONFIGURATOR"] = identity.ConfiguratorBinary,
            ["SERVICE"] = identity.Service,
            ["DESKTOP_FILE"] = identity.DesktopFile,
            ["CONFIGURATOR_DESKTOP_FILE"] = identity.ConfiguratorDesktopFile,
            ["ICON"] = identity.Icon,
            ["CONFIGURATOR_ICON"] = identity.ConfiguratorIcon,
            ["VERSION"] = manifest.Version,
            ["LIBRARIES"] = Needs( NeedKind.Loaded ),
            ["PROGRAMS"] = Needs( NeedKind.Program ),
            ["RELATIONS"] = string.Join( ", ", Relations( distribution.Kind ) )
        };
    }

    private static IReadOnlyList<TestDistribution> Selected( string name )
    {
        if ( name == AllDistributions )
        {
            return Distributions;
        }

        var distribution = Distributions.SingleOrDefault( candidate => candidate.Name == name );
        if ( distribution is null )
        {
            throw new ArgumentException( $"{PackageOptions.Distribution} takes {AllDistributions} or one of: " +
                                         string.Join( ", ", Distributions.Select( candidate => candidate.Name ) ) );
        }

        return [distribution];
    }

    /// <summary>The recommended and suggested packages, by their names in the distribution's format.</summary>
    private static IEnumerable<string> Relations( string kind ) => PackageDependencies.Recommended
        .Concat( PackageDependencies.Suggested )
        .Select( row => kind == ReleaseManifest.DebianKind ? row.Debian : row.Rpm );

    private static string Needs( NeedKind kind ) => string.Join( ' ', PackageDependencies.Required
        .Where( row => row.Kind == kind )
        .Select( row => row.Need ) );

    /// <summary>Every file <c>checksums.txt</c> lists is present and matches, as <c>sha256sum --check</c> would find.</summary>
    private static void RequireChecksums( string input )
    {
        var checksums = ReleaseChecksums.Load( Path.Combine( input, ReleaseArchive.ChecksumsFile ) );
        foreach ( var name in checksums.Names )
        {
            if ( ReleaseChecksums.Hash( Path.Combine( input, name ) ) != checksums.Require( name ) )
            {
                throw new InvalidDataException( $"{name} does not match {ReleaseArchive.ChecksumsFile}." );
            }
        }
    }

    private static async Task<string> ContainerRuntime( )
    {
        foreach ( var candidate in new[] { LocalNames.Podman, LocalNames.Docker } )
        {
            var answers = await Answers( candidate )
                .ConfigureAwait( false );

            if ( answers )
            {
                return candidate;
            }
        }

        throw new InvalidOperationException( "The install test needs podman or docker." );
    }

    private static async Task<bool> Answers( string program )
    {
        try
        {
            var result = await ToolProcess
                .Run( program, ["--version"] )
                .ConfigureAwait( false );

            return result.ExitCode == 0;
        }
        catch ( System.ComponentModel.Win32Exception )
        {
            return false;
        }
    }

    private static async Task<bool> Check( string runtime, TestDistribution distribution, ReleaseManifest manifest, string input, string script )
    {
        var container = ContainerPrefix + distribution.Name;
        Console.WriteLine( $"== {distribution.Name}: {distribution.Kind} in {distribution.Image} (container {container})" );

        await PrepareImage( runtime, distribution )
            .ConfigureAwait( false );

        var arguments = new List<string> { "run", "--rm", "--name", container, "-v", $"{input}:{ReleaseMount}:ro", "-v", $"{script}:{ScriptMount}:ro" };
        foreach ( var (name, value) in CheckEnvironment( manifest, distribution ) )
        {
            arguments.AddRange( ["-e", $"{name}={value}"] );
        }

        arguments.AddRange( [distribution.Image, "sh", ScriptMount] );
        try
        {
            var result = await ToolProcess
                .Run( runtime, arguments, timeout: CheckTimeout )
                .ConfigureAwait( false );

            Console.WriteLine( result.Output );
            Console.Error.Write( result.Error );
            Console.WriteLine( $"{(result.ExitCode == 0 ? "PASS" : "FAIL")} {distribution.Name}: exit {result.ExitCode}" );

            return result.ExitCode == 0;
        }
        finally
        {
            await ToolProcess
                .Run( runtime, ["rm", "--force", container] )
                .ConfigureAwait( false );
        }
    }

    /// <summary>
    /// Keeps the distribution's image under its local name. A missing one is tagged from the upstream image, which is pulled first if
    /// it is not here; an upstream tag this command pulled is removed again, so only the local name remains.
    /// </summary>
    private static async Task PrepareImage( string runtime, TestDistribution distribution )
    {
        var present = await HasImage( runtime, distribution.Image )
            .ConfigureAwait( false );

        if ( present )
        {
            return;
        }

        var mustPull = !await HasImage( runtime, distribution.Upstream )
            .ConfigureAwait( false );

        if ( mustPull )
        {
            await Container( runtime, PullTimeout, "pull", distribution.Upstream )
                .ConfigureAwait( false );
        }

        await Container( runtime, PullTimeout, "tag", distribution.Upstream, distribution.Image )
            .ConfigureAwait( false );

        if ( mustPull )
        {
            await Container( runtime, PullTimeout, "rmi", distribution.Upstream )
                .ConfigureAwait( false );
        }
    }

    private static async Task<bool> HasImage( string runtime, string image )
    {
        var result = await ToolProcess
            .Run( runtime, ["image", "inspect", image] )
            .ConfigureAwait( false );

        return result.ExitCode == 0;
    }

    private static async Task Container( string runtime, TimeSpan timeout, params string[] arguments )
    {
        var result = await ToolProcess
            .Run( runtime, arguments, timeout: timeout )
            .ConfigureAwait( false );

        if ( result.ExitCode != 0 )
        {
            throw new InvalidOperationException( $"{runtime} {string.Join( ' ', arguments )} exited {result.ExitCode}: {result.Error.Trim( )}" );
        }
    }
}

file static class LocalNames
{
    internal const string Docker = "docker";

    internal const string Podman = "podman";
}
