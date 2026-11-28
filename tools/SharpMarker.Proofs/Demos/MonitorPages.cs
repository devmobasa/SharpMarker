using System.Text.Json.Nodes;
using SkiaSharp;
using ToolingTokens = global::SharpMarker.Tooling;

namespace SharpMarker.Proofs.Demos;

/// <summary>
/// A page per monitor in the owned compositor: TEST and SECOND side by side, both on the transparent overlay board, with Use several
/// monitors and A page per monitor on. A stroke is drawn on TEST. The toolbar moves to SECOND, which goes to the whiteboard: SECOND shows
/// the whiteboard while TEST still shows the live desktop and its stroke. The toolbar back on TEST makes TEST's page the active one again,
/// and SECOND keeps its whiteboard.
/// </summary>
internal static class MonitorPages
{
    internal static readonly Proof Proof = new( ProofGroups.Demo, LocalNames.MonitorPages,
        "A page per monitor: a whiteboard on one monitor beside the live desktop on the other.", [ProofOptions.AppOption], [], [], Run );

    private const int Width = 960;

    private const int Height = 540;

    private const int LayoutWidth = 1960;

    private static async Task<JsonObject> Run( ProofOptions options, CancellationToken cancellation )
    {
        await using var overlay = await OwnedOverlay
            .Start( options, Width, Height, cancellation: cancellation )
            .ConfigureAwait( false );

        await MonitorSteps
            .AddSecond( overlay, "mode=\"960x540@60\",position=\"1000x0\",scale=1" )
            .ConfigureAwait( false );

        var config = overlay.Config( LocalNames.PagesJson,
            new JsonObject
            {
                [ToolingTokens.PropertyNames.SchemaVersion] = 1,
                [PropertyNames.Overlay] = new JsonObject
                {
                    [PropertyNames.DefaultMode] = "transparent",
                    [LocalNames.UseSeveralMonitors] = true,
                    [LocalNames.PagePerMonitor] = true
                },
                [PropertyNames.Toolbar] = new JsonObject { [PropertyNames.IdleFade] = false },
                [PropertyNames.Session] = new JsonObject { [ToolingTokens.PropertyNames.Save] = false }
            } );

        var app = await overlay
            .Launch( "app", [CliOptions.Active, CliOptions.Verbose, CliOptions.Config, config], cancellation: cancellation )
            .ConfigureAwait( false );

        await MonitorSteps.FocusDrawing( overlay, app, cancellation )
            .ConfigureAwait( false );

        await OwnedOverlay
            .WaitAsync( ( ) => MonitorSteps.MappedOn( overlay, [overlay.TestOutput, overlay.SecondOutput] ), app.Process, "Both monitors",
                cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Gesture( "move 200 300\nsleep 150\ndown\nsleep 60\npath 300,300 400,300 500,300\nsleep 150\nup", LayoutWidth, Height, cancellation,
                desktop: true )
            .ConfigureAwait( false );

        await app
            .SnapshotUntil( snapshot => snapshot.Shapes.Count == 1, "The stroke on TEST", cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Gesture( "move 1500 300\nsleep 900", LayoutWidth, Height, cancellation, desktop: true )
            .ConfigureAwait( false );

        await app
            .SnapshotUntil( snapshot => MonitorSteps.ActiveOutput( snapshot ) == overlay.SecondOutput, "The toolbar on SECOND", cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Palette( "Go to whiteboard" )
            .ConfigureAwait( false );

        await app
            .SnapshotUntil( snapshot => snapshot.Shapes.Count == 0, "SECOND on the whiteboard's empty page", cancellation: cancellation )
            .ConfigureAwait( false );

        await Task
            .Delay( 400, cancellation )
            .ConfigureAwait( false );

        var apart = await Apart( overlay, LocalNames.ApartTestPng, LocalNames.ApartSecondPng, cancellation )
            .ConfigureAwait( false );

        await overlay
            .Gesture( "move 700 450\nsleep 900", LayoutWidth, Height, cancellation, desktop: true )
            .ConfigureAwait( false );

        await app
            .SnapshotUntil( snapshot => MonitorSteps.ActiveOutput( snapshot ) == overlay.TestOutput && snapshot.Shapes.Count == 1,
                "The toolbar back on TEST with TEST's page and its stroke active", cancellation: cancellation )
            .ConfigureAwait( false );

        await Task
            .Delay( 400, cancellation )
            .ConfigureAwait( false );

        var back = await Apart( overlay, LocalNames.BackTestPng, LocalNames.BackSecondPng, cancellation, quietLine: true )
            .ConfigureAwait( false );

        var edge = await FastStrokeReachesTheEdge( overlay, app, cancellation )
            .ConfigureAwait( false );

        await app
            .Stop( )
            .ConfigureAwait( false );

        var reached = await PinnedReachesAnotherPage( overlay, cancellation )
            .ConfigureAwait( false );

        return new JsonObject
        {
            [LocalNames.WhiteboardBesideTheDesktop] = apart,
            [LocalNames.EachKeepsItsPage] = back,
            [LocalNames.PinnedReachesAnotherPage] = reached,
            [LocalNames.FastStrokeReachesTheEdge] = edge
        };
    }

    /// <summary>
    /// With the toolbar kept on TEST, SECOND shows the whiteboard's page of its own, which nothing could draw on without the toolbar there:
    /// a resting pointer leaves the toolbar on TEST, and a click on SECOND brings it.
    /// </summary>
    private static async Task<bool> PinnedReachesAnotherPage( OwnedOverlay overlay, CancellationToken cancellation )
    {
        var config = overlay.Config( LocalNames.PinnedJson,
            new JsonObject
            {
                [ToolingTokens.PropertyNames.SchemaVersion] = 1,
                [PropertyNames.Overlay] = new JsonObject
                {
                    [PropertyNames.DefaultMode] = "transparent",
                    [LocalNames.UseSeveralMonitors] = true,
                    [LocalNames.PagePerMonitor] = true,
                    [LocalNames.Monitors] = new JsonObject { [LocalNames.ToolbarRole] = overlay.TestOutput }
                },
                [PropertyNames.Toolbar] = new JsonObject { [PropertyNames.IdleFade] = false },
                [PropertyNames.Session] = new JsonObject { [ToolingTokens.PropertyNames.Save] = false }
            } );

        var app = await overlay
            .Launch( LocalNames.Pinned, [CliOptions.Active, CliOptions.Verbose, CliOptions.Config, config], cancellation: cancellation )
            .ConfigureAwait( false );

        await MonitorSteps.FocusDrawing( overlay, app, cancellation )
            .ConfigureAwait( false );

        await OwnedOverlay
            .WaitAsync( ( ) => MonitorSteps.MappedOn( overlay, [overlay.TestOutput, overlay.SecondOutput] ), app.Process, "Both monitors",
                cancellation: cancellation )
            .ConfigureAwait( false );

        // Next monitor takes the kept toolbar to SECOND, which goes to the whiteboard and keeps its page; Previous monitor takes it back.
        await overlay
            .Palette( "Next monitor" )
            .ConfigureAwait( false );

        await app
            .SnapshotUntil( snapshot => MonitorSteps.ActiveOutput( snapshot ) == overlay.SecondOutput, "The kept toolbar on SECOND",
                cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Palette( "Go to whiteboard" )
            .ConfigureAwait( false );

        await app
            .SnapshotUntil( IsOnTheWhiteboard, "SECOND on the whiteboard", cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Palette( "Previous monitor" )
            .ConfigureAwait( false );

        await app
            .SnapshotUntil( snapshot => MonitorSteps.ActiveOutput( snapshot ) == overlay.TestOutput && !IsOnTheWhiteboard( snapshot ),
                "The kept toolbar back on TEST's page", cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Gesture( "move 1500 300\nsleep 900", LayoutWidth, Height, cancellation, desktop: true )
            .ConfigureAwait( false );

        var stayed = MonitorSteps.ActiveOutput( await app
            .Snapshot( cancellation: cancellation )
            .ConfigureAwait( false ) ) == overlay.TestOutput;

        await overlay
            .Gesture( "move 1500 300\nsleep 100\ndown\nsleep 60\nup\nsleep 300", LayoutWidth, Height, cancellation, desktop: true )
            .ConfigureAwait( false );

        await app
            .SnapshotUntil( snapshot => MonitorSteps.ActiveOutput( snapshot ) == overlay.SecondOutput && IsOnTheWhiteboard( snapshot ),
                "A click on SECOND's page bringing the kept toolbar", cancellation: cancellation )
            .ConfigureAwait( false );

        Proof.Require( stayed, "A resting pointer must leave a kept toolbar on TEST." );
        await app
            .Stop( )
            .ConfigureAwait( false );

        return stayed;
    }

    private static bool IsOnTheWhiteboard( AppSnapshot snapshot ) => snapshot.ActiveScene[PropertyNames.Board]?.ToString( ) == TokenNames.Whiteboard;

    /// <summary>
    /// SECOND shows the whiteboard, light where nothing is drawn; TEST shows the live desktop behind the overlay, dark where nothing is
    /// drawn, and its stroke.
    /// </summary>
    private static async Task<bool> Apart( OwnedOverlay overlay, string testName, string secondName, CancellationToken cancellation,
        bool quietLine = false )
    {
        using var test = Png.Load( await overlay
            .Screenshot( testName, cancellation )
            .ConfigureAwait( false ) );

        using var second = Png.Load( await overlay
            .Screenshot( secondName, cancellation, output: overlay.SecondOutput )
            .ConfigureAwait( false ) );

        var whiteboard = IsLight( second.GetPixel( 500, 300 ) );
        var desktop = !IsLight( test.GetPixel( 800, 450 ) );
        var stroke = !IsLight( test.GetPixel( 400, 300 ) ) && test.GetPixel( 400, 300 ) != test.GetPixel( 800, 450 );
        Proof.Require( whiteboard && desktop && stroke,
            $"SECOND must show the whiteboard ({whiteboard}), TEST the live desktop ({desktop}) and its stroke ({stroke})." );

        // Without the toolbar, SECOND names itself, its board and page in a dim pill in the status bar's corner, dark over the whiteboard.
        var quiet = !quietLine || !IsLight( second.GetPixel( QuietLine.X, QuietLine.Y ) );
        Proof.Require( quiet, "SECOND, without the toolbar, must show its quiet status line in the bottom left corner." );

        return true;
    }

    /// <summary>
    /// A fast stroke from TEST onto SECOND's whiteboard page, pressed and moved in a single jump across the edge: it ends where it reaches
    /// SECOND, drawn up to TEST's edge, rather than at its one sample before, which would leave only a dot.
    /// </summary>
    private static async Task<bool> FastStrokeReachesTheEdge( OwnedOverlay overlay, OverlayApp app, CancellationToken cancellation )
    {
        var stroke = $"drag {FastFrom} {FastRow} {FastTo} {FastRow} 1\nsleep 150";
        await overlay
            .Gesture( stroke, LayoutWidth, Height, cancellation, desktop: true )
            .ConfigureAwait( false );

        await app
            .SnapshotUntil( snapshot => snapshot.Shapes.Count == 2, "The fast stroke on TEST", cancellation: cancellation )
            .ConfigureAwait( false );

        await Task
            .Delay( 400, cancellation )
            .ConfigureAwait( false );

        using var test = Png.Load( await overlay
            .Screenshot( LocalNames.EdgeTestPng, cancellation )
            .ConfigureAwait( false ) );

        var near = test.GetPixel( Width - EdgeInset, FastRow );
        var reached = !IsLight( near ) && near != test.GetPixel( 800, 450 );
        Proof.Require( reached, $"A fast stroke onto SECOND's page must be drawn to TEST's edge, found {near} at x {Width - EdgeInset}." );

        return reached;
    }

    /// <summary>The fast stroke's row, below the first stroke and clear of the toolbar and the status bar.</summary>
    private const int FastRow = 380;

    private const int FastFrom = 800;

    /// <summary>Where the fast stroke's one motion lands, well inside SECOND, past the gap between the monitors.</summary>
    private const int FastTo = 1300;

    /// <summary>How far inside TEST's right edge the fast stroke is looked for.</summary>
    private const int EdgeInset = 20;

    /// <summary>The sum of a pixel's channels above which it reads as the whiteboard, not the dark headless desktop or ink.</summary>
    private const int LightChannelSum = 600;

    /// <summary>A point inside the quiet status line's pill, in the bottom left corner where the status bar rests.</summary>
    private static readonly SKPointI QuietLine = new( 12, Height - 22 );

    private static bool IsLight( SKColor color ) => color.Red + color.Green + color.Blue > LightChannelSum;
}

file static class LocalNames
{
    internal const string ApartSecondPng = "apart-second.png";

    internal const string ApartTestPng = "apart-test.png";

    internal const string BackSecondPng = "back-second.png";

    internal const string BackTestPng = "back-test.png";

    internal const string EachKeepsItsPage = "each_keeps_its_page";

    internal const string EdgeTestPng = "edge-test.png";

    internal const string FastStrokeReachesTheEdge = "fast_stroke_reaches_the_edge";

    internal const string Monitors = "monitors";

    internal const string MonitorPages = "monitor-pages";

    internal const string PagePerMonitor = "pagePerMonitor";

    internal const string PagesJson = "pages.json";

    internal const string Pinned = "pinned";

    internal const string PinnedJson = "pinned.json";

    internal const string PinnedReachesAnotherPage = "pinned_reaches_another_page";

    internal const string ToolbarRole = "toolbar";

    internal const string UseSeveralMonitors = "useSeveralMonitors";

    internal const string WhiteboardBesideTheDesktop = "whiteboard_beside_the_desktop";
}
