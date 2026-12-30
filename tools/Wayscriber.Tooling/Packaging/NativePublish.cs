using ConfigTokens = global::Wayscriber.Config;

namespace Wayscriber.Tooling;

/// <summary>The two Native AOT executables a release publishes, in the folders <see cref="NativePublish.Run"/> fills.</summary>
public sealed record PublishedExecutables( string AppFolder, string ConfiguratorFolder )
{
    public string App => Path.Combine( AppFolder, NativePublish.AppExecutable );

    public string Configurator => Path.Combine( ConfiguratorFolder, NativePublish.ConfiguratorExecutable );
}

/// <summary>
/// The Native AOT publishes of <c>install-local.sh</c>, which a release archive repeats so that its binaries are the same kind as the ones
/// the owner installs: Release, self-contained, Native AOT, warnings as errors and no debug symbols. A test reads <c>install-local.sh</c>
/// and requires these arguments for both of its publishes.
/// </summary>
public static class NativePublish
{
    public const string AppProject = "src/Wayscriber.App/Wayscriber.App.csproj";

    public const string ConfiguratorProject = "src/Wayscriber.Configurator/Wayscriber.Configurator.csproj";

    public const string AppExecutable = "Wayscriber.App";

    /// <summary>The name the Configurator publish gives its executable.</summary>
    public const string ConfiguratorExecutable = ConfigTokens.ConfiguratorProfileNames.Executable;

    /// <summary>The overlay starts its companion by this name in <c>configurator/</c> beside itself, so a release renames it to this.</summary>
    public const string ReleaseConfiguratorExecutable = ConfigTokens.ConfiguratorProfileNames.BundledExecutable;

    /// <summary>The MSBuild property that names the identity file the build reads; see <c>Directory.Build.props</c>.</summary>
    private const string IdentityProperty = "-p:WayscriberIdentityFile=";

    private const string AppFolderName = "app";

    private const string ConfiguratorFolderName = "configurator";

    private static readonly TimeSpan PublishTimeout = TimeSpan.FromMinutes( 40 );

    /// <summary>The .NET runtime identifier of each release architecture, as <c>install-local.sh</c> maps <c>uname -m</c>.</summary>
    public static string RuntimeOf( string architecture ) => architecture switch
    {
        ReleaseArchive.X8664 => LocalNames.LinuxX64,
        ReleaseArchive.Aarch64 => LocalNames.LinuxArm64,
        _ => throw new ArgumentException( "No .NET runtime for the architecture " + architecture )
    };

    /// <summary>The <c>dotnet</c> arguments of one publish, in the order <c>install-local.sh</c> passes them.</summary>
    public static IReadOnlyList<string> Arguments( string project, string runtime, string output ) =>
    [
        "publish", project, "--configuration", "Release", "--disable-build-servers", .. MsBuildNodes.Arguments,
        "--runtime", runtime, "--self-contained", "true", "-p:PublishAot=true", "-warnaserror",
        "-p:DebugSymbols=false", "-p:DebugType=None", "--output", output
    ];

    /// <summary>
    /// Publishes the overlay and then the Configurator below <paramref name="folder"/>, one at a time, and checks both executables. The
    /// build reads its version and release page from <paramref name="identity"/>, the identity file the release is packaged under.
    /// </summary>
    public static async Task<PublishedExecutables> Run( string root, string dotnet, string architecture, string folder, string identity )
    {
        var runtime = RuntimeOf( architecture );
        var published = new PublishedExecutables( Path.Combine( folder, AppFolderName ), Path.Combine( folder, ConfiguratorFolderName ) );

        await Publish( root, dotnet, [.. Arguments( AppProject, runtime, published.AppFolder ), IdentityProperty + identity] )
            .ConfigureAwait( false );

        await Publish( root, dotnet, [.. Arguments( ConfiguratorProject, runtime, published.ConfiguratorFolder ), IdentityProperty + identity] )
            .ConfigureAwait( false );

        foreach ( var executable in new[] { published.App, published.Configurator } )
        {
            if ( !File.Exists( executable ) )
            {
                throw new IOException( "The Native AOT publish did not produce " + executable );
            }
        }

        return published;
    }

    private static async Task Publish( string root, string dotnet, IReadOnlyList<string> arguments )
    {
        Console.WriteLine( $"Publishing {Path.GetFileNameWithoutExtension( arguments[1] )} as Native AOT; package restore may use the network." );
        var result = await ToolProcess
            .Run( dotnet, arguments, root, timeout: PublishTimeout )
            .ConfigureAwait( false );

        if ( result.ExitCode != 0 )
        {
            throw new IOException( $"dotnet publish {arguments[1]} exited {result.ExitCode}:\n{result.Output}{result.Error}" );
        }
    }
}

file static class LocalNames
{
    internal const string LinuxArm64 = "linux-arm64";

    internal const string LinuxX64 = "linux-x64";
}
