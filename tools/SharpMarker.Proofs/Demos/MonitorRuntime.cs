using System.Text.Json.Nodes;

namespace SharpMarker.Proofs.Demos;

/// <summary>Input and visible refusal evidence when virtual QPainter cannot provide compositor screenshots.</summary>
internal static partial class MonitorRuntime
{
    internal static readonly Proof Proof = new( ProofGroups.Demo, "monitor-runtime",
        "Two-output runtime state: crossing, undo, focus transfer and visible capture refusal without screencopy.",
        [ProofOptions.AppOption], [], [], Run );

    private const int TestWidth = 960;

    private const int TestHeight = 540;

    private const int LayoutWidth = 1640;

    private const int SecondLeft = 1000;

    private const int SecondWidth = 1280;

    private const int SecondHeight = 1080;

    private const int SecondScale = 2;

    private static async Task<JsonObject> Run( ProofOptions options, CancellationToken cancellation )
    {
        await using var overlay = await OwnedOverlay.Start( options, TestWidth, TestHeight, cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay.AddOutput( overlay.SecondOutput, SecondWidth, SecondHeight, SecondLeft, scale: SecondScale, cancellation: cancellation )
            .ConfigureAwait( false );

        var settings = new JsonObject
        {
            ["schemaVersion"] = 1,
            ["overlay"] = new JsonObject { ["defaultMode"] = "transparent", ["useSeveralMonitors"] = true },
            ["toolbar"] = new JsonObject { ["idleFade"] = false },
            ["session"] = new JsonObject { ["save"] = false },
            ["capture"] = new JsonObject { ["allowPortalFallback"] = false }
        };

        var config = overlay.Config( "runtime.json", settings );
        var app = await overlay
            .Launch( "runtime", ["--active", "--verbose", "--config", config], cancellation: cancellation )
            .ConfigureAwait( false );

        await app.SnapshotUntil( snapshot => MonitorSteps.Monitored( snapshot ) == 2, "Two output hosts", cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay.Gesture( "move 700 350\nsleep 150\ndown\npath 800,350 900,350 980,350 1100,350 1300,350\nup", LayoutWidth, TestHeight,
            cancellation, desktop: true )
                .ConfigureAwait( false );

        await app
            .SnapshotUntil( snapshot => snapshot.Shapes.Count == 1, "One crossing stroke", cancellation: cancellation )
            .ConfigureAwait( false );

        var stroke = await app
            .Snapshot( "crossing.png", cancellation )
            .ConfigureAwait( false );

        Proof.Require( stroke.State["UndoSteps"]?.GetValue<int>( ) == 1, "A crossing stroke must be one undo step." );
        await overlay
            .Gesture( "move 1300 450\nsleep 900", LayoutWidth, TestHeight, cancellation, desktop: true )
            .ConfigureAwait( false );

        await app.SnapshotUntil( snapshot => IsFocusedOn( snapshot, overlay.SecondOutput ), "Confirmed keyboard on the pointer's output",
            cancellation: cancellation )
                .ConfigureAwait( false );

        await overlay
            .Chord( "z", "ctrl" )
            .ConfigureAwait( false );

        await app.SnapshotUntil( snapshot => snapshot.Shapes.Count == 0, "One keyboard undo removes the crossing stroke", cancellation: cancellation )
            .ConfigureAwait( false );

        var focused = await app
            .Snapshot( "focused-second.png", cancellation )
            .ConfigureAwait( false );

        var facts = new JsonObject
        {
            ["one_crossing_stroke_one_undo"] = true,
            ["keyboard_follows_pointer"] = IsFocusedOn( focused, overlay.SecondOutput ),
            ["render_evidence"] = "Application frame snapshots; virtual QPainter cannot provide composited screenshots."
        };

        if ( options.Compositor == "kwin" )
        {
            facts["freeze"] = await CaptureRefusal( overlay, app, cancellation )
                .ConfigureAwait( false );
            facts["other_capture_refusals"] = await OtherCaptureRefusals( overlay, app, cancellation )
                .ConfigureAwait( false );
            facts["presentation_frames"] = await PresentationFrames( overlay, app, cancellation )
                .ConfigureAwait( false );
        }

        await app
            .Stop( )
            .ConfigureAwait( false );

        facts["pinned_passthrough"] = await PinnedPassthrough( overlay, settings, config, cancellation )
            .ConfigureAwait( false );
        facts["pages"] = await Pages( overlay, cancellation )
            .ConfigureAwait( false );
        facts["layouts"] = await Layouts( overlay, cancellation )
            .ConfigureAwait( false );

        facts["native_windows"] = await overlay.Query( "clients" )
            .ConfigureAwait( false );

        return facts;
    }

    private static async Task<bool> PinnedPassthrough( OwnedOverlay overlay, JsonObject settings, string config, CancellationToken cancellation )
    {
        settings["overlay"]!["monitors"] = new JsonObject { ["toolbar"] = overlay.SecondOutput };
        overlay.Config( Path.GetFileName( config ), settings );
        var app = await overlay
            .Launch( "pinned", ["--active", "--verbose", "--config", config], cancellation: cancellation )
            .ConfigureAwait( false );

        await app.SnapshotUntil( snapshot => IsFocusedOn( snapshot, overlay.SecondOutput ), "The pinned monitor holds the keyboard",
            cancellation: cancellation )
                .ConfigureAwait( false );

        await overlay
            .Gesture( "move 300 450\nsleep 900", LayoutWidth, TestHeight, cancellation, desktop: true )
            .ConfigureAwait( false );

        var rested = await app
            .Snapshot( "pinned-rested.png", cancellation )
            .ConfigureAwait( false );

        Proof.Require( IsFocusedOn( rested, overlay.SecondOutput ), "The pointer must not move a pinned toolbar or keyboard." );
        await overlay
            .Press( "F6" )
            .ConfigureAwait( false );

        await app
            .SnapshotUntil( PassingThrough, "The pinned monitor passes input through", cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Gesture( "move 200 350\npath 250,350 350,350 450,350", LayoutWidth, TestHeight, cancellation, desktop: true )
            .ConfigureAwait( false );

        var drawn = await app.SnapshotUntil( snapshot => snapshot.Shapes.Count == 1, "The other monitor still draws", cancellation: cancellation )
            .ConfigureAwait( false );

        Proof.Require( PassingThrough( drawn ) && MonitorSteps.ActiveOutput( drawn ) == overlay.SecondOutput,
            "The pinned monitor must keep passing input through while the other draws." );
        await app
            .Snapshot( "pinned-passthrough.png", cancellation )
            .ConfigureAwait( false );

        await app.Stop( )
            .ConfigureAwait( false );

        return true;
    }

    private static bool PassingThrough( AppSnapshot snapshot ) => snapshot.State["PassingThrough"]?.GetValue<bool>( ) == true;

    private static bool IsFocusedOn( AppSnapshot snapshot, string output ) =>
        MonitorSteps.ActiveOutput( snapshot ) == output && snapshot.State["KeyboardFocused"]?.GetValue<bool>( ) == true;

    private static async Task<JsonObject> CaptureRefusal( OwnedOverlay overlay, OverlayApp app, CancellationToken cancellation )
    {
        await overlay
            .Chord( "k", "ctrl" )
            .ConfigureAwait( false );

        await app
            .Snapshot( "palette-open.png", cancellation )
            .ConfigureAwait( false );

        await overlay
            .Type( "Freeze screen" )
            .ConfigureAwait( false );

        await app
            .Snapshot( "palette-freeze.png", cancellation )
            .ConfigureAwait( false );

        await overlay
            .Press( "Return" )
            .ConfigureAwait( false );

        await app
            .Snapshot( "after-freeze.png", cancellation )
            .ConfigureAwait( false );

        var refused = await app.SnapshotUntil( snapshot => Status( snapshot ).Contains( "requires a verified capture", StringComparison.Ordinal ),
            "A visible reason for refusing freeze", cancellation: cancellation )
                .ConfigureAwait( false );

        var viewport = refused.State["Viewport"]!;
        Proof.Require( viewport["Frozen"] is null, "A refused freeze must not publish pixels." );
        await app
            .Snapshot( "freeze-refused.png", cancellation )
            .ConfigureAwait( false );

        return new JsonObject { ["notice"] = Status( refused ), ["frozen"] = false };
    }

    private static string Status( AppSnapshot snapshot ) => snapshot.Ui.OfType<JsonObject>( )
        .FirstOrDefault( node => node["Kind"]?.GetValue<string>( ) == "StatusVisual" )?["Label"]?.GetValue<string>( ) ?? "";
}
