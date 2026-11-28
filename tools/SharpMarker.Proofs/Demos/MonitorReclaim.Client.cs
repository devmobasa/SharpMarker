using System.Text.Json.Nodes;

namespace SharpMarker.Proofs.Demos;

internal static partial class MonitorReclaim
{
    private const string ClientKeyTrace = "client-keys.txt";

    private const int ClientClickX = SecondPatternLeft + PatternWidth / 2;

    private const int ClientClickY = PatternTop + PatternHeight / 2;

    private const int NextFocusAttemptMilliseconds = 1100;

    private static async Task<JsonObject> CheckDesktopClient( ProofOptions options, CancellationToken cancellation, bool forceKeyboardLoss = true )
    {
        await using var overlay = await OwnedOverlay
            .Start( options, "client", Width, Height, cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .AddOutput( overlay.SecondOutput, Width, Height, Width, cancellation: cancellation )
            .ConfigureAwait( false );

        var keyTrace = ConfigureClientKeys( overlay );
        await overlay
            .PlacePattern( SecondPatternLeft, PatternTop, PatternWidth, PatternHeight )
            .ConfigureAwait( false );

        var client = await overlay
            .ShowPattern( cancellation )
            .ConfigureAwait( false );

        await overlay
            .Gesture( "move 200 350", Width * 2, Height, cancellation, desktop: true )
            .ConfigureAwait( false );

        var config = overlay.Config( "client.json", new JsonObject
        {
            ["schemaVersion"] = 1,
            ["overlay"] = new JsonObject { ["defaultMode"] = "transparent" },
            ["toolbar"] = new JsonObject { ["idleFade"] = false },
            ["session"] = new JsonObject { ["save"] = false }
        } );
        var app = await overlay
            .Launch( "app", ["--active", "--verbose", "--config", config], new Dictionary<string, string> { ["WAYLAND_DEBUG"] = "client" },
                cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Point( "move 200 350\ndown\nmove 300 350\nup", cancellation )
            .ConfigureAwait( false );

        await overlay
            .Palette( "Rectangle tool" )
            .ConfigureAwait( false );

        var before = await app
            .Snapshot( "before-client.png", cancellation )
            .ConfigureAwait( false );

        Proof.Require( before.Session["tools"]?["currentTool"]?.GetValue<string>( ) == "Rectangle", "The overlay must first select Rectangle." );
        Proof.Require( before.Shapes.Count == 1, "The overlay must first complete its stroke." );

        var recovered = false;
        if ( forceKeyboardLoss )
        {
            recovered = await ForceKeyboardLoss( overlay, app, cancellation )
                .ConfigureAwait( false );
        }

        // The client click must stand on its pointer leave, not on the fight guard blocking a second loss.
        await Task
            .Delay( NextFocusAttemptMilliseconds, cancellation )
            .ConfigureAwait( false );

        await overlay
            .Gesture( $"move {ClientClickX} {ClientClickY}\ndown\nup", Width * 2, Height, cancellation, desktop: true )
            .ConfigureAwait( false );

        await overlay
            .Key( ["f"] )
            .ConfigureAwait( false );

        await OwnedOverlay
            .Wait( ( ) => File.Exists( keyTrace ) && File.ReadAllText( keyTrace ) == "f", client,
                "The other-output client receives f", cancellation: cancellation )
            .ConfigureAwait( false );

        var after = await app
            .SnapshotUntil( snapshot => !Focused( snapshot ), "The client keeps the keyboard", cancellation: cancellation )
            .ConfigureAwait( false );

        Proof.Require( JsonNode.DeepEquals( before.Session["tools"], after.Session["tools"] ), "Typing in the client must not select a Wayscriber tool." );
        Proof.Require( before.Shapes.Count == after.Shapes.Count, "Typing in the client must not change the drawing." );
        File.Copy( keyTrace, Path.Combine( overlay.Output, ClientKeyTrace ) );

        await overlay
            .Gesture( "move 200 350\ndown\nup", Width * 2, Height, cancellation, desktop: true )
            .ConfigureAwait( false );

        await app
            .SnapshotUntil( Focused, "The next overlay press gets its keyboard back", cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Chord( "f" )
            .ConfigureAwait( false );

        await app
            .SnapshotUntil( snapshot => snapshot.Session["tools"]?["currentTool"]?.GetValue<string>( ) == "Pen",
                "A shortcut after returning to the overlay", cancellation: cancellation )
            .ConfigureAwait( false );

        KeepKeyboardRequests( overlay, app );

        var facts = new JsonObject
        {
            ["after_first_use"] = true,
            ["other_output_client_received"] = "f",
            ["overlay_command_ran"] = false,
            ["next_overlay_press_and_shortcut"] = true
        };

        if ( forceKeyboardLoss )
        {
            facts["native_drawing_keyboard_recovery"] = recovered;
        }

        return facts;
    }

    private static async Task<bool> ForceKeyboardLoss( OwnedOverlay overlay, OverlayApp app, CancellationToken cancellation )
    {
        var recoveries = app.Log.Split( "Reasserted the drawing keyboard claim", StringSplitOptions.None ).Length;
        await overlay
            .FocusPatternWithoutPointerWarp( )
            .ConfigureAwait( false );

        await OwnedOverlay
            .Wait( ( ) => app.Log.Split( "Reasserted the drawing keyboard claim", StringSplitOptions.None ).Length > recoveries,
                app.Process, "Native focus loss while the pointer stays on the overlay", cancellation: cancellation )
            .ConfigureAwait( false );

        await app
            .SnapshotUntil( Focused, "Drawing keyboard recovered after a native switch", cancellation: cancellation )
            .ConfigureAwait( false );

        return true;
    }

    private static string ConfigureClientKeys( OwnedOverlay overlay )
    {
        var folder = Path.Combine( overlay.Environment["XDG_CONFIG_HOME"], "imv" );
        Directory.CreateDirectory( folder );
        var keyTrace = overlay.Private( "TMPDIR", ClientKeyTrace );
        var config = "[options]\nsuppress_default_binds = true\n[binds]\nf = exec printf f >> '" + keyTrace + "'\n";
        File.WriteAllText( Path.Combine( folder, "config" ), config );

        return keyTrace;
    }
}
