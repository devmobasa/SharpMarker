using System.Text.Json.Nodes;

namespace SharpMarker.Proofs.Demos;

internal static partial class MonitorRuntime
{
    private const int FractionalWidth = 1920;

    private const int FractionalHeight = 1080;

    private const int NegativeLeft = -1152;

    private const double FractionalScale = 5d / 3;

    private const int RotatedWidth = 1280;

    private const int RotatedHeight = 720;

    private const int QuarterTurnTransform = 1;

    private static async Task<JsonObject> OtherCaptureRefusals( OwnedOverlay overlay, OverlayApp app, CancellationToken cancellation )
    {
        await overlay
            .Gesture( "move 1300 400\nmods ctrl-alt\nscroll -3\nmods none", LayoutWidth, TestHeight, cancellation, desktop: true )
            .ConfigureAwait( false );

        var zoom = await app
            .SnapshotUntil( HasCaptureFailure, "Zoom reports its unavailable desktop capture", cancellation: cancellation )
            .ConfigureAwait( false );

        Proof.Require( zoom.State["Viewport"]!["Frozen"] is null, "Failed zoom capture must not publish frozen pixels." );
        await app
            .Snapshot( "zoom-refused.png", cancellation )
            .ConfigureAwait( false );

        await overlay
            .Palette( "all monitors" )
            .ConfigureAwait( false );

        var picture = await app
            .SnapshotUntil( HasCaptureFailure, "All-monitor capture reports unavailability", cancellation: cancellation )
            .ConfigureAwait( false );

        await app
            .Snapshot( "picture-refused.png", cancellation )
            .ConfigureAwait( false );

        await overlay
            .Palette( "Reset zoom" )
            .ConfigureAwait( false );

        return new JsonObject { ["zoom"] = Status( zoom ), ["picture"] = Status( picture ), ["frozen_pixels"] = false };
    }

    private static bool HasCaptureFailure( AppSnapshot snapshot )
    {
        var status = Status( snapshot );

        return status.Contains( "capture", StringComparison.OrdinalIgnoreCase ) || status.Contains( "compositor", StringComparison.OrdinalIgnoreCase );
    }

    private static async Task<bool> Pages( OwnedOverlay overlay, CancellationToken cancellation )
    {
        var app = await LaunchCase( overlay, "pages", true, cancellation )
            .ConfigureAwait( false );

        await overlay
            .Gesture( "move 200 350\nsleep 900\ndown\npath 300,350 400,350\nup", LayoutWidth, TestHeight, cancellation, desktop: true )
            .ConfigureAwait( false );

        await app
            .SnapshotUntil( snapshot => snapshot.Shapes.Count == 1, "TEST's own page", cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Gesture( "move 1300 450\nsleep 900", LayoutWidth, TestHeight, cancellation, desktop: true )
            .ConfigureAwait( false );

        await overlay
            .Palette( "Go to whiteboard" )
            .ConfigureAwait( false );

        await app
            .SnapshotUntil( snapshot => IsFocusedOn( snapshot, overlay.SecondOutput ) && snapshot.Shapes.Count == 0,
            "SECOND's separate empty whiteboard", cancellation: cancellation )
            .ConfigureAwait( false );

        var second = await app
            .Snapshot( cancellation: cancellation )
            .ConfigureAwait( false );

        Proof.Require( second.ActiveScene["board"]?.GetValue<string>( ) == "whiteboard", "SECOND must keep the whiteboard page." );

        await app
            .Snapshot( "page-second.png", cancellation )
            .ConfigureAwait( false );

        await overlay
            .Gesture( "move 300 450\nsleep 900", LayoutWidth, TestHeight, cancellation, desktop: true )
            .ConfigureAwait( false );

        await app
            .SnapshotUntil( snapshot => IsFocusedOn( snapshot, overlay.TestOutput ) && snapshot.Shapes.Count == 1,
            "TEST kept its separate drawing", cancellation: cancellation )
            .ConfigureAwait( false );

        await app
            .Snapshot( "page-test.png", cancellation )
            .ConfigureAwait( false );

        await app
            .Stop( )
            .ConfigureAwait( false );

        return true;
    }

    private static async Task<JsonObject> Layouts( OwnedOverlay overlay, CancellationToken cancellation )
    {
        var negative = await NegativeOrigin( overlay, cancellation )
            .ConfigureAwait( false );

        await overlay
            .AddOutput( overlay.SecondOutput, FractionalWidth, FractionalHeight, SecondLeft, scale: FractionalScale, cancellation: cancellation )
            .ConfigureAwait( false );

        var app = await LaunchCase( overlay, "layouts", false, cancellation )
            .ConfigureAwait( false );

        await overlay
            .Gesture( "move 700 350\nsleep 900\ndown\npath 800,350 900,350 1100,350 1300,350\nup",
            cancellation: cancellation, desktop: true )
            .ConfigureAwait( false );

        await app
            .SnapshotUntil( snapshot => snapshot.Shapes.Count == 1, "Fractional-scale crossing", cancellation: cancellation )
            .ConfigureAwait( false );

        await app
            .Snapshot( "fractional.png", cancellation )
            .ConfigureAwait( false );

        overlay.Keep( "fractional-outputs.json", await overlay.Nested.Monitors( cancellation ).ConfigureAwait( false ) );
        await overlay
            .AddOutput( overlay.SecondOutput, RotatedWidth, RotatedHeight, TestWidth, transform: QuarterTurnTransform, cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Gesture( "move 700 400\nsleep 900\ndown\npath 800,400 900,400 1000,400 1100,400\nup",
            cancellation: cancellation, desktop: true )
            .ConfigureAwait( false );

        await app
            .SnapshotUntil( snapshot => snapshot.Shapes.Count == 2, "Rotated-output crossing", cancellation: cancellation )
            .ConfigureAwait( false );

        overlay.Keep( "rotated-outputs.json", await overlay.Nested.Monitors( cancellation ).ConfigureAwait( false ) );
        await overlay
            .RemoveOutput( overlay.SecondOutput, cancellation )
            .ConfigureAwait( false );

        await app
            .SnapshotUntil( snapshot => MonitorSteps.Monitored( snapshot ) == 1, "KWin disconnect", cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .AddOutput( overlay.SecondOutput, SecondWidth, SecondHeight, SecondLeft, scale: SecondScale, cancellation: cancellation )
            .ConfigureAwait( false );

        await app
            .SnapshotUntil( snapshot => MonitorSteps.Monitored( snapshot ) == 2 && snapshot.Shapes.Count == 2,
            "KWin reconnect retains both strokes", cancellation: cancellation )
            .ConfigureAwait( false );

        await app
            .Snapshot( "layout-reconnected.png", cancellation )
            .ConfigureAwait( false );

        return new JsonObject
        {
            ["negative_origin"] = negative,
            ["fractional_stroke"] = true,
            ["rotated_stroke"] = true,
            ["reconnect_retains_drawing"] = true
        };
    }

    private static async Task<JsonObject> NegativeOrigin( OwnedOverlay overlay, CancellationToken cancellation )
    {
        try
        {
            await overlay
                .AddOutput( overlay.SecondOutput, FractionalWidth, FractionalHeight, NegativeLeft, scale: FractionalScale, cancellation: cancellation )
                .ConfigureAwait( false );

            return new JsonObject { ["applied"] = true };
        }
        catch ( ProofFailure failure ) when ( File.Exists( Path.Combine( overlay.Output, Compositors.ContainerCompositor.KscreenRefusalFile ) ) )
        {
            return new JsonObject { ["applied"] = false, ["reason"] = failure.Message };
        }
    }

    private static async Task<OverlayApp> LaunchCase( OwnedOverlay overlay, string name, bool ownPages, CancellationToken cancellation )
    {
        var config = overlay.Config( name + ".json", new JsonObject
        {
            ["schemaVersion"] = 1,
            ["overlay"] = new JsonObject { ["defaultMode"] = "transparent", ["useSeveralMonitors"] = true, ["pagePerMonitor"] = ownPages },
            ["session"] = new JsonObject { ["save"] = false },
            ["capture"] = new JsonObject { ["allowPortalFallback"] = false }
        } );

        return await overlay.Launch( name, ["--active", "--verbose", "--config", config], cancellation: cancellation )
            .ConfigureAwait( false );
    }
}
