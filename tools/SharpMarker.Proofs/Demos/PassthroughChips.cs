using System.Text.Json.Nodes;
using SharpMarker.Tooling;
using ToolingTokens = global::SharpMarker.Tooling;

namespace SharpMarker.Proofs.Demos;

/// <summary>
/// The passthrough chip as the settings shape it, in the owned compositor: the full chip at the top, the full chip at the bottom while
/// drawing, and a compact chip in the bottom-right corner. Each runs its own daemon with its own configuration and keeps a screenshot.
/// </summary>
internal static class PassthroughChips
{
    internal static readonly Proof Proof = new( ProofGroups.Demo, LocalNames.PassthroughChips, "Show the passthrough chip's positions and compact form.",
        [ProofOptions.AppOption], [], [], Run );

    private static async Task<JsonObject> Run( ProofOptions options, CancellationToken cancellation )
    {
        await using var overlay = await OwnedOverlay
            .Start( options, 1280, 720, cancellation: cancellation )
            .ConfigureAwait( false );

        var shots = new JsonObject( );
        foreach ( var (name, chip, position, draw) in new[]
                 {
                     (LocalNames.FullTop, "Full", "Top", false), (LocalNames.FullBottomDrawing, "Full", "Bottom", true),
                     (LocalNames.CompactBottomRight, "Compact", "BottomRight", false)
                 } )
        {
            var config = overlay.Config( name + StorageNames.Json,
                new JsonObject
                {
                    [ToolingTokens.PropertyNames.SchemaVersion] = 1,
                    [PropertyNames.Session] = new JsonObject { [ToolingTokens.PropertyNames.Save] = false },
                    [LocalNames.Passthrough] = new JsonObject { [LocalNames.Chip] = chip, [LocalNames.ChipPosition] = position }
                } );

            var app = await overlay
                .Launch( LocalNames.Daemon + name, [CliOptions.Daemon, CliOptions.Active, CliOptions.Config, config], cancellation: cancellation )
                .ConfigureAwait( false );

            await overlay
                .Press( PropertyNames.F6 )
                .ConfigureAwait( false );

            var passing = await app
                .SnapshotUntil( snapshot => snapshot
                    .Nodes( PropertyNames.PassthroughChip )
                    .Any( ), "The chip for " + name, cancellation: cancellation )
                .ConfigureAwait( false );

            if ( draw )
            {
                var (x, y) = OwnedOverlay.Center( passing
                    .Nodes( LocalNames.PassthroughChipDraw )
                    .Single( ) );

                await overlay
                    .Point( $"warp {x} {y}\ndown\nup", cancellation )
                    .ConfigureAwait( false );

                await app
                    .SnapshotUntil( snapshot => snapshot
                                                    .State[PropertyNames.PropertyNamesDrawing]
                                                    ?.GetValue<string>( ) ==
                                                TokenNames.Sticky, "Drawing for " + name, cancellation: cancellation )
                    .ConfigureAwait( false );
            }

            await overlay
                .Screenshot( name + StorageNames.Png )
                .ConfigureAwait( false );

            shots[name] = true;
            await app
                .Stop( HarnessSignal.Terminate )
                .ConfigureAwait( false );
        }

        return shots;
    }
}

file static class LocalNames
{
    internal const string Chip = "chip";

    internal const string ChipPosition = "chipPosition";

    internal const string CompactBottomRight = "compact-bottom-right";

    internal const string Daemon = "daemon-";

    internal const string FullBottomDrawing = "full-bottom-drawing";

    internal const string FullTop = "full-top";

    internal const string Passthrough = "passthrough";

    internal const string PassthroughChipDraw = "passthrough-chip:draw";

    internal const string PassthroughChips = "passthrough-chips";
}
