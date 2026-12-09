using System.Text.Json.Nodes;
using SharpMarker.Domain;
using SharpMarker.Tooling;
using SkiaSharp;
using ToolingTokens = global::SharpMarker.Tooling;

namespace SharpMarker.Proofs.Demos;

/// <summary>
/// Proves direct capture's pixels against grim as an independent observer. An asymmetric image on the desktop is screenshotted with
/// Ctrl+S on outputs rotated by 0, 90 and 180 degrees and flipped, through ext-image-copy-capture and wlr-screencopy each; every
/// screenshot must equal grim's view of the output. The active window across two outputs must equal grim's view of its rectangle. The
/// application captures only in process now, and the portal fallback is off, so only direct capture can answer.
/// </summary>
internal static class DirectCapture
{
    internal static readonly Proof Proof = new( ProofGroups.Demo, LocalNames.DirectCapture,
        "Direct capture screenshots on rotated and flipped outputs and across two outputs, compared with grim.", [ProofOptions.AppOption], [], [], Run );

    private static readonly (int Transform, string Name)[] Transforms = [(0, "normal"), (1, LocalNames.Rotated90), (2, LocalNames.Rotated180), (4, "flipped")];

    private static async Task<JsonObject> Run( ProofOptions options, CancellationToken cancellation )
    {
        var outputs = new JsonObject( );
        foreach ( var (transform, name) in Transforms )
        {
            foreach ( var backend in new[] { "ext", "wlr" } )
            {
                outputs[name + "-" + backend] = await FullScreen( options, transform, name + "-" + backend, backend, cancellation )
                    .ConfigureAwait( false );
            }
        }

        var annotated = new JsonObject( );
        foreach ( var backend in new[] { "ext", "wlr" } )
        {
            annotated[backend] = await Annotated( options, backend, cancellation )
                .ConfigureAwait( false );
        }

        return new JsonObject
        {
            [LocalNames.FullScreenEqualsGrim] = outputs,
            [LocalNames.AnnotatedKeepsInk] = annotated,
            [LocalNames.WindowAcrossOutputsEqualsGrim] = await AcrossOutputs( options, cancellation )
                .ConfigureAwait( false )
        };
    }

    /// <summary>The delivered PNG keeps the committed stroke over the whiteboard, without the toolbar or pointer around it.</summary>
    private static async Task<bool> Annotated( ProofOptions options, string backend, CancellationToken cancellation )
    {
        var folder = LocalNames.Annotated + "-" + backend;
        await using var overlay = await OwnedOverlay
            .Start( options, folder, 960, 540, cancellation: cancellation )
            .ConfigureAwait( false );

        var captures = await Desktop( overlay, cancellation )
            .ConfigureAwait( false );

        var app = await Launch( overlay, captures, backend, cancellation, includeDrawings: true )
            .ConfigureAwait( false );

        await overlay
            .Point( "warp 180 240\ndown\nmove 250 240\nmove 320 240\nup\nwarp 50 180", cancellation )
            .ConfigureAwait( false );

        await app
            .SnapshotUntil( snapshot => snapshot.Shapes.Count == 1, "The committed stroke", cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Chord( PropertyNames.S, "ctrl" )
            .ConfigureAwait( false );

        using var captured = Png.Load( await Saved( overlay, app, captures, cancellation )
            .ConfigureAwait( false ) );
        using var paper = new SKBitmap( 960, 540 );
        var color = BoardColors.Whiteboard;
        paper.Erase( new( color.R, color.G, color.B ) );
        var stroke = new SKRectI( 168, 228, 332, 252 );
        Proof.Require( ScreenRecordingCapture.OutsideInkIsClean( captured, paper, stroke ), $"The {backend} annotated PNG shows chrome outside the ink" );
        Proof.Require( captured.GetPixel( 250, 240 ) != paper.GetPixel( 250, 240 ), $"The {backend} annotated PNG lost the stroke" );

        await app
            .Stop( HarnessSignal.Terminate )
            .ConfigureAwait( false );

        return true;
    }

    /// <summary>One full screenshot on a transformed output through one backend, compared with grim's view of that output.</summary>
    private static async Task<bool> FullScreen( ProofOptions options, int transform, string folder, string backend, CancellationToken cancellation )
    {
        await using var overlay = await OwnedOverlay
            .Start( options, folder, 960, 540, cancellation: cancellation, transform: transform )
            .ConfigureAwait( false );

        var monitor = (await overlay
                .Query( "monitors" )
                .ConfigureAwait( false ))
            ?.AsArray( )
            .OfType<JsonObject>( )
            .Single( candidate => candidate[ToolingTokens.PropertyNames.Name]
                                      ?.GetValue<string>( ) ==
                                  ToolingTokens.TokenNames.TEST );

        Proof.Require( monitor?[ToolingTokens.PropertyNames.Transform]
                           ?.GetValue<int>( ) ==
                       transform, $"The TEST output did not take transform {transform}" );

        var captures = await Desktop( overlay, cancellation )
            .ConfigureAwait( false );

        using var baseline = Png.Load( await overlay
            .Screenshot( ProtocolNames.DesktopPng )
            .ConfigureAwait( false ) );

        var app = await Launch( overlay, captures, backend, cancellation )
            .ConfigureAwait( false );

        await overlay
            .Chord( PropertyNames.S, "ctrl" )
            .ConfigureAwait( false );

        using var captured = Png.Load( await Saved( overlay, app, captures, cancellation )
            .ConfigureAwait( false ) );

        await app
            .Stop( HarnessSignal.Terminate )
            .ConfigureAwait( false );

        return Same( overlay, baseline, captured, $"The {backend} screenshot of the {folder} output differs from grim's" );
    }

    /// <summary>
    /// A window across TEST and a second output to its left, captured as the active window: both outputs are read and stitched, and the
    /// result must equal grim's view of the window's rectangle.
    /// </summary>
    private static async Task<bool> AcrossOutputs( ProofOptions options, CancellationToken cancellation )
    {
        await using var overlay = await OwnedOverlay
            .Start( options, LocalNames.TwoOutputs, 960, 540, cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Nested.Control( ["output", "create", "headless", "SECOND"] )
            .ConfigureAwait( false );

        await overlay
            .Eval( "hl.monitor({output=\"SECOND\",mode=\"640x540@60\",position=\"-640x0\",scale=1})" )
            .ConfigureAwait( false );

        // The image window opens floating from x -200 on SECOND to x 300 on TEST.
        await overlay
            .Eval( "hl.window_rule({name=\"span\",match={class=\"^imv$\"},float=true,size=\"500 300\",move=\"-200 100\"})" )
            .ConfigureAwait( false );

        var captures = await Desktop( overlay, cancellation )
            .ConfigureAwait( false );

        var window = (await overlay
            .Query( "activewindow" )
            .ConfigureAwait( false ))!.AsObject( );

        overlay.Keep( ProtocolNames.WindowJson, window );
        var (x, y) = (window[PropertyNames.At]![0]!.GetValue<int>( ), window[PropertyNames.At]![1]!.GetValue<int>( ));
        var (width, height) = (window[PropertyNames.Size]![0]!.GetValue<int>( ), window[PropertyNames.Size]![1]!.GetValue<int>( ));
        Proof.Require( x < 0 && x + width > 0, $"The window must cross both outputs, not sit at {x},{y} {width}x{height}" );
        var rectangle = $"{x},{y} {width}x{height}";
        var observed = Path.Combine( overlay.Output, LocalNames.GrimWindowPng );
        var grim = await ToolProcess
            .Run( PathNames.Grim, [LocalNames.G, rectangle, observed], overlay.Nested.Root, overlay.Environment, TimeSpan.FromSeconds( 5 ) )
            .ConfigureAwait( false );

        Proof.Require( grim.ExitCode == 0, "grim failed: " + grim.Error );
        using var baseline = Png.Load( observed );
        var app = await Launch( overlay, captures, null, cancellation )
            .ConfigureAwait( false );

        await overlay
            .Chord( PropertyNames.O, "ctrl", "shift" )
            .ConfigureAwait( false );

        using var captured = Png.Load( await Saved( overlay, app, captures, cancellation )
            .ConfigureAwait( false ) );

        await app
            .Stop( HarnessSignal.Terminate )
            .ConfigureAwait( false );

        return Same( overlay, baseline, captured, "The window across two outputs differs from grim's" );
    }

    /// <summary>Shows the asymmetric pattern, so any wrong rotation or flip changes pixels; returns the screenshot folder.</summary>
    private static async Task<string> Desktop( OwnedOverlay overlay, CancellationToken cancellation )
    {
        await overlay
            .ShowPattern( cancellation )
            .ConfigureAwait( false );

        return Directory.CreateDirectory( overlay.Private( "TMPDIR", "captures" ) ).FullName;
    }

    /// <summary>The application with the portal fallback off and, when given, one direct backend forced.</summary>
    private static Task<OverlayApp> Launch( OwnedOverlay overlay, string captures, string? backend, CancellationToken cancellation,
        bool includeDrawings = false )
    {
        var config = overlay.Config( ProtocolNames.CaptureJson,
            new JsonObject
            {
                [ToolingTokens.PropertyNames.SchemaVersion] = 1,
                [PropertyNames.Overlay] =
                    new JsonObject { [PropertyNames.DefaultMode] = "whiteboard", [ToolingTokens.PropertyNames.PreferredOutput] = "TEST" },
                [PropertyNames.Session] = new JsonObject { [ToolingTokens.PropertyNames.Save] = false },
                [PropertyNames.Capture] = new JsonObject
                {
                    [PropertyNames.IncludeDrawings] = includeDrawings,
                    [ToolingTokens.PropertyNames.ScreenshotDirectory] = captures,
                    [PropertyNames.FilenameTemplate] = "capture",
                    [ToolingTokens.PropertyNames.AllowPortalFallback] = false
                }
            } );

        var environment = new Dictionary<string, string>( );
        if ( backend is not null )
        {
            environment[ToolingTokens.EnvironmentNames.WAYSCRIBERCAPTURE] = backend;
        }

        return overlay.Launch( "app", [
            CliOptions.Active, CliOptions.Verbose, CliOptions.Config, config, CliOptions.Session,
            Path.Combine( overlay.Nested.Root, PathNames.CaptureWayscriber )
        ], environment, cancellation: cancellation );
    }

    private static async Task<string> Saved( OwnedOverlay overlay, OverlayApp app, string captures, CancellationToken cancellation )
    {
        var path = Path.Combine( captures, LocalNames.CapturePng );
        await OwnedOverlay
            .Wait( ( ) => File.Exists( path ) && new FileInfo( path ).Length > 0, app.Process, "The screenshot", 15, cancellation )
            .ConfigureAwait( false );

        await Task
            .Delay( 200, cancellation )
            .ConfigureAwait( false );

        File.Copy( path, Path.Combine( overlay.Output, LocalNames.CapturedPng ), overwrite: true );

        return path;
    }

    private static bool Same( OwnedOverlay overlay, SKBitmap expected, SKBitmap actual, string message )
    {
        Png.SaveDifference( expected, actual, Path.Combine( overlay.Output, PathNames.DifferencePng ) );
        Proof.Require( Png.DifferenceBounds( expected, actual ) is null, message );

        return true;
    }
}

file static class LocalNames
{
    internal const string Annotated = "annotated";

    internal const string AnnotatedKeepsInk = "annotatedKeepsInk";

    internal const string CapturedPng = "captured.png";

    internal const string CapturePng = "capture.png";

    internal const string DirectCapture = "direct-capture";

    internal const string FullScreenEqualsGrim = "full_screen_equals_grim";

    internal const string G = "-g";

    internal const string GrimWindowPng = "grim-window.png";

    internal const string Rotated180 = "rotated-180";

    internal const string Rotated90 = "rotated-90";

    internal const string TwoOutputs = "two-outputs";

    internal const string WindowAcrossOutputsEqualsGrim = "window_across_outputs_equals_grim";
}
