using System.Text.Json.Nodes;

namespace SharpMarker.Proofs.Demos;

/// <summary>Close a desktop client during a held stroke, then deliver a keyboard command, in Single and across monitors.</summary>
internal static partial class MonitorReclaim
{
    internal static readonly Proof Proof = new( ProofGroups.Demo, "monitor-reclaim",
        "Close a background window during drawing; the keyboard returns and Undo runs in Single and across monitors.",
        [ProofOptions.AppOption], [], [], Run );

    internal static readonly Proof ClientProof = new( ProofGroups.Demo, "monitor-client-keyboard",
        "After first use, type into a client on another output and return to the overlay without running its shortcuts in the client.",
        [ProofOptions.AppOption], [], [], RunClient );

    private const int Width = 960;

    private const int Height = 540;

    private const int PatternWidth = 320;

    private const int PatternHeight = 200;

    private const int PatternLeft = 100;

    private const int PatternTop = 100;

    private const int SecondPatternLeft = 1100;

    private const int WindowCloseSettleMilliseconds = 300;

    private static async Task<JsonObject> Run( ProofOptions options, CancellationToken cancellation ) => new( )
    {
        ["single"] = await Check( options, false, cancellation ).ConfigureAwait( false ),
        ["across"] = await Check( options, true, cancellation ).ConfigureAwait( false ),
        ["other_client"] = await CheckDesktopClient( options, cancellation ).ConfigureAwait( false )
    };

    private static async Task<JsonObject> Check( ProofOptions options, bool across, CancellationToken cancellation )
    {
        await using var overlay = await OwnedOverlay
            .Start( options, across ? "across" : "single", Width, Height, cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .AddOutput( overlay.SecondOutput, Width, Height, Width, cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .PlacePattern( PatternLeft, PatternTop, PatternWidth, PatternHeight )
            .ConfigureAwait( false );

        await overlay
            .ShowPattern( cancellation )
            .ConfigureAwait( false );

        await overlay
            .PlacePattern( SecondPatternLeft, PatternTop, PatternWidth, PatternHeight )
            .ConfigureAwait( false );

        var closing = await overlay
            .ShowPattern( cancellation )
            .ConfigureAwait( false );

        await overlay
            .Gesture( "move 300 450\nsleep 900", Width * 2, Height, cancellation, desktop: true )
            .ConfigureAwait( false );

        var config = overlay.Config( "reclaim.json", new JsonObject
        {
            ["schemaVersion"] = 1,
            ["overlay"] = new JsonObject { ["defaultMode"] = "transparent", ["useSeveralMonitors"] = across },
            ["toolbar"] = new JsonObject { ["idleFade"] = false },
            ["session"] = new JsonObject { ["save"] = false }
        } );

        var app = await overlay
            .Launch( "app", ["--active", "--verbose", "--config", config], new Dictionary<string, string> { ["WAYLAND_DEBUG"] = "client" },
                cancellation: cancellation )
            .ConfigureAwait( false );

        await PrimeKeyboard( overlay, app, cancellation )
            .ConfigureAwait( false );

        Proof.Require( app.Log.Contains( ".set_keyboard_interactivity(2)", StringComparison.Ordinal ), "The initial map supports on-demand focus." );

        await overlay
            .Point( "move 200 350\ndown\nmove 250 350\nmove 300 350", cancellation )
            .ConfigureAwait( false );

        overlay.Nested.Stop( closing );
        await Task
            .Delay( WindowCloseSettleMilliseconds, cancellation )
            .ConfigureAwait( false );

        await app
            .SnapshotUntil( Focused, "Keyboard after background window closes", cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Point( "move 350 350\nmove 400 350\nup", cancellation )
            .ConfigureAwait( false );

        await app
            .SnapshotUntil( snapshot => snapshot.Shapes.Count == 1, "The held stroke finishes", cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Chord( "z", "ctrl" )
            .ConfigureAwait( false );

        await app
            .SnapshotUntil( snapshot => snapshot.Shapes.Count == 0, "Undo delivered after the background window closed", cancellation: cancellation )
            .ConfigureAwait( false );

        await app
            .Snapshot( "reclaimed.png", cancellation )
            .ConfigureAwait( false );

        var clients = await overlay
            .Query( "clients" )
            .ConfigureAwait( false );

        var recoveries = app.Log.Split( "Reasserted the drawing keyboard claim", StringSplitOptions.None ).Length - 1;
        KeepKeyboardRequests( overlay, app );

        var facts = new JsonObject
        {
            ["stroke_finished"] = true,
            ["keyboard_undo"] = true,
            ["recoveries"] = recoveries,
            ["drawing_mode_after_first_use"] = overlay.Options.Compositor == Compositors.ContainerCompositor.Sway ? "exclusive-under-pointer" : "on-demand",
            ["native_clients"] = clients
        };

        overlay.Keep( "case.json", facts );

        return facts;
    }

    private static Task<JsonObject> RunClient( ProofOptions options, CancellationToken cancellation ) =>
        CheckDesktopClient( options, cancellation, forceKeyboardLoss: false );

    private static bool Focused( AppSnapshot snapshot ) => snapshot.State["KeyboardFocused"]?.GetValue<bool>( ) == true;

    private static async Task PrimeKeyboard( OwnedOverlay overlay, OverlayApp app, CancellationToken cancellation )
    {
        await overlay
            .Point( "move 200 350\ndown\nmove 250 350\nup", cancellation )
            .ConfigureAwait( false );

        await app
            .SnapshotUntil( Focused, "The first overlay press receives the keyboard", cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Chord( "z", "ctrl" )
            .ConfigureAwait( false );

        await app
            .SnapshotUntil( snapshot => snapshot.Shapes.Count == 0, "Undo the setup stroke", cancellation: cancellation )
            .ConfigureAwait( false );
    }

    private static void KeepKeyboardRequests( OwnedOverlay overlay, OverlayApp app )
    {
        var requests = app.Log
            .Split( '\n' )
            .Where( line => line.Contains( ".set_keyboard_interactivity(", StringComparison.Ordinal ) )
            .Select( line => ( JsonNode? ) JsonValue.Create( line.Trim( ) ) )
            .ToArray( );

        var mode = overlay.Options.Compositor == Compositors.ContainerCompositor.Sway ? "(1)" : "(2)";
        Proof.Require( HasOnlyDrawingHost( requests, mode ), "The drawing host must finish in its desktop's mode; mirrors must release their claims." );
        overlay.Keep( "keyboard-requests.json", new JsonObject { ["requests"] = new JsonArray( requests ) } );
    }

    private static bool HasOnlyDrawingHost( JsonNode?[] requests, string mode )
    {
        var last = requests
            .GroupBy( request => KeyboardSurface( request!.GetValue<string>( ) ) )
            .Select( group => group.Last( )!.GetValue<string>( ) )
            .ToArray( );

        return last.Count( line => line.EndsWith( mode, StringComparison.Ordinal ) ) == 1 &&
               last.All( line => line.EndsWith( mode, StringComparison.Ordinal ) || line.EndsWith( "(0)", StringComparison.Ordinal ) );
    }

    private static string KeyboardSurface( string request )
    {
        var start = request.IndexOf( "zwlr_layer_surface_v1", StringComparison.Ordinal );

        return request[start..request.IndexOf( '(', start )];
    }
}
