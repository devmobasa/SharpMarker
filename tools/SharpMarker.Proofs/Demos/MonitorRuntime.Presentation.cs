using System.Text.Json.Nodes;

namespace SharpMarker.Proofs.Demos;

internal static partial class MonitorRuntime
{
    private const int DimSampleX = 30;

    private const int DimSampleY = 200;

    private static async Task<JsonObject> PresentationFrames( OwnedOverlay overlay, OverlayApp app, CancellationToken cancellation )
    {
        await overlay
            .Press( "l" )
            .ConfigureAwait( false );

        await overlay
            .Gesture( "move 1300 400\nsleep 300", LayoutWidth, TestHeight, cancellation, desktop: true )
            .ConfigureAwait( false );

        var laser = await app
            .Snapshot( "laser-frame.png", cancellation )
            .ConfigureAwait( false );

        Proof.Require( laser.Nodes( "pointer-effect" ).Any( ), "The application must paint its laser on SECOND." );
        using var laserPixels = Png.Load( laser.Image );
        var before = laserPixels.GetPixel( DimSampleX, DimSampleY ).Alpha;
        await overlay
            .Chord( "f", "shift" )
            .ConfigureAwait( false );

        await overlay
            .Gesture( "move 1300 400\nsleep 300", LayoutWidth, TestHeight, cancellation, desktop: true )
            .ConfigureAwait( false );

        var spotlight = await app
            .Snapshot( "spotlight-frame.png", cancellation )
            .ConfigureAwait( false );

        using var spotlightPixels = Png.Load( spotlight.Image );
        var after = spotlightPixels.GetPixel( DimSampleX, DimSampleY ).Alpha;
        Proof.Require( after > before, "The application's spotlight must dim the area away from its opening." );

        return new JsonObject
        {
            ["laser_node"] = true,
            ["far_alpha_before"] = before,
            ["far_alpha_spotlight"] = after,
            ["evidence"] = "Application frames only; no KWin composed pixels are claimed."
        };
    }
}
