using System.Collections.Immutable;

namespace SharpMarker.Proofs;

internal static partial class ProofCatalog
{
    /// <summary>The About window and the finished Phase 6 interface.</summary>
    private static ImmutableArray<Proof> Phase6 => [Demos.About.Proof, Demos.Phase6.Proof];
}
