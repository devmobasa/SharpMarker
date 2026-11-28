using System.Collections.Immutable;

namespace SharpMarker.Proofs;

internal static partial class ProofCatalog
{
    /// <summary>Live-versus-offscreen overlay validation, the acceptance scenarios and the owned measurements.</summary>
    private static ImmutableArray<Proof> Overlay =>
    [
        Validation.OverlayValidation.Proof, Measurements.RuntimeMemory.Proof,
        Measurements.ViewRegression.Proof, Measurements.ShapePen.Proof, Measurements.CaptureBlink.Proof
    ];
}
