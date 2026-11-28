using System.Reflection;
using SharpMarker.Config;
using SharpMarker.Services.Images;
using ConfigTokens = global::SharpMarker.Config;
using ProfileNames = SharpMarker.Config.ConfiguratorProfileNames;

namespace SharpMarker.App;

/// <summary>The Configurator companion published beside this executable. It is never searched for on PATH.</summary>
internal static class CompanionBundle
{
    /// <summary>The companion folder of this application bundle.</summary>
    internal static string Directory => Path.Combine( AppContext.BaseDirectory, LocalNames.Configurator );

    /// <summary>
    /// The companion in <paramref name="directory"/>: its managed assembly under the same <c>dotnet</c> host that runs this
    /// managed build, otherwise its published executable, or null when the bundle has neither.
    /// </summary>
    internal static HelperCommand? Command( string directory, IReadOnlyList<string> arguments )
    {
        var assembly = Path.Combine( directory, LocalNames.SharpMarkerConfiguratorDll );
        var executable = Path.Combine( directory, LocalNames.SharpMarkerConfigurator );
        var host = Environment.ProcessPath;
        if ( host is not null && Path.GetFileName( host ) == ConfigTokens.PathNames.Dotnet && File.Exists( assembly ) )
        {
            return new( host, [assembly, .. arguments] );
        }

        return File.Exists( executable ) ? new( executable, arguments ) : null;
    }
}

/// <summary>This executable's embedded build snapshot, which every About window it opens reports.</summary>
internal static class AppBuild
{
    /// <summary>The informational version, such as <c>0.1.0+&lt;40 hex&gt;</c>, or null when the build embedded none.</summary>
    internal static string? InformationalVersion => typeof( AppBuild ).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>( )
        ?.InformationalVersion;

    /// <summary>
    /// The companion's internal owner-pipe About form. It carries this executable's snapshot, which takes precedence over
    /// the companion's own metadata, so the window never silently reports another build.
    /// </summary>
    internal static string[] AboutArguments => [ProfileNames.OwnerPipeArgument, ProfileNames.AboutArgument, LocalNames.AppBuild, AppBuildVersion];

    private static string AppBuildVersion => InformationalVersion ?? BuildInfo.UnknownVersion;
}

file static class LocalNames
{
    internal const string AppBuild = "--app-build";

    internal const string Configurator = "configurator";

    internal const string SharpMarkerConfigurator = "SharpMarker.Configurator";

    internal const string SharpMarkerConfiguratorDll = "SharpMarker.Configurator.dll";
}
