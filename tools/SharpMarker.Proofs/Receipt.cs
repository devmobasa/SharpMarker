using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using SharpMarker.Tooling;
using ToolingTokens = global::SharpMarker.Tooling;

namespace SharpMarker.Proofs;

/// <summary>
/// The provenance every proof receipt carries: the checkout and whether its sources were clean, the binary under test and the
/// harness that ran the proof.
/// </summary>
internal static class Receipt
{
    internal const string Passed = "passed";

    internal const string Compositor = "compositor";

    private static readonly JsonSerializerOptions Indented = new( ) { WriteIndented = true };

    public static async Task Write( Proof proof, ProofOptions options, JsonObject facts )
    {
        var head = await ToolProcess
            .Run( ToolingTokens.PathNames.Git, [ToolingTokens.ProtocolNames.RevParse, "HEAD"], options.Root )
            .ConfigureAwait( false );

        var changed = await ToolProcess
            .Run( ToolingTokens.PathNames.Git, ["status", ToolingTokens.CliOptions.Porcelain], options.Root )
            .ConfigureAwait( false );

        facts[ToolingTokens.ProtocolNames.OwnedCompositor] ??= true;
        facts[ToolingTokens.ProtocolNames.PhysicalDesktop] ??= false;
        facts[Compositor] ??= options.Compositor;
        facts[Passed] ??= true;
        facts[LocalNames.SourceCommit] = head.ExitCode == 0 ? head.Output.Trim( ) : null;
        facts[LocalNames.SourceClean] = changed.ExitCode == 0 &&
                                        changed.Output.Trim( )
                                            .Length ==
                                        0;

        if ( options.Application is { } binary && File.Exists( binary ) )
        {
            await using var stream = File.OpenRead( binary );
            facts[LocalNames.Binary] = Path.GetFileName( binary );
            facts[ToolingTokens.ProtocolNames.BinarySha256] = Convert.ToHexStringLower( await SHA256
                .HashDataAsync( stream )
                .ConfigureAwait( false ) );
        }

        facts[LocalNames.Harness] = "smproof " + proof.Group + " " + proof.Name;
        facts[LocalNames.HarnessRevision] = ToolRevision.Current;
        facts[ProtocolNames.ProofBinary] ??= await ProofBinary( )
            .ConfigureAwait( false );

        await File
            .WriteAllTextAsync( Path.Combine( options.Output, ToolingTokens.PathNames.ResultJson ), facts.ToJsonString( Indented ) + "\n" )
            .ConfigureAwait( false );
    }

    internal static async Task<JsonObject> ProofBinary( )
    {
        var assembly = typeof( Program ).Assembly;
        await using var stream = File.OpenRead( assembly.Location );
        var version = assembly
            .GetCustomAttributes( typeof( System.Reflection.AssemblyInformationalVersionAttribute ), false )
            .Cast<System.Reflection.AssemblyInformationalVersionAttribute>( )
            .SingleOrDefault( )?.InformationalVersion;

        return new JsonObject
        {
            [LocalNames.File] = Path.GetFileName( assembly.Location ),
            [LocalNames.Sha256] = Convert.ToHexStringLower( await SHA256
                .HashDataAsync( stream )
                .ConfigureAwait( false ) ),
            [LocalNames.BuildRevision] = version is null ? null : ToolRevision.Parse( version ),
            [LocalNames.RevisionIsCleanSourceAttestation] = false
        };
    }
}

file static class LocalNames
{
    internal const string Binary = "binary";

    internal const string BuildRevision = "build_revision";

    internal const string File = "file";

    internal const string Harness = "harness";

    internal const string HarnessRevision = "harness_revision";

    internal const string RevisionIsCleanSourceAttestation = "revision_is_clean_source_attestation";

    internal const string Sha256 = "sha256";

    internal const string SourceClean = "source_clean";

    internal const string SourceCommit = "source_commit";
}
