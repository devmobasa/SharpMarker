using System.Text;
using System.Text.Json.Nodes;
using SharpMarker.Config;
using SharpMarker.Tooling;
using ConfigTokens = global::SharpMarker.Config;
using ToolingTokens = global::SharpMarker.Tooling;

namespace SharpMarker.Proofs.Demos;

/// <summary>Draws a circle with Shape Pen on, then proves the live preview, the two-step undo, redo and restart.</summary>
internal static class Phase9ShapePen
{
    internal static readonly Proof Proof = new( ProofGroups.Demo, LocalNames.Phase9ShapePen, "Exercise Shape Pen preview, two-step undo and restoration.",
        [ProofOptions.AppOption], [], [], Run );

    private static async Task<JsonObject> Run( ProofOptions options, CancellationToken cancellation )
    {
        await using var overlay = await OwnedOverlay
            .Start( options, 1280, 720, cancellation: cancellation )
            .ConfigureAwait( false );

        var config = overlay.Config( LocalNames.ShapePenJson,
            new JsonObject
            {
                [ToolingTokens.PropertyNames.SchemaVersion] = 1,
                [PropertyNames.Overlay] = new JsonObject { [PropertyNames.DefaultMode] = "whiteboard" },
                [PropertyNames.Session] = new JsonObject { [ToolingTokens.PropertyNames.Save] = true, [ToolingTokens.PropertyNames.AutosaveSeconds] = 60 }
            } );

        string[] arguments =
        [
            CliOptions.Active, CliOptions.Verbose, CliOptions.Config, config, CliOptions.Session,
            overlay.Private( ConfigTokens.EnvironmentNames.XDGSTATEHOME, LocalNames.ShapePenWayscriber )
        ];

        var app = await overlay
            .Launch( ProtocolNames.ShapePen, arguments, cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Type( "s" )
            .ConfigureAwait( false );

        // Hold the button through a full circle so the screenshot shows the live recognition before release.
        await overlay
            .Point( Circle( ), cancellation )
            .ConfigureAwait( false );

        await overlay
            .Screenshot( LocalNames.LivePreviewPng )
            .ConfigureAwait( false );

        await overlay
            .Point( "up", cancellation )
            .ConfigureAwait( false );

        var data = await app
            .Snapshot( cancellation: cancellation )
            .ConfigureAwait( false );

        var original = Phase9Scene.Records( data );
        Proof.Require( original.Count == 1 &&
                       Phase9Scene
                           .Texts( original, "type" )[0] ==
                       LocalNames.Ellipse, "Shape Pen must turn the circle into one ellipse: " + string.Join( ", ", Phase9Scene.Texts( original, "type" ) ) );

        Proof.Require( ShapePen( data ), "Shape Pen must be on after S" );
        await overlay
            .Screenshot( LocalNames.RecognizedChipPng )
            .ConfigureAwait( false );

        await overlay
            .Chord( PropertyNames.Z, "ctrl" )
            .ConfigureAwait( false );

        var ink = Phase9Scene.Records( await app
            .Snapshot( cancellation: cancellation )
            .ConfigureAwait( false ) );

        Proof.Require( ink.Count == 1 &&
                       Phase9Scene
                           .Texts( ink, "type" )[0] ==
                       TokenNames.Stroke, "The first undo must restore the drawn ink as one stroke" );

        Proof.Require( Phase9Scene.Same( ink[0]![PropertyNames.Id], original[0]![PropertyNames.Id] ), "The restored ink must keep the shape's id" );
        await overlay
            .Screenshot( LocalNames.FirstUndoInkPng )
            .ConfigureAwait( false );

        await overlay
            .Chord( PropertyNames.Z, "ctrl" )
            .ConfigureAwait( false );

        var empty = Phase9Scene.Records( await app
            .Snapshot( cancellation: cancellation )
            .ConfigureAwait( false ) );

        Proof.Require( empty.Count == 0, "The second undo must remove the ink" );
        for ( var step = 0; step < 2; step++ )
        {
            await overlay
                .Chord( PropertyNames.Z, "ctrl", "shift" )
                .ConfigureAwait( false );
        }

        var redone = Phase9Scene.Records( await app
            .Snapshot( cancellation: cancellation )
            .ConfigureAwait( false ) );

        Proof.Require( Phase9Scene.Same( redone, original ), "Two redos must restore the exact ellipse" );
        await app
            .Stop( HarnessSignal.Terminate )
            .ConfigureAwait( false );

        var restored = await overlay
            .Launch( LocalNames.ShapePenRestored, arguments, cancellation: cancellation )
            .ConfigureAwait( false );

        var again = await restored
            .Snapshot( cancellation: cancellation )
            .ConfigureAwait( false );

        Proof.Require( Phase9Scene.Same( Phase9Scene.Records( again ), original ) && ShapePen( again ),
            "A restart must restore the same ellipse with Shape Pen still on" );

        await overlay
            .Screenshot( ProtocolNames.RestoredPng )
            .ConfigureAwait( false );

        await restored
            .Stop( HarnessSignal.Terminate )
            .ConfigureAwait( false );

        return new JsonObject
        {
            [LocalNames.Preview] = true,
            [LocalNames.RecognitionChip] = true,
            [LocalNames.FirstUndoRestoresSameIdInk] = true,
            [LocalNames.SecondUndoRemovesInk] = true,
            [CommandNames.Redo] = true,
            [LocalNames.RestartRetainsGeometryAndToggle] = true
        };
    }

    /// <summary>A pointer script that presses at the start of an 80 px circle and moves through 96 steps back to the start.</summary>
    private static string Circle( )
    {
        var points = Enumerable
            .Range( 0, 97 )
            .Select( step => (X: ( int ) Math.Round( 400 + 80 * Math.Cos( Math.Tau * step / 96 ) ),
                Y: ( int ) Math.Round( 320 + 80 * Math.Sin( Math.Tau * step / 96 ) )) )
            .ToArray( );

        var script = new StringBuilder( $"warp {points[0].X} {points[0].Y}\ndown" );
        foreach ( var (x, y) in points.Skip( 1 ) )
        {
            script.Append( $"\nwarp {x} {y}\nsleep 12" );
        }

        return script.ToString( );
    }

    private static bool ShapePen( AppSnapshot snapshot ) => snapshot
                                                                .Session[PropertyNames.Tools]?[LocalNames.ShapePen]
                                                                ?.GetValue<bool>( ) ==
                                                            true;
}

file static class LocalNames
{
    internal const string Ellipse = "ellipse";

    internal const string FirstUndoInkPng = "first-undo-ink.png";

    internal const string FirstUndoRestoresSameIdInk = "first_undo_restores_same_id_ink";

    internal const string LivePreviewPng = "live-preview.png";

    internal const string Phase9ShapePen = "phase9-shape-pen";

    internal const string Preview = "preview";

    internal const string RecognitionChip = "recognition_chip";

    internal const string RecognizedChipPng = "recognized-chip.png";

    internal const string RestartRetainsGeometryAndToggle = "restart_retains_geometry_and_toggle";

    internal const string SecondUndoRemovesInk = "second_undo_removes_ink";

    internal const string ShapePen = "shapePen";

    internal const string ShapePenJson = "shape-pen.json";

    internal const string ShapePenRestored = "shape-pen-restored";

    internal const string ShapePenWayscriber = "shape-pen.wayscriber";
}
