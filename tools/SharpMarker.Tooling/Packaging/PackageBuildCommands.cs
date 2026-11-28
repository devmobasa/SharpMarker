using System.Runtime.InteropServices;

namespace SharpMarker.Tooling;

/// <summary>
/// <c>smtool package archive|deb|rpm</c>: the release archive from two Native AOT publishes, and the Debian and RPM packages from that
/// archive. Each writes into the output folder and records its file in <c>manifest.json</c> and <c>checksums.txt</c> there; work folders
/// inside the output folder are removed when the command ends.
/// </summary>
public static class PackageBuildCommands
{
    private const string WorkSuffix = ".work";

    private const string PublishFolder = "publish";

    private const string StageFolder = "stage";

    /// <summary>
    /// Publishes both executables as <c>install-local.sh</c> does, checks that they report this version and commit, stages and records the
    /// contract layout, and writes the archive after checking it against the contract.
    /// </summary>
    public static async Task<int> Archive( CommandArguments options )
    {
        var identityFile = Path.GetFullPath( options.Require( PackageOptions.Identity ) );
        var identity = PackageIdentity.Load( identityFile );
        var root = Path.GetFullPath( PackageCommands.Root( options ) );
        var version = ReleaseVersion( options, identity, root );
        var output = Directory.CreateDirectory( options.Require( CliOptions.Output ) ).FullName;
        var dotnet = options.Optional( CliOptions.Dotnet ) ?? ToolProcess.Dotnet;
        var architecture = HostArchitecture( );

        var source = await SourceRevision
            .Read( root, version, options.Optional( PackageOptions.Revision ), options.Has( PackageOptions.Development ) )
            .ConfigureAwait( false );

        var work = NewWorkFolder( output, ReleaseArchive.TopDirectory( identity, version, architecture ) );
        try
        {
            var published = await NativePublish
                .Run( root, dotnet, architecture, Path.Combine( work, PublishFolder ), identityFile )
                .ConfigureAwait( false );

            await RequireBuild( published, version, source )
                .ConfigureAwait( false );

            var staging = new ArchiveStaging( identity, version, source, root );
            var archive = await staging
                .Build( published, Path.Combine( work, StageFolder ), output, architecture )
                .ConfigureAwait( false );

            Console.WriteLine( $"Wrote {archive} ({new FileInfo( archive ).Length} bytes); {PackageTemplates.BuildNote( version, source )}" );
        }
        finally
        {
            Directory.Delete( work, recursive: true );
        }

        return 0;
    }

    /// <summary>Builds the deb or rpm of <paramref name="kind"/> from the release archive and its checksums.</summary>
    public static async Task<int> Package( CommandArguments options, string kind )
    {
        var identity = PackageIdentity.Load( options.Require( PackageOptions.Identity ) );
        var version = PackageCommands.Version( options, identity );
        var release = PackageCommands.Release( options );
        var output = Directory.CreateDirectory( options.Require( CliOptions.Output ) ).FullName;
        var archive = ArchivePath( options, output, identity, version );
        var folder = Path.GetDirectoryName( archive )!;
        var checksums = ReleaseChecksums.Load( Path.Combine( folder, ReleaseArchive.ChecksumsFile ) );
        var manifest = ReleaseManifest.Load( Path.Combine( folder, ReleaseArchive.ManifestFile ) );
        if ( !manifest.IsFor( identity, version ) )
        {
            throw new InvalidDataException( $"The manifest beside {archive} describes {manifest.Identity.Package} {manifest.Version}, not this release." );
        }

        ReleaseManifest.RequireFor( output, identity, version, manifest.Source );

        var work = NewWorkFolder( output, Path.GetFileName( archive ) + "." + kind );
        try
        {
            var input = await PackageInput
                .Open( identity, version, archive, checksums, work )
                .ConfigureAwait( false );

            var package = await Build( input, release, kind, work, output )
                .ConfigureAwait( false );

            ReleaseManifest.Record( output, identity, version, manifest.Source, package, kind, input.Architecture );
            Console.WriteLine( $"Wrote {package} ({new FileInfo( package ).Length} bytes)" );
        }
        finally
        {
            Directory.Delete( work, recursive: true );
        }

        return 0;
    }

    /// <summary>The archive <c>--archive</c> names, or the x86_64 archive of this release in the output folder.</summary>
    private static string ArchivePath( CommandArguments options, string output, PackageIdentity identity, string version )
    {
        var named = options.Optional( PackageOptions.Archive );

        return Path.GetFullPath( named ?? Path.Combine( output, ReleaseArchive.FileName( identity, version, ReleaseArchive.X8664 ) ) );
    }

    /// <summary>The release architecture of this machine, as <c>install-local.sh</c> maps <c>uname -m</c>.</summary>
    public static string HostArchitecture( ) => RuntimeInformation.OSArchitecture switch
    {
        System.Runtime.InteropServices.Architecture.X64 => ReleaseArchive.X8664,
        System.Runtime.InteropServices.Architecture.Arm64 => ReleaseArchive.Aarch64,
        _ => throw new PlatformNotSupportedException( "Releases are built for x86_64 and aarch64, not " + RuntimeInformation.OSArchitecture )
    };

    /// <summary>
    /// The version to release, which must be the one both executables will report: the identity's version, or without one the default
    /// product version in <c>Directory.Build.props</c>.
    /// </summary>
    private static string ReleaseVersion( CommandArguments options, PackageIdentity identity, string root )
    {
        var version = PackageCommands.Version( options, identity );
        var embedded = identity.ReleaseVersion( root );
        if ( version != embedded )
        {
            throw new ArgumentException( $"{CliOptions.Version} {version} differs from the release version {embedded}, which the binaries report." );
        }

        return version;
    }

    private static async Task<string> Build( PackageInput input, int release, string kind, string work, string output )
    {
        if ( kind == ReleaseManifest.DebianKind )
        {
            return await new DebianPackage( input, release )
                .Build( output )
                .ConfigureAwait( false );
        }

        return await new RpmPackage( input, release )
            .Build( work, output )
            .ConfigureAwait( false );
    }

    /// <summary>Both executables report <c>&lt;version&gt;+&lt;commit&gt;</c> of the revision being packaged, as install-local.sh checks.</summary>
    private static async Task RequireBuild( PublishedExecutables published, string version, SourceRevision source )
    {
        var expected = version + "+" + source.Commit;
        foreach ( var executable in new[] { published.App, published.Configurator } )
        {
            var result = await ToolProcess
                .Run( executable, [CliOptions.Version] )
                .ConfigureAwait( false );

            if ( result.ExitCode != 0 || !result.Output.Trim( ).EndsWith( expected, StringComparison.Ordinal ) )
            {
                throw new InvalidDataException( $"{executable} {CliOptions.Version} reports \"{result.Output.Trim( )}\", not {expected}." );
            }
        }
    }

    /// <summary>A new, empty work folder inside the output folder, named after what it builds.</summary>
    private static string NewWorkFolder( string output, string name )
    {
        var work = Path.Combine( output, "." + name + WorkSuffix );
        if ( Directory.Exists( work ) )
        {
            Directory.Delete( work, recursive: true );
        }

        return Directory.CreateDirectory( work ).FullName;
    }
}
