using System.Collections.Immutable;

namespace SharpMarker.Proofs;

internal static partial class ProofCatalog
{
    /// <summary>Phase 7: capture, clipboard, configurator, daemon, images, review, window and zoom.</summary>
    private static ImmutableArray<Proof> Phase7 =>
    [
        Demos.Phase7Capture.Proof, Demos.Phase7Clipboard.Proof, Demos.Phase7Configurator.Proof,
        Demos.Phase7Daemon.Proof, Demos.Phase7Images.Proof, Demos.Phase7Review.Proof, Demos.Phase7Window.Proof, Demos.Phase7Zoom.Proof,
        Demos.SessionCli.Proof
    ];
}
