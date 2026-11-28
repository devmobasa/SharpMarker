using System.Collections.Immutable;
using System.Text.Json.Nodes;
using ConfigTokens = global::SharpMarker.Config;
using ToolingTokens = global::SharpMarker.Tooling;

namespace SharpMarker.Proofs;

/// <summary>
/// One runnable proof: its command group and name, a summary for help, the options it takes beyond the common ones, and the run
/// that returns the facts for its receipt.
/// </summary>
internal sealed record Proof(
    string Group,
    string Name,
    string Summary,
    ImmutableArray<string> Required,
    ImmutableArray<string> Optional,
    ImmutableArray<string> Flags,
    Func<ProofOptions, CancellationToken, Task<JsonObject>> Run )
{
    /// <summary>A failed expectation: the message says what the proof saw.</summary>
    public static void Require( bool condition, string message )
    {
        if ( !condition )
        {
            throw new ProofFailure( message );
        }
    }

    /// <summary>
    /// The application's Configurator companion, as the application chooses it: the managed assembly, which a managed build runs
    /// under its own dotnet host, otherwise the Native AOT executable that releases install.
    /// </summary>
    public static string Companion( string application )
    {
        var bundle = Path.Combine( Path.GetDirectoryName( application )!, LocalNames.Configurator );
        var names = application.EndsWith( StorageNames.Dll, StringComparison.Ordinal )
            ? new[] { LocalNames.SharpMarkerConfiguratorDll, ConfigTokens.ConfiguratorProfileNames.BundledExecutable }
            : [ConfigTokens.ConfiguratorProfileNames.BundledExecutable];

        var companion = names
            .Select( name => Path.Combine( bundle, name ) )
            .FirstOrDefault( File.Exists );

        Require( companion is not null, "The application needs its Configurator companion beside it in " + bundle );

        return companion!;
    }
}

file static class LocalNames
{
    internal const string Configurator = "configurator";

    internal const string SharpMarkerConfiguratorDll = "SharpMarker.Configurator.dll";
}
