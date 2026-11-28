using System.Text.Json.Nodes;

namespace SharpMarker.Proofs.Demos;

internal static class MonitorLifecycle
{
    internal static readonly Proof Proof = new( ProofGroups.Demo, "monitor-lifecycle",
        "Daemon show/hide, disable every output, and reconnect without changing the stored drawing.", [ProofOptions.AppOption], [], [], Run );

    private const int Width = 960;

    private const int Height = 540;

    private const int ControlExitSeconds = 15;

    private static async Task<JsonObject> Run( ProofOptions options, CancellationToken cancellation )
    {
        await using var overlay = await OwnedOverlay
            .Start( options, Width, Height, cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .AddOutput( overlay.SecondOutput, Width, Height, Width, cancellation: cancellation )
            .ConfigureAwait( false );

        var app = await LaunchDaemon( overlay, cancellation )
            .ConfigureAwait( false );

        await ShowHide( overlay, app, cancellation )
            .ConfigureAwait( false );

        var enabled = await DisconnectAll( overlay, app, cancellation )
            .ConfigureAwait( false );

        await Reconnect( overlay, app, enabled == 0, cancellation )
            .ConfigureAwait( false );

        var zero = enabled == 0 ? "Proved" : "Not measurable here: KScreen refuses all-disabled configurations; see kscreen-disable.json.";

        return new JsonObject
        {
            ["show_hide"] = true,
            ["enabled_after_disable_request"] = enabled,
            ["zero_outputs"] = zero,
            ["reconnect_drawing_and_keyboard"] = true
        };
    }

    private static async Task<OverlayApp> LaunchDaemon( OwnedOverlay overlay, CancellationToken cancellation )
    {
        var config = overlay.Config( "lifecycle.json", new JsonObject
        {
            ["schemaVersion"] = 1,
            ["overlay"] = new JsonObject { ["defaultMode"] = "transparent", ["useSeveralMonitors"] = true },
            ["session"] = new JsonObject { ["save"] = false },
            ["daemon"] = new JsonObject { ["activationDebounceMs"] = 0 }
        } );

        var app = await overlay
            .Launch( "daemon", ["--daemon", "--verbose", "--config", config], mapped: false, cancellation: cancellation )
            .ConfigureAwait( false );

        // A diagnostic answer proves the owner loop and activation endpoint are ready before the first control request.
        await app
            .Snapshot( cancellation: cancellation )
            .ConfigureAwait( false );

        return app;
    }

    private static async Task ShowHide( OwnedOverlay overlay, OverlayApp app, CancellationToken cancellation )
    {
        await Toggle( overlay, "show", cancellation )
            .ConfigureAwait( false );

        await app
            .SnapshotUntil( Shown, "Both monitors shown", cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Point( "move 200 350\ndown\nmove 250 350\nmove 300 350\nup", cancellation )
            .ConfigureAwait( false );

        await app
            .SnapshotUntil( snapshot => snapshot.Shapes.Count == 1, "Stored drawing before hide", cancellation: cancellation )
            .ConfigureAwait( false );

        await Toggle( overlay, "hide", cancellation )
            .ConfigureAwait( false );

        await app
            .SnapshotUntil( snapshot => !Mapped( snapshot ), "Every overlay host hidden", cancellation: cancellation )
            .ConfigureAwait( false );

        await Toggle( overlay, "show-again", cancellation )
            .ConfigureAwait( false );

        await app
            .SnapshotUntil( DrawingOnBoth, "Drawing restored on show", cancellation: cancellation )
            .ConfigureAwait( false );
    }

    private static async Task<int> DisconnectAll( OwnedOverlay overlay, OverlayApp app, CancellationToken cancellation )
    {
        await overlay
            .RemoveOutput( overlay.SecondOutput, cancellation )
            .ConfigureAwait( false );

        await app
            .SnapshotUntil( snapshot => MonitorSteps.Monitored( snapshot ) == 1, "One output left", cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .RemoveOutput( overlay.TestOutput, cancellation )
            .ConfigureAwait( false );

        var outputs = await overlay.Nested
            .Monitors( cancellation )
            .ConfigureAwait( false );

        overlay.Keep( "zero-outputs.json", outputs );
        var enabled = overlay.Options.Compositor == "hyprland" ? outputs.Count : EnabledContainerOutputs( outputs );
        if ( enabled == 0 )
        {
            await app
                .SnapshotUntil( snapshot => !Mapped( snapshot ), "No stale overlay after the final output disappears", cancellation: cancellation )
                .ConfigureAwait( false );
        }
        else
        {
            Proof.Require( overlay.Options.Compositor == "kwin", "The owned compositor must confirm zero enabled outputs." );
            await app
                .SnapshotUntil( DrawingOnOne, "The refused all-disabled configuration leaves the showing intact", cancellation: cancellation )
                .ConfigureAwait( false );
        }

        return enabled;
    }

    private static async Task Reconnect( OwnedOverlay overlay, OverlayApp app, bool show, CancellationToken cancellation )
    {
        await overlay
            .AddOutput( overlay.TestOutput, Width, Height, 0, cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .AddOutput( overlay.SecondOutput, Width, Height, Width, cancellation: cancellation )
            .ConfigureAwait( false );

        if ( show )
        {
            await Toggle( overlay, "show-after-reconnect", cancellation )
                .ConfigureAwait( false );
        }

        await app
            .SnapshotUntil( DrawingOnBoth, "Reconnect preserves the drawing", cancellation: cancellation )
            .ConfigureAwait( false );

        await app
            .Snapshot( "reconnected.png", cancellation )
            .ConfigureAwait( false );

        await overlay
            .Chord( "z", "ctrl" )
            .ConfigureAwait( false );

        await app
            .SnapshotUntil( snapshot => snapshot.Shapes.Count == 0, "The restored showing accepts keyboard Undo", cancellation: cancellation )
            .ConfigureAwait( false );
    }

    private static bool Mapped( AppSnapshot snapshot ) => snapshot.State["OverlayMapped"]?.GetValue<bool>( ) == true;

    private static int EnabledContainerOutputs( JsonArray outputs ) =>
        outputs.Count( node => node?["active"]?.GetValue<bool>( ) == true || node?["enabled"]?.GetValue<bool>( ) == true );

    private static bool Shown( AppSnapshot snapshot ) => Mapped( snapshot ) && MonitorSteps.Monitored( snapshot ) == 2;

    private static bool DrawingOnBoth( AppSnapshot snapshot ) => Shown( snapshot ) && snapshot.Shapes.Count == 1;

    private static bool DrawingOnOne( AppSnapshot snapshot ) => Mapped( snapshot ) && MonitorSteps.Monitored( snapshot ) == 1 && snapshot.Shapes.Count == 1;

    private static async Task Toggle( OwnedOverlay overlay, string name, CancellationToken cancellation )
    {
        var client = await overlay
            .Launch( name, ["--toggle"], diagnostics: false, mapped: false, cancellation: cancellation )
            .ConfigureAwait( false );

        var exit = await client
            .Exit( ControlExitSeconds )
            .ConfigureAwait( false );

        Proof.Require( exit == 0, "The private daemon toggle must succeed." );
    }
}
