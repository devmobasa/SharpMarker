using System.Text.Json.Nodes;
using SharpMarker.Config;
using SharpMarker.Tooling;
using ConfigTokens = global::SharpMarker.Config;
using ToolingTokens = global::SharpMarker.Tooling;

namespace SharpMarker.Proofs.Demos;

/// <summary>Creates every polygon generator through real input, then proves undo, redo and restart keep their vertices.</summary>
internal static class Phase9Polygons
{
    internal static readonly Proof Proof = new( ProofGroups.Demo, LocalNames.Phase9Polygons, "Create the polygon generators; prove undo, redo and restart.",
        [ProofOptions.AppOption], [], [], Run );

    private static readonly string[] Generators = ["Triangle", "Parallelogram", "Rhombus", "Regular", "Freeform"];

    private static readonly int[] VertexCounts = [6, 8, 8, 10, 8];

    private static readonly (int X, int Y)[] Freeform = [(360, 480), (520, 440), (580, 570), (380, 610)];

    private static async Task<JsonObject> Run( ProofOptions options, CancellationToken cancellation )
    {
        await using var overlay = await OwnedOverlay
            .Start( options, 1280, 720, cancellation: cancellation )
            .ConfigureAwait( false );

        var config = overlay.Config( LocalNames.PolygonsJson,
            new JsonObject
            {
                [ToolingTokens.PropertyNames.SchemaVersion] = 1,
                [PropertyNames.Overlay] = new JsonObject { [PropertyNames.DefaultMode] = "whiteboard" },
                [PropertyNames.Session] = new JsonObject { [ToolingTokens.PropertyNames.Save] = true, [ToolingTokens.PropertyNames.AutosaveSeconds] = 60 },
                [ConfigTokens.PropertyNames.Keybindings] = new JsonObject
                {
                    [CommandIds.ToolTriangle] = new JsonArray( "F1" ),
                    [CommandIds.ToolParallelogram] = new JsonArray( "F2" ),
                    [CommandIds.ToolRhombus] = new JsonArray( "F3" ),
                    [CommandIds.ToolPolygon] = new JsonArray( "F4" ),
                    [CommandIds.ToolFreeformPolygon] = new JsonArray( "F8" ),
                    [CommandIds.ToolSelect] = new JsonArray( "F9" )
                }
            } );

        string[] arguments =
        [
            CliOptions.Active, CliOptions.Verbose, CliOptions.Config, config, CliOptions.Session,
            overlay.Private( ConfigTokens.EnvironmentNames.XDGSTATEHOME, LocalNames.PolygonsWayscriber )
        ];

        var app = await overlay
            .Launch( "polygons", arguments, cancellation: cancellation )
            .ConfigureAwait( false );

        string[] generatorKeys = ["F1", "F2", "F3", "F4"];
        for ( var index = 0; index < generatorKeys.Length; index++ )
        {
            await overlay
                .Press( generatorKeys[index] )
                .ConfigureAwait( false );

            var left = 260 + index * 210;
            await overlay
                .Point( $"warp {left} 260\ndown\nwarp {left + 140} 380\nup", cancellation )
                .ConfigureAwait( false );
        }

        await app
            .SnapshotUntil( snapshot => Phase9Scene.Records( snapshot )
                                            .Count ==
                                        4, "Dragging with the four generator tools must draw four polygons", cancellation: cancellation )
            .ConfigureAwait( false );

        // The freeform tool takes one click per vertex; Return closes the polygon.
        await overlay
            .Press( PropertyNames.F8 )
            .ConfigureAwait( false );

        foreach ( var (x, y) in Freeform )
        {
            await overlay
                .Point( $"warp {x} {y}\ndown\nup\nsleep 450", cancellation )
                .ConfigureAwait( false );
        }

        await overlay
            .Press( PropertyNames.Return )
            .ConfigureAwait( false );

        var data = await app
            .SnapshotUntil( snapshot => Phase9Scene.Records( snapshot )
                                            .Count ==
                                        5, "Return must close the freeform polygon", cancellation: cancellation )
            .ConfigureAwait( false );

        var original = Phase9Scene.Records( data );
        var geometry = original
            .Select( record => Phase9Scene.Geometry( data, record ) )
            .ToArray( );

        var generators = Phase9Scene.Texts( geometry, "generator" );
        Proof.Require( generators.SequenceEqual( Generators ), "The polygons must use the five generators in order: " + string.Join( ", ", generators ) );
        var vertices = geometry
            .Select( item => item[LocalNames.Vertices]
                                 ?.AsArray( )
                                 .Count ??
                             0 )
            .ToArray( );

        Proof.Require( vertices.SequenceEqual( VertexCounts ),
            "The generators must keep 6, 8, 8, 10 and 8 vertex coordinates: " + string.Join( ", ", vertices ) );

        await overlay
            .Screenshot( LocalNames.GeneratorsPng )
            .ConfigureAwait( false );

        await overlay
            .Chord( PropertyNames.Z, "ctrl" )
            .ConfigureAwait( false );

        await app
            .SnapshotUntil( snapshot => Phase9Scene.Records( snapshot )
                                            .Count ==
                                        4, "Undo must remove the freeform polygon", cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Chord( PropertyNames.Z, "ctrl", "shift" )
            .ConfigureAwait( false );

        await app
            .SnapshotUntil( snapshot => Phase9Scene.Same( Phase9Scene.Records( snapshot ), original ), "Redo must restore the exact polygons",
                cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Press( PropertyNames.F9 )
            .ConfigureAwait( false );

        await overlay
            .Point( "warp 440 460\ndown\nup", cancellation )
            .ConfigureAwait( false );

        await overlay
            .Screenshot( LocalNames.FreeformHandlesPng )
            .ConfigureAwait( false );

        await app
            .Stop( HarnessSignal.Terminate )
            .ConfigureAwait( false );

        var restored = await overlay
            .Launch( LocalNames.PolygonsRestored, arguments, cancellation: cancellation )
            .ConfigureAwait( false );

        var again = await restored
            .Snapshot( cancellation: cancellation )
            .ConfigureAwait( false );

        Proof.Require( Phase9Scene.Same( Phase9Scene.Records( again ), original ), "A restart must restore the same polygons and vertices" );
        await overlay
            .Screenshot( ProtocolNames.RestoredPng )
            .ConfigureAwait( false );

        await restored
            .Stop( HarnessSignal.Terminate )
            .ConfigureAwait( false );

        return new JsonObject
        {
            [LocalNames.FiveGenerators] = true,
            [LocalNames.FreeformHandles] = true,
            [ProtocolNames.UndoRedo] = true,
            [LocalNames.RestartRetainsVertices] = true
        };
    }
}

file static class LocalNames
{
    internal const string FiveGenerators = "five_generators";

    internal const string FreeformHandles = "freeform_handles";

    internal const string FreeformHandlesPng = "freeform-handles.png";

    internal const string GeneratorsPng = "generators.png";

    internal const string Phase9Polygons = "phase9-polygons";

    internal const string PolygonsJson = "polygons.json";

    internal const string PolygonsRestored = "polygons-restored";

    internal const string PolygonsWayscriber = "polygons.wayscriber";

    internal const string RestartRetainsVertices = "restart_retains_vertices";

    internal const string Vertices = "vertices";
}
