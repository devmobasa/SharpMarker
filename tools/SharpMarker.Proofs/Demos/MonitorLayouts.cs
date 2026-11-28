using System.Globalization;
using System.Text.Json.Nodes;
using ToolingTokens = global::SharpMarker.Tooling;

namespace SharpMarker.Proofs.Demos;

/// <summary>
/// The overlay across monitors in layouts the first proof does not cover, each in its own owned Hyprland with TEST at 960×540: SECOND to
/// the left at a negative origin and a fractional scale; SECOND rotated a quarter turn; and SECOND unplugged while a stroke is held across
/// it, then plugged in again. Every stroke that crosses must show on both monitors; the unplug must leave the overlay on TEST working,
/// and the monitor that comes back must join the showing again.
/// </summary>
internal static class MonitorLayouts
{
    internal static readonly Proof Proof = new( ProofGroups.Demo, LocalNames.MonitorLayouts,
        "Monitors at a negative origin and fractional scale, rotated, and unplugged during a stroke.", [ProofOptions.AppOption], [], [], Run );

    private const int TestWidth = 960;

    private const int Height = 540;

    private const double FractionalScale = 1.6666666;

    private static async Task<JsonObject> Run( ProofOptions options, CancellationToken cancellation ) => new( )
    {
        [LocalNames.NegativeFractional] = await NegativeFractional( options, cancellation )
            .ConfigureAwait( false ),
        [LocalNames.Rotated] = await Rotated( options, cancellation )
            .ConfigureAwait( false ),
        [LocalNames.Unplugged] = await Unplugged( options, cancellation )
            .ConfigureAwait( false )
    };

    /// <summary>
    /// SECOND is 1920×1080 pixels at scale 5/3, so 1152×648 logical, at -1152,0. A stroke from TEST leftward onto SECOND shows on both;
    /// the pointer's space starts at the layout's left edge, -1152.
    /// </summary>
    private static async Task<bool> NegativeFractional( ProofOptions options, CancellationToken cancellation )
    {
        await using var overlay = await OwnedOverlay
            .Start( options, LocalNames.NegativeFractional, TestWidth, Height, cancellation: cancellation )
            .ConfigureAwait( false );

        await MonitorSteps
            .AddSecond( overlay, "mode=\"1920x1080@60\",position=\"-1152x0\",scale=1.666667" )
            .ConfigureAwait( false );

        var (app, _) = await MonitorSteps
            .Launch( overlay, LocalNames.LayoutsJson, null, [overlay.TestOutput, overlay.SecondOutput], cancellation )
            .ConfigureAwait( false );

        // Pointer x is global x + 1152.
        await overlay
            .Gesture( "move 1452 300\nsleep 150\ndown\nsleep 60\npath 1352,300 1252,300 1152,300 1052,300 952,300 852,300 752,300\nsleep 150\nup",
                1152 + TestWidth, 648, cancellation, desktop: true )
            .ConfigureAwait( false );

        await app
            .SnapshotUntil( snapshot => snapshot.Shapes.Count == 1, "One stroke from TEST onto SECOND", cancellation: cancellation )
            .ConfigureAwait( false );

        var test = await MonitorSteps
            .InkedAt( overlay, overlay.TestOutput, LocalNames.NegativeTestPng, (100, 300), 1, cancellation )
            .ConfigureAwait( false );

        var second = await MonitorSteps
            .InkedAt( overlay, overlay.SecondOutput, LocalNames.NegativeSecondPng, (900, 300), FractionalScale, cancellation )
            .ConfigureAwait( false );

        Proof.Require( test && second, $"The stroke must show on TEST ({test}) and on SECOND at its fractional scale ({second})." );

        return true;
    }

    /// <summary>SECOND is 1280×720 pixels turned a quarter, so 720×1280 logical, at 960,0. A stroke from TEST onto it shows on both.</summary>
    private static async Task<bool> Rotated( ProofOptions options, CancellationToken cancellation )
    {
        await using var overlay = await OwnedOverlay
            .Start( options, LocalNames.Rotated, TestWidth, Height, cancellation: cancellation )
            .ConfigureAwait( false );

        await MonitorSteps
            .AddSecond( overlay, "mode=\"1280x720@60\",position=\"960x0\",scale=1,transform=1" )
            .ConfigureAwait( false );

        var (app, _) = await MonitorSteps
            .Launch( overlay, LocalNames.LayoutsJson, null, [overlay.TestOutput, overlay.SecondOutput], cancellation )
            .ConfigureAwait( false );

        await overlay
            .Gesture( "move 700 300\nsleep 150\ndown\nsleep 60\npath 800,300 900,300 1000,300 1100,300 1200,300 1300,300\nsleep 150\nup",
                TestWidth + 720, 1280, cancellation, desktop: true )
            .ConfigureAwait( false );

        await app
            .SnapshotUntil( snapshot => snapshot.Shapes.Count == 1, "One stroke from TEST onto the turned SECOND", cancellation: cancellation )
            .ConfigureAwait( false );

        var test = await MonitorSteps
            .InkedAt( overlay, overlay.TestOutput, LocalNames.RotatedTestPng, (900, 300), 1, cancellation )
            .ConfigureAwait( false );

        var second = await MonitorSteps
            .InkedAt( overlay, overlay.SecondOutput, LocalNames.RotatedSecondPng, (200, 300), 1, cancellation )
            .ConfigureAwait( false );

        Proof.Require( test && second, $"The stroke must show on TEST ({test}) and on the turned SECOND ({second})." );

        return true;
    }

    /// <summary>
    /// A stroke held from TEST onto SECOND when SECOND is unplugged: the application keeps running and the overlay keeps working on TEST.
    /// SECOND plugged in again joins the showing, and a new stroke across both shows on both.
    /// </summary>
    private static async Task<JsonObject> Unplugged( ProofOptions options, CancellationToken cancellation )
    {
        await using var overlay = await OwnedOverlay
            .Start( options, LocalNames.Unplugged, TestWidth, Height, cancellation: cancellation )
            .ConfigureAwait( false );

        const string Placement = "mode=\"960x540@60\",position=\"1000x0\",scale=1";
        await MonitorSteps
            .AddSecond( overlay, Placement )
            .ConfigureAwait( false );

        var (app, _) = await MonitorSteps
            .Launch( overlay, LocalNames.LayoutsJson, null, [overlay.TestOutput, overlay.SecondOutput], cancellation )
            .ConfigureAwait( false );

        await HeldWhileUnplugged( overlay, cancellation )
            .ConfigureAwait( false );

        var alone = await app
            .SnapshotUntil( snapshot => MonitorSteps.Monitored( snapshot ) == 1, "The showing on TEST alone after the unplug",
                cancellation: cancellation )
            .ConfigureAwait( false );

        var strokesAfterUnplug = alone.Shapes.Count;
        await MonitorSteps
            .AddSecond( overlay, Placement )
            .ConfigureAwait( false );

        await OwnedOverlay
            .WaitAsync( ( ) => MonitorSteps.MappedOn( overlay, [overlay.TestOutput, overlay.SecondOutput] ), app.Process, "SECOND joining again",
                cancellation: cancellation )
            .ConfigureAwait( false );

        await app
            .SnapshotUntil( snapshot => MonitorSteps.Monitored( snapshot ) == 2, "The showing across both again", cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Gesture( "move 700 400\nsleep 150\ndown\nsleep 60\npath 800,400 900,400 980,400 1100,400 1300,400\nsleep 150\nup",
                1000 + TestWidth, Height, cancellation, desktop: true )
            .ConfigureAwait( false );

        await app
            .SnapshotUntil( snapshot => snapshot.Shapes.Count == strokesAfterUnplug + 1, "A stroke across both after the return",
                cancellation: cancellation )
            .ConfigureAwait( false );

        var test = await MonitorSteps
            .InkedAt( overlay, overlay.TestOutput, LocalNames.ReturnTestPng, (900, 400), 1, cancellation )
            .ConfigureAwait( false );

        var second = await MonitorSteps
            .InkedAt( overlay, overlay.SecondOutput, LocalNames.ReturnSecondPng, (200, 400), 1, cancellation )
            .ConfigureAwait( false );

        Proof.Require( test && second, $"After SECOND returns a stroke must show on TEST ({test}) and SECOND ({second})." );

        return new JsonObject
        {
            [LocalNames.StrokesAfterUnplug] = strokesAfterUnplug,
            [LocalNames.Rejoined] = true,
            [LocalNames.StrokeAfterReturn] = true
        };
    }

    /// <summary>A desktop pointer presses on TEST and drags onto SECOND; SECOND is removed while the button is held, then the drag ends.</summary>
    private static async Task HeldWhileUnplugged( OwnedOverlay overlay, CancellationToken cancellation )
    {
        var helper = overlay.Spawn( [
            Path.Combine( overlay.Output, ToolingTokens.PathNames.Input, ToolingTokens.PathNames.Vptr ),
            (1000 + TestWidth).ToString( CultureInfo.InvariantCulture ), Height.ToString( CultureInfo.InvariantCulture )
        ], LocalNames.HeldPointer, input: true );

        await helper
            .StandardInput.WriteAsync( "move 700 300\nsleep 150\ndown\nsleep 60\npath 800,300 900,300 1100,300 1300,300\nsleep 200\n".AsMemory( ),
                cancellation )
            .ConfigureAwait( false );

        await helper
            .StandardInput.FlushAsync( cancellation )
            .ConfigureAwait( false );

        await Task
            .Delay( 900, cancellation )
            .ConfigureAwait( false );

        await overlay
            .RemoveOutput( overlay.SecondOutput, cancellation )
            .ConfigureAwait( false );

        await Task
            .Delay( 300, cancellation )
            .ConfigureAwait( false );

        await OwnedOverlay
            .RunOnce( helper, Path.Combine( overlay.Output, LocalNames.HeldPointer + ToolingTokens.PathNames.Trace ), "path 600,300 500,300", cancellation )
            .ConfigureAwait( false );
    }
}

file static class LocalNames
{
    internal const string HeldPointer = "held-pointer";

    internal const string LayoutsJson = "layouts.json";

    internal const string MonitorLayouts = "monitor-layouts";

    internal const string NegativeFractional = "negative-fractional";

    internal const string NegativeSecondPng = "negative-second.png";

    internal const string NegativeTestPng = "negative-test.png";

    internal const string Rejoined = "rejoined";

    internal const string ReturnSecondPng = "return-second.png";

    internal const string ReturnTestPng = "return-test.png";

    internal const string Rotated = "rotated";

    internal const string RotatedSecondPng = "rotated-second.png";

    internal const string RotatedTestPng = "rotated-test.png";

    internal const string StrokeAfterReturn = "stroke_after_return";

    internal const string StrokesAfterUnplug = "strokes_after_unplug";

    internal const string Unplugged = "unplugged";
}
