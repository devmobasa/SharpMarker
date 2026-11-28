using System.Text.Json.Nodes;

namespace SharpMarker.Proofs.Compositors;

/// <summary>Checks container startup and socket sharing before an input or product proof.</summary>
internal static class CompositorProbe
{
    internal static readonly Proof Proof = new( ProofGroups.Spike, "compositor",
        "Starts a disposable compositor and records its native output query.", [], [], [], Run );

    private static async Task<JsonObject> Run( ProofOptions options, CancellationToken cancellation )
    {
        await using var overlay = await OwnedOverlay.Start( options, 960, 540, cancellation: cancellation )
            .ConfigureAwait( false );

        var outputs = await overlay
            .Nested.Monitors( cancellation )
            .ConfigureAwait( false );

        Proof.Require( outputs.Count > 0, "The compositor must report at least one output." );
        overlay.Keep( "outputs.json", outputs );

        return new JsonObject { ["compositor"] = options.Compositor, ["outputs"] = outputs.DeepClone( ) };
    }
}
