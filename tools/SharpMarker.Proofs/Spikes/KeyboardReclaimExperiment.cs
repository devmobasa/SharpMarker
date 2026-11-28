using System.Text.Json.Nodes;

namespace SharpMarker.Proofs.Spikes;

/// <summary>Measures keyboard-state requests after native focus loss without changing pointer focus or the surface mapping.</summary>
internal static class KeyboardReclaimExperiment
{
    internal static readonly Proof Proof = new( ProofGroups.Spike, "keyboard-reclaim",
        "Observe on-demand recovery requests while the pointer remains on an overlay fixture; this is not product acceptance.", [], [], [], Run );

    private const int Width = 960;

    private const int Height = 540;

    private const int SettlingMilliseconds = 300;

    private enum Variant
    {
        Recommit,
        NoneDemand,
        ExclusiveDemand,
        SettledExclusiveDemand,
        ExclusiveNoneDemand
    }

    private static async Task<JsonObject> Run( ProofOptions options, CancellationToken cancellation )
    {
        await using var overlay = await OwnedOverlay
            .Start( options, Width, Height, cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .AddOutput( overlay.SecondOutput, Width, Height, Width, cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay.PlacePattern( 1100, 100, 320, 200 )
            .ConfigureAwait( false );

        await overlay.ShowPattern( cancellation )
            .ConfigureAwait( false );

        var client = await MonitorClient.Start( overlay, 2, cancellation )
            .ConfigureAwait( false );

        await client.Send( "keyboard 1 none", cancellation )
            .ConfigureAwait( false );

        var variants = new JsonArray( );
        foreach ( var variant in Enum.GetValues<Variant>( ) )
        {
            variants.Add( await Observe( overlay, client, variant, cancellation ).ConfigureAwait( false ) );
        }

        await client.Finish( cancellation )
            .ConfigureAwait( false );

        return new JsonObject { ["observation_only"] = true, ["variants"] = variants };
    }

    private static async Task<JsonObject> Observe( OwnedOverlay overlay, MonitorClient client, Variant variant, CancellationToken cancellation )
    {
        await overlay.Gesture( "move 200 350\ndown\nup", Width * 2, Height, cancellation, desktop: true )
            .ConfigureAwait( false );

        var mark = await client.Mark( cancellation )
            .ConfigureAwait( false );

        await overlay.FocusPatternWithoutPointerWarp( )
            .ConfigureAwait( false );

        var lost = await client.Since( mark, cancellation )
            .ConfigureAwait( false );

        Proof.Require( lost.Any( line => MonitorClient.Name( line ) == "keyboard.leave" && MonitorClient.Surface( line ) == 0 ),
            "The fixture must lose confirmed keyboard focus." );
        Proof.Require( !lost.Any( line => MonitorClient.Name( line ) == "pointer.leave" ), "The pointer must stay on the fixture." );

        if ( variant != Variant.Recommit )
        {
            await client.Send( "keyboard 0 none", cancellation )
                .ConfigureAwait( false );
        }

        if ( variant is not (Variant.Recommit or Variant.NoneDemand) )
        {
            await client.Send( "keyboard 0 exclusive", cancellation )
                .ConfigureAwait( false );

            if ( variant == Variant.SettledExclusiveDemand )
            {
                await Task.Delay( SettlingMilliseconds, cancellation )
                    .ConfigureAwait( false );
            }

            if ( variant == Variant.ExclusiveNoneDemand )
            {
                await client.Send( "keyboard 0 none", cancellation )
                    .ConfigureAwait( false );
            }
        }

        await client.Send( "keyboard 0 on-demand", cancellation )
            .ConfigureAwait( false );

        var events = await client.Since( mark, cancellation )
            .ConfigureAwait( false );

        var observations = events
            .Select( line => ( JsonNode? ) line.DeepClone( ) )
            .ToArray( );

        var last = events.LastOrDefault( line => MonitorClient.Name( line ) is "keyboard.enter" or "keyboard.leave" );

        return new JsonObject
        {
            ["variant"] = variant.ToString( ),
            ["pointer_stayed"] = !events.Any( line => MonitorClient.Name( line ) == "pointer.leave" ),
            ["keyboard_focused_afterwards"] = last is not null && MonitorClient.Name( last ) == "keyboard.enter" && MonitorClient.Surface( last ) == 0,
            ["events"] = new JsonArray( observations )
        };
    }
}
