using System.Text.Json.Nodes;
using SkiaSharp;
using ConfigTokens = global::SharpMarker.Config;
using ToolingTokens = global::SharpMarker.Tooling;

namespace SharpMarker.Proofs.Demos;

/// <summary>
/// The overlay across two monitors in the owned compositor. TEST is 960×540 at scale 1; SECOND is 640×540 logical at scale 2, 40 units to
/// its right. With Use several monitors on, one showing maps a layer surface on each and gives both monitors roles in the configuration,
/// and the session is anchored at TEST, where it opened. A whiteboard stroke pressed on TEST and dragged through the gap onto SECOND is one
/// stroke, drawn on both, and one undo removes it from both. The toolbar follows the pointer to SECOND once it rests there, and back to TEST
/// after a click there.
/// </summary>
internal static class Monitors
{
    internal static readonly Proof Proof = new( ProofGroups.Demo, LocalNames.Monitors,
        "One canvas across two monitors: a stroke across them, one undo, the toolbar following the pointer.", [ProofOptions.AppOption], [], [], Run );

    private const int TestWidth = 960;

    private const int Height = 540;

    private const int LayoutWidth = 1640;

    private const int SecondLeft = 1000;

    private const int SecondScale = 2;

    /// <summary>A point on the stroke on each monitor, in its own logical pixels.</summary>
    private static readonly (int X, int Y) OnTest = (900, 300);

    private static readonly (int X, int Y) OnSecond = (100, 300);

    private static async Task<JsonObject> Run( ProofOptions options, CancellationToken cancellation )
    {
        await using var overlay = await OwnedOverlay
            .Start( options, TestWidth, Height, cancellation: cancellation )
            .ConfigureAwait( false );

        await MonitorSteps
            .AddSecond( overlay, "mode=\"1280x1080@60\",position=\"1000x0\",scale=2" )
            .ConfigureAwait( false );

        var captures = Directory.CreateDirectory( overlay.Private( "TMPDIR", "captures" ) ).FullName;
        var (app, config) = await MonitorSteps
            .Launch( overlay, LocalNames.MonitorsJson, captures, [overlay.TestOutput, overlay.SecondOutput], cancellation )
            .ConfigureAwait( false );

        var opened = await app
            .SnapshotUntil( snapshot => MonitorSteps.Monitored( snapshot ) == 2, "The showing across both monitors", cancellation: cancellation )
            .ConfigureAwait( false );

        var anchor = opened.Session[LocalNames.CanvasAnchor];
        Proof.Require( anchor?[LocalNames.X]?.GetValue<float>( ) == 0 && opened.Session[ToolingTokens.PropertyNames.SchemaVersion]?.GetValue<int>( ) == 3,
            "The session shown across monitors must be anchored at TEST, where it opened, as schema 3, not " + anchor?.ToJsonString( ) );

        await OwnedOverlay
            .Wait( ( ) => File
                .ReadAllText( config )
                .Contains( LocalNames.Roles, StringComparison.Ordinal ), app.Process, "The monitors' roles in the configuration", cancellation: cancellation )
            .ConfigureAwait( false );

        var roles = Roles( config, overlay );
        var crossed = await StrokeAcross( overlay, app, cancellation )
            .ConfigureAwait( false );

        var captured = await CaptureRestoresBoth( overlay, app, captures, cancellation )
            .ConfigureAwait( false );

        var undone = await UndoOnce( overlay, app, cancellation )
            .ConfigureAwait( false );

        var followed = await ToolbarFollows( overlay, app, cancellation )
            .ConfigureAwait( false );

        return new JsonObject
        {
            [LocalNames.SurfaceOnEachMonitor] = true,
            [LocalNames.RolesWritten] = roles,
            [LocalNames.CanvasAnchor] = anchor?.DeepClone( ),
            [LocalNames.StrokeOnBothMonitors] = crossed,
            [LocalNames.CaptureRestoresBoth] = captured,
            [LocalNames.OneUndoRemovesIt] = undone,
            [LocalNames.ToolbarFollowsPointer] = followed
        };
    }

    /// <summary>The first showing gave both monitors roles by connector name, left to right.</summary>
    private static JsonNode Roles( string config, OwnedOverlay overlay )
    {
        var monitors = JsonNode.Parse( File.ReadAllText( config ) )?[PropertyNames.Overlay]?[LocalNames.Monitors];
        var names = monitors?[LocalNames.Roles]
            ?.AsArray( )
            .Select( role => role?[LocalNames.Output]?.GetValue<string>( ) )
            .ToArray( );

        Proof.Require( names is not null && names.SequenceEqual( new[] { overlay.TestOutput, overlay.SecondOutput } ),
            "Both monitors must get roles, TEST first, not " + monitors?.ToJsonString( ) );

        return monitors!.DeepClone( );
    }

    /// <summary>A press on TEST dragged through the gap onto SECOND makes one stroke, shown on both monitors.</summary>
    private static async Task<bool> StrokeAcross( OwnedOverlay overlay, OverlayApp app, CancellationToken cancellation )
    {
        await overlay
            .Gesture( "move 700 300\nsleep 150\ndown\nsleep 60\npath 760,300 820,300 880,300 940,300 980,300 1040,300 1100,300 1200,300\nsleep 150\nup",
                LayoutWidth, Height, cancellation, desktop: true )
            .ConfigureAwait( false );

        var drawn = await app
            .SnapshotUntil( snapshot => snapshot.Shapes.Count == 1, "One stroke", cancellation: cancellation )
            .ConfigureAwait( false );

        Proof.Require( drawn.State[LocalNames.UndoSteps]?.GetValue<int>( ) == 1, "The stroke across both monitors must be one undo step." );
        await Task
            .Delay( 300, cancellation )
            .ConfigureAwait( false );

        var (test, second) = await Inked( overlay, LocalNames.StrokeTestPng, LocalNames.StrokeSecondPng, cancellation )
            .ConfigureAwait( false );

        Proof.Require( test && second, $"The stroke must show on TEST ({test}) and on SECOND ({second})." );

        return true;
    }

    /// <summary>
    /// A screenshot hides the overlay on both monitors and completes; then both monitors show the drawing again, the one without the toolbar
    /// included.
    /// </summary>
    private static async Task<bool> CaptureRestoresBoth( OwnedOverlay overlay, OverlayApp app, string captures, CancellationToken cancellation )
    {
        var path = Path.Combine( captures, LocalNames.CapturePng );
        await overlay
            .Chord( "s", "ctrl" )
            .ConfigureAwait( false );

        await OwnedOverlay
            .Wait( ( ) => File.Exists( path ) && new FileInfo( path ).Length > 0, app.Process, "The screenshot across monitors", 15, cancellation )
            .ConfigureAwait( false );

        await Task
            .Delay( 600, cancellation )
            .ConfigureAwait( false );

        File.Copy( path, Path.Combine( overlay.Output, LocalNames.CapturedPng ), overwrite: true );
        var (test, second) = await Inked( overlay, LocalNames.RestoredTestPng, LocalNames.RestoredSecondPng, cancellation )
            .ConfigureAwait( false );

        Proof.Require( test && second, $"After the screenshot both monitors must show the stroke again: TEST ({test}), SECOND ({second})." );

        return true;
    }

    private static async Task<bool> UndoOnce( OwnedOverlay overlay, OverlayApp app, CancellationToken cancellation )
    {
        await overlay
            .Chord( "z", "ctrl" )
            .ConfigureAwait( false );

        await app
            .SnapshotUntil( snapshot => snapshot.Shapes.Count == 0, "No stroke after one undo", cancellation: cancellation )
            .ConfigureAwait( false );

        await Task
            .Delay( 300, cancellation )
            .ConfigureAwait( false );

        var (test, second) = await Inked( overlay, LocalNames.UndoneTestPng, LocalNames.UndoneSecondPng, cancellation )
            .ConfigureAwait( false );

        Proof.Require( !test && !second, $"One undo must clear the stroke from TEST ({test}) and SECOND ({second})." );

        return true;
    }

    /// <summary>Whether each monitor shows ink at its point on the stroke; SECOND's screenshot is in its own pixels, twice its logical size.</summary>
    private static async Task<(bool Test, bool Second)> Inked( OwnedOverlay overlay, string testName, string secondName, CancellationToken cancellation )
    {
        using var test = Png.Load( await overlay
            .Screenshot( testName, cancellation )
            .ConfigureAwait( false ) );

        using var second = Png.Load( await overlay
            .Screenshot( secondName, cancellation, output: overlay.SecondOutput )
            .ConfigureAwait( false ) );

        var onSecond = second.GetPixel( OnSecond.X * SecondScale, OnSecond.Y * SecondScale );

        return (MonitorSteps.IsInk( test.GetPixel( OnTest.X, OnTest.Y ) ), MonitorSteps.IsInk( onSecond ));
    }

    /// <summary>
    /// The toolbar moves to SECOND once the pointer rests there, and the controller then works in SECOND's place on the canvas; a click on
    /// TEST brings it back.
    /// </summary>
    private static async Task<JsonObject> ToolbarFollows( OwnedOverlay overlay, OverlayApp app, CancellationToken cancellation )
    {
        await overlay
            .Gesture( "move 1300 400\nsleep 900", LayoutWidth, Height, cancellation, desktop: true )
            .ConfigureAwait( false );

        var onSecond = await app
            .SnapshotUntil( snapshot => MonitorSteps.ActiveOutput( snapshot ) == overlay.SecondOutput, "The toolbar on SECOND", cancellation: cancellation )
            .ConfigureAwait( false );

        var offset = onSecond.State[LocalNames.Viewport]?[LocalNames.SurfaceOffset]?[LocalNames.XProperty]?.GetValue<float>( );
        Proof.Require( offset == SecondLeft, $"On SECOND the controller works in SECOND's place, 1000 units from the anchor, not {offset}." );
        await overlay
            .Screenshot( LocalNames.ToolbarSecondPng, cancellation, output: overlay.SecondOutput )
            .ConfigureAwait( false );

        await overlay
            .Gesture( "move 480 400\nsleep 100\nclick 480 400\nsleep 300", LayoutWidth, Height, cancellation, desktop: true )
            .ConfigureAwait( false );

        await app
            .SnapshotUntil( snapshot => MonitorSteps.ActiveOutput( snapshot ) == overlay.TestOutput, "The toolbar back on TEST after a click there",
                cancellation: cancellation )
            .ConfigureAwait( false );

        return new JsonObject { [LocalNames.RestOnSecond] = true, [LocalNames.ClickOnTest] = true, [LocalNames.SecondOffset] = offset };
    }
}

file static class LocalNames
{

    internal const string CanvasAnchor = "canvasAnchor";

    internal const string ClickOnTest = "click_on_test";

    internal const string CapturedPng = "captured.png";

    internal const string CapturePng = "capture.png";

    internal const string CaptureRestoresBoth = "capture_restores_both";

    internal const string Monitors = "monitors";

    internal const string MonitorsJson = "monitors.json";

    internal const string OneUndoRemovesIt = "one_undo_removes_it";

    internal const string Output = "output";

    internal const string RestOnSecond = "rest_on_second";

    internal const string RestoredSecondPng = "restored-second.png";

    internal const string RestoredTestPng = "restored-test.png";

    internal const string Roles = "roles";

    internal const string RolesWritten = "roles_written";

    internal const string SecondOffset = "second_offset";

    internal const string StrokeOnBothMonitors = "stroke_on_both_monitors";

    internal const string StrokeSecondPng = "stroke-second.png";

    internal const string StrokeTestPng = "stroke-test.png";

    internal const string SurfaceOffset = "SurfaceOffset";

    internal const string SurfaceOnEachMonitor = "surface_on_each_monitor";

    internal const string ToolbarFollowsPointer = "toolbar_follows_pointer";

    internal const string ToolbarSecondPng = "toolbar-second.png";

    internal const string UndoneSecondPng = "undone-second.png";

    internal const string UndoneTestPng = "undone-test.png";

    internal const string UndoSteps = "UndoSteps";

    internal const string Viewport = "Viewport";

    internal const string X = "x";

    internal const string XProperty = "X";
}
