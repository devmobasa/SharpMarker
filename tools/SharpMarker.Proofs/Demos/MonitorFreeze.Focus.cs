namespace SharpMarker.Proofs.Demos;

/// <summary>Records the product's confirmed keyboard and the compositor's window focus around the failing Sway transition.</summary>
internal static partial class MonitorFreeze
{
    private static async Task RecordFocus( OwnedOverlay overlay, OverlayApp app, string stage, CancellationToken cancellation )
    {
        await app
            .Snapshot( stage + ".png", cancellation )
            .ConfigureAwait( false );

        var clients = await overlay
            .Query( "clients" )
            .ConfigureAwait( false );
        if ( clients is null )
        {
            throw new IOException( "The compositor returned no client query." );
        }

        overlay.Keep( stage + ".clients.json", clients );
    }
}
