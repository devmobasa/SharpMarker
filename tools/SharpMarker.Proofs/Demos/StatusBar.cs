using System.Text.Json.Nodes;
using SharpMarker.Tooling;
using ConfigTokens = global::SharpMarker.Config;
using ToolingTokens = global::SharpMarker.Tooling;

namespace SharpMarker.Proofs.Demos;

/// <summary>
/// Clicks every segment of the status bar on a whiteboard with two scenes. Each opens what it names over the running overlay, a
/// hovered segment explains itself in a tooltip, and none of the clicks draws.
/// </summary>
internal static class StatusBar
{
    internal static readonly Proof Proof = new( ProofGroups.Demo, LocalNames.StatusBar, "Click every status segment and hover one for its tooltip.",
        [ProofOptions.AppOption], [], [], Run );

    private static readonly (string Segment, string Opens)[] Clicks =
    [
        ("Scenes", "boards"), ("Background", LocalNames.ToolbarPopup), ("Color", "picker"), ("Tools", ProtocolNames.RadialMenu),
        ("Style", ProtocolNames.RadialMenu),
        ("Help", "help")
    ];

    private static async Task<JsonObject> Run( ProofOptions options, CancellationToken cancellation )
    {
        await using var overlay = await OwnedOverlay
            .Start( options, 1280, 800, cancellation: cancellation )
            .ConfigureAwait( false );

        var config = overlay.Config( LocalNames.StatusJson,
            new JsonObject
            {
                [ToolingTokens.PropertyNames.SchemaVersion] = 1,
                [PropertyNames.Overlay] = new JsonObject { [PropertyNames.DefaultMode] = "whiteboard" },
                [PropertyNames.Session] = new JsonObject { [ToolingTokens.PropertyNames.Save] = false }
            } );

        var app = await overlay
            .Launch( "app", [CliOptions.Active, CliOptions.Verbose, CliOptions.Config, config], cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Palette( "new page" )
            .ConfigureAwait( false );

        async Task<AppSnapshot> Snapshot( ) => await app
            .Snapshot( cancellation: cancellation )
            .ConfigureAwait( false );

        async Task<bool> Shows( string surface ) => (await Snapshot( )
                .ConfigureAwait( false ))
            .Ui.OfType<JsonObject>( )
            .Any( node => node[PropertyNames.Key]
                              ?.GetValue<string>( ) is { } key &&
                          (key == surface || key.StartsWith( surface + ":", StringComparison.Ordinal )) );

        var tool = Center( await Snapshot( )
            .ConfigureAwait( false ), "Tools" );

        await overlay
            .Point( $"warp {tool.X} {tool.Y}", cancellation )
            .ConfigureAwait( false );

        await OwnedOverlay
            .WaitAsync( async ( ) => (await Snapshot( )
                    .ConfigureAwait( false ))
                .Nodes( LocalNames.StatusTooltip )
                .Any( node => node[PropertyNames.Label]
                                  ?.GetValue<string>( ) ==
                              LocalNames.ToolClickToChooseAnother ), app.Process, "The tool segment's tooltip", cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Screenshot( LocalNames.HoverToolPng )
            .ConfigureAwait( false );

        var result = new JsonObject { [LocalNames.ToolTooltipAfterHover] = true };

        foreach ( var (segment, opens) in Clicks )
        {
            var point = Center( await Snapshot( )
                .ConfigureAwait( false ), segment );

            await overlay
                .Point( $"warp {point.X} {point.Y}\ndown\nup", cancellation )
                .ConfigureAwait( false );

            await OwnedOverlay
                .WaitAsync( ( ) => Shows( opens ), app.Process, $"The {segment} segment opening {opens}", cancellation: cancellation )
                .ConfigureAwait( false );

            await overlay
                .Screenshot( segment.ToLowerInvariant( ) + StorageNames.Png )
                .ConfigureAwait( false );

            await overlay
                .Press( ConfigTokens.PropertyNames.Escape )
                .ConfigureAwait( false );

            await OwnedOverlay
                .WaitAsync( async ( ) => !await Shows( opens )
                        .ConfigureAwait( false ), app.Process, $"{opens} closing", cancellation: cancellation )
                .ConfigureAwait( false );

            result[segment.ToLowerInvariant( ) + "_opens_" + opens.Replace( '-', '_' )] = true;
        }

        var final = await Snapshot( )
            .ConfigureAwait( false );

        Proof.Require( final.Shapes.Count == 0, "Clicks on the status bar must never draw, found " + final.Shapes.Count + " shapes" );
        result[ProtocolNames.NoShapeDrawn] = true;
        await app
            .Stop( HarnessSignal.Terminate )
            .ConfigureAwait( false );

        return result;
    }

    /// <summary>The middle of a status segment, from the hit area the diagnostics snapshot lists for it.</summary>
    private static (int X, int Y) Center( AppSnapshot snapshot, string segment )
    {
        var node = snapshot
                       .Nodes( LocalNames.StatusPart + segment )
                       .SingleOrDefault( ) ??
                   throw new InvalidOperationException( "The status bar shows no " + segment + " segment" );

        return (( int ) MathF.Round( (node[PropertyNames.Left]!.GetValue<float>( ) + node[PropertyNames.Right]!.GetValue<float>( )) / 2 ),
            ( int ) MathF.Round( (node[PropertyNames.Top]!.GetValue<float>( ) + node[PropertyNames.Bottom]!.GetValue<float>( )) / 2 ));
    }
}

file static class LocalNames
{
    internal const string HoverToolPng = "hover-tool.png";

    internal const string StatusBar = "status-bar";

    internal const string StatusJson = "status.json";

    internal const string StatusPart = "status-part:";

    internal const string StatusTooltip = "status:tooltip";

    internal const string ToolbarPopup = "toolbar-popup";

    internal const string ToolClickToChooseAnother = "Tool: click to choose another";

    internal const string ToolTooltipAfterHover = "tool_tooltip_after_hover";
}
