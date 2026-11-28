using System.Text.Json.Nodes;

namespace SharpMarker.Proofs.Demos;

internal static partial class BoardBadge
{
    private static async Task ZoomClearance( OwnedOverlay overlay, OverlayApp app, string corner, CancellationToken cancellation )
    {
        await overlay
            .Palette( "Toggle toolbar" )
            .ConfigureAwait( false );

        await overlay
            .Palette( "Zoom in" )
            .ConfigureAwait( false );

        var before = await app
            .SnapshotUntil( snapshot => !snapshot
                                            .Nodes( PropertyNames.ToolbarToolsPanel )
                                            .Any( ) &&
                                        snapshot
                                            .Nodes( LocalNames.ZoomPill )
                                            .Any( ), "Zoomed badge with toolbar hidden", cancellation: cancellation )
            .ConfigureAwait( false );

        var zoom = before
            .Nodes( LocalNames.ZoomPill )
            .Single( );

        var x = ( int ) zoom[PropertyNames.Right]!.GetValue<float>( ) - 12;
        var y = ( int ) zoom[PropertyNames.Top]!.GetValue<float>( ) - 48;
        await overlay
            .Point( $"warp 640 400\ndown\nmove {x} {y}", cancellation )
            .ConfigureAwait( false );

        foreach ( var delay in new[] { 0, 15, 35, 70, 150 } )
        {
            await Task
                .Delay( delay, cancellation )
                .ConfigureAwait( false );

            var frame = await app
                .Snapshot( cancellation: cancellation )
                .ConfigureAwait( false );

            var badge = frame
                .Nodes( PropertyNames.BoardBadge )
                .Single( );

            foreach ( var node in frame
                         .Ui.OfType<JsonObject>( )
                         .Where( ChromeObstacle ) )
            {
                Proof.Require( !Overlap( badge, node ), "The drawn badge must clear " + node[PropertyNames.Key] );
            }
        }

        await overlay
            .Screenshot( corner + LocalNames.ZoomClearancePng )
            .ConfigureAwait( false );

        await overlay
            .Point( "up", cancellation )
            .ConfigureAwait( false );

        // The next app in this owned profile must inherit the same toolbar preference as before this check.
        await overlay
            .Palette( "Toggle toolbar" )
            .ConfigureAwait( false );
    }

    private static bool ChromeObstacle( JsonObject node ) => node[PropertyNames.Key]
                                                                 ?.GetValue<string>( ) is { } key &&
                                                             (key.StartsWith( ProtocolNames.Toolbar, StringComparison.Ordinal ) ||
                                                              key == TokenNames.Status ||
                                                              key.StartsWith( ProtocolNames.ZoomPill, StringComparison.Ordinal ) ||
                                                              key.StartsWith( ProtocolNames.InputHud, StringComparison.Ordinal ) ||
                                                              key == LocalNames.HelpPanel);

    private static bool Overlap( JsonNode a, JsonNode b ) =>
        MathF.Max( a[PropertyNames.Left]!.GetValue<float>( ), b[PropertyNames.Left]!.GetValue<float>( ) ) <
        MathF.Min( a[PropertyNames.Right]!.GetValue<float>( ), b[PropertyNames.Right]!.GetValue<float>( ) ) &&
        MathF.Max( a[PropertyNames.Top]!.GetValue<float>( ), b[PropertyNames.Top]!.GetValue<float>( ) ) <
        MathF.Min( a[PropertyNames.Bottom]!.GetValue<float>( ), b[PropertyNames.Bottom]!.GetValue<float>( ) );
}

file static class LocalNames
{
    internal const string HelpPanel = "help:panel";

    internal const string ZoomClearancePng = "-zoom-clearance.png";

    internal const string ZoomPill = "zoom-pill";
}
