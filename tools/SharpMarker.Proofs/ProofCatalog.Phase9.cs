using System.Collections.Immutable;

namespace SharpMarker.Proofs;

internal static partial class ProofCatalog
{
    /// <summary>Phase 9: arrows, object clipboard, images, polygons, redaction, rotation, Shape Pen and text.</summary>
    private static ImmutableArray<Proof> Phase9 =>
    [
        Demos.Phase9Arrows.Proof, Demos.Phase9Clipboard.Proof, Demos.Phase9Images.Proof,
        Demos.Phase9Polygons.Proof, Demos.Phase9Redaction.Proof, Demos.Phase9Rotation.Proof, Demos.Phase9ShapePen.Proof, Demos.Phase9Text.Proof
    ];
}
