using System.Text.Json;
using System.Text.Json.Nodes;
using SharpMarker.Config;
using SharpMarker.Tooling;
using ConfigTokens = global::SharpMarker.Config;
using ToolingTokens = global::SharpMarker.Tooling;

namespace SharpMarker.Proofs.Demos;

/// <summary>Draws every arrow style with end and both heads and numbering, then bends the curve and proves undo, redo and restart.</summary>
internal static class Phase9Arrows
{
    internal static readonly Proof Proof = new( ProofGroups.Demo, LocalNames.Phase9Arrows, "Draw all arrow styles and heads; prove bend, undo and restart.",
        [ProofOptions.AppOption], [], [], Run );

    private static readonly string[] Styles = ["Standard", "Pointy", "Curved", "Standard", "Pointy", "Curved"];

    private static readonly string[] Heads = ["End", "End", "End", "Both", "Both", "Both"];

    private static readonly string[] Labels = ["1", "2", "3", "4", "5", "6"];

    /// <summary>The bend that a 20 px drag of the last curved arrow's handle gives, calculated independently of the application.</summary>
    private const double ExpectedBend = 0.475839;

    private static readonly JsonSerializerOptions Indented = new( ) { WriteIndented = true };

    private static async Task<JsonObject> Run( ProofOptions options, CancellationToken cancellation )
    {
        await using var overlay = await OwnedOverlay
            .Start( options, 1280, 720, cancellation: cancellation )
            .ConfigureAwait( false );

        var config = overlay.Config( LocalNames.ArrowsJson,
            new JsonObject
            {
                [ToolingTokens.PropertyNames.SchemaVersion] = 1,
                [PropertyNames.Overlay] = new JsonObject { [PropertyNames.DefaultMode] = "whiteboard" },
                [PropertyNames.Session] = new JsonObject { [ToolingTokens.PropertyNames.Save] = true, [ToolingTokens.PropertyNames.AutosaveSeconds] = 60 },
                [ConfigTokens.PropertyNames.Keybindings] = new JsonObject
                {
                    [CommandIds.ToolArrow] = new JsonArray( "F10" ),
                    [CommandIds.ArrowArrowStyleStandard] = new JsonArray( "F1" ),
                    [CommandIds.ArrowArrowStylePointy] = new JsonArray( "F2" ),
                    [CommandIds.ArrowArrowStyleCurved] = new JsonArray( "F3" ),
                    [CommandIds.ArrowArrowHeadsBoth] = new JsonArray( "F4" ),
                    [CommandIds.ArrowArrowHeadsEnd] = new JsonArray( "Shift+F4" ),
                    [CommandIds.ArrowToggleNumberedArrows] = new JsonArray( "F8" ),
                    [CommandIds.ToolSelect] = new JsonArray( "F9" ),
                    [CommandIds.EditOpenSelectionProperties] = new JsonArray( "F12" )
                }
            } );

        string[] arguments =
        [
            CliOptions.Active, CliOptions.Verbose, CliOptions.Config, config, CliOptions.Session,
            overlay.Private( ConfigTokens.EnvironmentNames.XDGSTATEHOME, LocalNames.ArrowsWayscriber )
        ];

        var app = await overlay
            .Launch( "arrows", arguments, cancellation: cancellation )
            .ConfigureAwait( false );

        var original = await DrawArrows( overlay, app, cancellation )
            .ConfigureAwait( false );

        await overlay
            .Screenshot( LocalNames.StylesAndHeadsPng )
            .ConfigureAwait( false );

        // Select the last curved arrow, then drag its bend handle 20 px down.
        await overlay
            .Press( PropertyNames.F9 )
            .ConfigureAwait( false );

        await overlay
            .Point( "warp 961 466\ndown\nup", cancellation )
            .ConfigureAwait( false );

        await overlay
            .Point( "warp 961 466\ndown\nwarp 961 486\nup", cancellation )
            .ConfigureAwait( false );

        var data = await app
            .Snapshot( cancellation: cancellation )
            .ConfigureAwait( false );

        await File
            .WriteAllTextAsync( Path.Combine( overlay.Output, LocalNames.BendSnapshotJson ), data.Session.ToJsonString( Indented ), cancellation )
            .ConfigureAwait( false );

        var edited = Phase9Scene.Records( data );
        var bend = Phase9Scene
            .Geometry( data, edited[^1] )[LocalNames.Bend]
            ?.GetValue<double>( );

        Proof.Require( bend is { } value && Math.Abs( value - ExpectedBend ) < 0.001, $"The bend handle must bend the curve to {ExpectedBend}, found {bend}" );
        await overlay
            .Screenshot( LocalNames.BendHandlePng )
            .ConfigureAwait( false );

        await overlay
            .Chord( PropertyNames.Z, "ctrl" )
            .ConfigureAwait( false );

        await app
            .SnapshotUntil( snapshot => Phase9Scene.Same( Phase9Scene.Records( snapshot ), original ), "Undo must restore the unbent arrows exactly",
                cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Chord( PropertyNames.Z, "ctrl", "shift" )
            .ConfigureAwait( false );

        await app
            .SnapshotUntil( snapshot => Phase9Scene.Same( Phase9Scene.Records( snapshot ), edited ), "Redo must restore the bent arrow exactly",
                cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Press( PropertyNames.F12 )
            .ConfigureAwait( false );

        await overlay
            .Screenshot( ProtocolNames.PropertiesPng )
            .ConfigureAwait( false );

        await overlay
            .Press( ConfigTokens.PropertyNames.Escape )
            .ConfigureAwait( false );

        await app
            .Stop( HarnessSignal.Terminate )
            .ConfigureAwait( false );

        var restored = await overlay
            .Launch( LocalNames.ArrowsRestored, arguments, cancellation: cancellation )
            .ConfigureAwait( false );

        var again = await restored
            .Snapshot( cancellation: cancellation )
            .ConfigureAwait( false );

        Proof.Require( Phase9Scene.Same( Phase9Scene.Records( again ), edited ), "A restart must restore the same arrows and bend" );
        await overlay
            .Screenshot( ProtocolNames.RestoredPng )
            .ConfigureAwait( false );

        await restored
            .Stop( HarnessSignal.Terminate )
            .ConfigureAwait( false );

        return new JsonObject
        {
            [LocalNames.ThreeStyles] = true,
            [LocalNames.BothHeads] = true,
            [LocalNames.Numbering] = true,
            [LocalNames.BendHandle] = true,
            [ProtocolNames.UndoRedo] = true,
            [ProtocolNames.RestartRetainsGeometry] = true
        };
    }

    /// <summary>
    /// Draws two numbered rows of the three styles, the first with a head at the end and the second with heads at both ends, and
    /// returns the records once their styles, heads and numbers are checked.
    /// </summary>
    private static async Task<JsonArray> DrawArrows( OwnedOverlay overlay, OverlayApp app, CancellationToken cancellation )
    {
        await overlay
            .Press( PropertyNames.F10 )
            .ConfigureAwait( false );

        await overlay
            .Press( PropertyNames.F8 )
            .ConfigureAwait( false );

        string[] styleKeys = ["F1", "F2", "F3"];
        for ( var row = 0; row < 2; row++ )
        {
            if ( row == 0 )
            {
                await overlay
                    .Chord( PropertyNames.F4, "shift" )
                    .ConfigureAwait( false );
            }
            else
            {
                await overlay
                    .Press( PropertyNames.F4 )
                    .ConfigureAwait( false );
            }

            for ( var column = 0; column < styleKeys.Length; column++ )
            {
                await overlay
                    .Press( styleKeys[column] )
                    .ConfigureAwait( false );

                var left = 260 + column * 310;
                var top = 260 + row * 170;
                await overlay
                    .Point( $"warp {left} {top}\ndown\nwarp {left + 170} {top + 30}\nup", cancellation )
                    .ConfigureAwait( false );
            }
        }

        var data = await app
            .Snapshot( cancellation: cancellation )
            .ConfigureAwait( false );

        var records = Phase9Scene.Records( data );
        Proof.Require( records.Count == 6, "Six arrows must be drawn, found " + records.Count );
        var geometry = records
            .Select( record => Phase9Scene.Geometry( data, record ) )
            .ToArray( );

        var styles = Phase9Scene.Texts( geometry, "arrowStyle" );
        Proof.Require( styles.SequenceEqual( Styles ), "Each row must hold Standard, Pointy and Curved arrows: " + string.Join( ", ", styles ) );
        var heads = Phase9Scene.Texts( geometry, "heads" );
        Proof.Require( heads.SequenceEqual( Heads ), "The first row must have end heads and the second both heads: " + string.Join( ", ", heads ) );
        var labels = Phase9Scene.Texts( geometry, "label" );
        Proof.Require( labels.SequenceEqual( Labels ), "Numbered arrows must be labelled 1 to 6: " + string.Join( ", ", labels ) );
        Proof.Require( geometry.All( item => item[LocalNames.LabelSize]
                                                 ?.GetValue<double>( ) ==
                                             12 ), "Every arrow label must be 12 px: " + string.Join( ", ", Phase9Scene.Texts( geometry, "labelSize" ) ) );

        return records;
    }
}

file static class LocalNames
{
    internal const string ArrowsJson = "arrows.json";

    internal const string ArrowsRestored = "arrows-restored";

    internal const string ArrowsWayscriber = "arrows.wayscriber";

    internal const string Bend = "bend";

    internal const string BendHandle = "bend_handle";

    internal const string BendHandlePng = "bend-handle.png";

    internal const string BendSnapshotJson = "bend-snapshot.json";

    internal const string BothHeads = "both_heads";

    internal const string LabelSize = "labelSize";

    internal const string Numbering = "numbering";

    internal const string Phase9Arrows = "phase9-arrows";

    internal const string StylesAndHeadsPng = "styles-and-heads.png";

    internal const string ThreeStyles = "three_styles";
}
