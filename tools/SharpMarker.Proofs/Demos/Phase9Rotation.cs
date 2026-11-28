using System.Text.Json.Nodes;
using SharpMarker.Config;
using SharpMarker.Tooling;
using ConfigTokens = global::SharpMarker.Config;
using ToolingTokens = global::SharpMarker.Tooling;

namespace SharpMarker.Proofs.Demos;

/// <summary>Rotates a rectangle and a callout together, then proves the callout stays upright and undo, redo and restart.</summary>
internal static class Phase9Rotation
{
    internal static readonly Proof Proof = new( ProofGroups.Demo, LocalNames.Phase9Rotation, "Rotate mixed objects; prove undo, redo and restart.",
        [ProofOptions.AppOption], [], [], Run );

    private static async Task<JsonObject> Run( ProofOptions options, CancellationToken cancellation )
    {
        await using var overlay = await OwnedOverlay
            .Start( options, 1280, 720, cancellation: cancellation )
            .ConfigureAwait( false );

        var config = overlay.Config( LocalNames.RotationJson,
            new JsonObject
            {
                [ToolingTokens.PropertyNames.SchemaVersion] = 1,
                [PropertyNames.Overlay] = new JsonObject { [PropertyNames.DefaultMode] = "whiteboard" },
                [PropertyNames.Session] = new JsonObject { [ToolingTokens.PropertyNames.Save] = true, [ToolingTokens.PropertyNames.AutosaveSeconds] = 60 },
                [ConfigTokens.PropertyNames.Keybindings] = new JsonObject
                {
                    [CommandIds.ToolRectangle] = new JsonArray( "F1" ),
                    [CommandIds.ToolCallout] = new JsonArray( "F2" ),
                    [CommandIds.ToolSelect] = new JsonArray( "F3" ),
                    [CommandIds.SelectionRotateCw90] = new JsonArray( "Ctrl+F1" ),
                    [CommandIds.SelectionRotateReset] = new JsonArray( "Ctrl+F2" )
                }
            } );

        string[] arguments =
        [
            CliOptions.Active, CliOptions.Verbose, CliOptions.Config, config, CliOptions.Session,
            overlay.Private( ConfigTokens.EnvironmentNames.XDGSTATEHOME, LocalNames.RotationWayscriber )
        ];

        var app = await overlay
            .Launch( "rotation", arguments, cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Press( PropertyNames.F1 )
            .ConfigureAwait( false );

        await overlay
            .Point( "warp 380 260\ndown\nwarp 520 340\nup", cancellation )
            .ConfigureAwait( false );

        await overlay
            .Press( PropertyNames.F2 )
            .ConfigureAwait( false );

        await overlay
            .Point( "warp 660 310\ndown\nup", cancellation )
            .ConfigureAwait( false );

        await app
            .SnapshotUntil( snapshot => Phase9Scene.Records( snapshot )
                                            .Count ==
                                        2, "A rectangle and a callout must be drawn", cancellation: cancellation )
            .ConfigureAwait( false );

        var original = Phase9Scene.Records( await app
            .Snapshot( cancellation: cancellation )
            .ConfigureAwait( false ) );

        await overlay
            .Press( PropertyNames.F3 )
            .ConfigureAwait( false );

        await overlay
            .Chord( PropertyNames.A, "ctrl" )
            .ConfigureAwait( false );

        await overlay
            .Screenshot( LocalNames.SelectedPng )
            .ConfigureAwait( false );

        await overlay
            .Chord( PropertyNames.F1, "ctrl" )
            .ConfigureAwait( false );

        var data = await app
            .SnapshotUntil( snapshot => Math.Abs( Rotation( Phase9Scene
                                            .Records( snapshot )[0] ) ) >
                                        1.5, "A quarter turn must rotate the rectangle", cancellation: cancellation )
            .ConfigureAwait( false );

        var turned = Phase9Scene.Records( data );
        Proof.Require( Rotation( turned[1] ) == 0, "The callout must stay upright, found rotation " + Rotation( turned[1] ) );
        Proof.Require( !Phase9Scene.Same( turned[1]![ToolingTokens.PropertyNames.Placement], original[1]![ToolingTokens.PropertyNames.Placement] ),
            "The callout must move around the selection's centre" );

        await overlay
            .Screenshot( LocalNames.QuarterTurnPng )
            .ConfigureAwait( false );

        await overlay
            .Chord( PropertyNames.Z, "ctrl" )
            .ConfigureAwait( false );

        await app
            .SnapshotUntil( snapshot => Phase9Scene.Same( Phase9Scene.Records( snapshot ), original ), "Undo must restore the exact placements",
                cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Chord( PropertyNames.Z, "ctrl", "shift" )
            .ConfigureAwait( false );

        await app
            .SnapshotUntil( snapshot => Phase9Scene.Same( Phase9Scene.Records( snapshot ), turned ), "Redo must restore the exact turned placements",
                cancellation: cancellation )
            .ConfigureAwait( false );

        await app
            .Stop( HarnessSignal.Terminate )
            .ConfigureAwait( false );

        var restored = await overlay
            .Launch( LocalNames.RotationRestored, arguments, cancellation: cancellation )
            .ConfigureAwait( false );

        var again = await restored
            .Snapshot( cancellation: cancellation )
            .ConfigureAwait( false );

        Proof.Require( Phase9Scene.Same( Phase9Scene.Records( again ), turned ), "A restart must restore the same rotation and placements" );
        await overlay
            .Press( PropertyNames.F3 )
            .ConfigureAwait( false );

        await overlay
            .Chord( PropertyNames.A, "ctrl" )
            .ConfigureAwait( false );

        await overlay
            .Screenshot( ProtocolNames.RestoredPng )
            .ConfigureAwait( false );

        await restored
            .Stop( HarnessSignal.Terminate )
            .ConfigureAwait( false );

        return new JsonObject
        {
            [LocalNames.MixedRotation] = true,
            [LocalNames.CalloutUpright] = true,
            [ProtocolNames.UndoRedo] = true,
            [LocalNames.RestartRetainsRotation] = true
        };
    }

    /// <summary>A record's rotation in radians, or NaN when it has none, so a missing value satisfies no check.</summary>
    private static double Rotation( JsonNode? record ) => record?[ToolingTokens.PropertyNames.Placement]?[ToolingTokens.PropertyNames.Rotation]
                                                              ?.GetValue<double>( ) ??
                                                          double.NaN;
}

file static class LocalNames
{
    internal const string CalloutUpright = "callout_upright";

    internal const string MixedRotation = "mixed_rotation";

    internal const string Phase9Rotation = "phase9-rotation";

    internal const string QuarterTurnPng = "quarter-turn.png";

    internal const string RestartRetainsRotation = "restart_retains_rotation";

    internal const string RotationJson = "rotation.json";

    internal const string RotationRestored = "rotation-restored";

    internal const string RotationWayscriber = "rotation.wayscriber";

    internal const string SelectedPng = "selected.png";
}
