using System.Text.Json.Nodes;
using SharpMarker.Tooling;
using SkiaSharp;
using ToolingTokens = global::SharpMarker.Tooling;

namespace SharpMarker.Proofs.Demos;

/// <summary>
/// Captures the active window on a scale-2 output and compares it with the same logical rectangle of a plain grim screenshot. A
/// window capture keeps the overlay mapped with a transparent frame, so the window below keeps the look it has without keyboard
/// focus; the plain grim reference is taken in that state, with the overlay mapped but its toolbar and status bar hidden. The region
/// picker then picks the same window with a click over its frozen frame, which must equal the same crop.
/// </summary>
internal static class Phase7Window
{
    internal static readonly Proof Proof = new( ProofGroups.Demo, LocalNames.Phase7Window,
        "Capture the active window, and pick it, at scale 2 and match plain grim.", [ProofOptions.AppOption], [], [], Run );

    private const int Scale = 2;

    private static async Task<JsonObject> Run( ProofOptions options, CancellationToken cancellation )
    {
        await using var overlay = await OwnedOverlay
            .Start( options, 1280, 720, Scale, cancellation: cancellation )
            .ConfigureAwait( false );

        var terminal = overlay.Nested.Spawn( [WidgetCommands.WestonTerminal], "terminal", confined: true );
        await OwnedOverlay
            .WaitAsync( async ( ) => (await overlay
                .Query( "activewindow" )
                .ConfigureAwait( false ))?[PropertyNames.Size] is not null, terminal, "The terminal window", cancellation: cancellation )
            .ConfigureAwait( false );

        await Task
            .Delay( 300, cancellation )
            .ConfigureAwait( false );

        var window = (await overlay
            .Query( "activewindow" )
            .ConfigureAwait( false ))!.AsObject( );

        overlay.Keep( ProtocolNames.WindowJson, window );
        await overlay
            .Screenshot( ProtocolNames.DesktopPng )
            .ConfigureAwait( false );

        var captures = Directory.CreateDirectory( overlay.Private( "TMPDIR", "captures" ) ).FullName;

        var config = overlay.Config( ProtocolNames.WindowJson,
            new JsonObject
            {
                [ToolingTokens.PropertyNames.SchemaVersion] = 1,
                [PropertyNames.Session] = new JsonObject { [ToolingTokens.PropertyNames.Save] = false },
                [PropertyNames.Capture] = new JsonObject
                {
                    [PropertyNames.RegionReview] = false,
                    [ToolingTokens.PropertyNames.ScreenshotDirectory] = captures,
                    [PropertyNames.FilenameTemplate] = "window",
                    [ToolingTokens.PropertyNames.CopyToClipboard] = false,
                    [ToolingTokens.PropertyNames.AllowPortalFallback] = false
                }
            } );

        string[] arguments =
        [
            CliOptions.Active, CliOptions.Verbose, CliOptions.Config, config, CliOptions.Session,
            Path.Combine( overlay.Nested.Root, LocalNames.WindowWayscriber )
        ];

        var app = await overlay
            .Launch( "app", arguments, cancellation: cancellation )
            .ConfigureAwait( false );

        var reference = await Reference( overlay, app, cancellation )
            .ConfigureAwait( false );

        await overlay
            .Chord( PropertyNames.O, "ctrl", "shift" )
            .ConfigureAwait( false );

        var result = Path.Combine( captures, LocalNames.WindowPng );
        await OwnedOverlay
            .Wait( ( ) => File.Exists( result ), app.Process, "The active-window capture", cancellation: cancellation )
            .ConfigureAwait( false );

        File.Copy( result, Path.Combine( options.Output, LocalNames.WindowPng ), overwrite: true );

        // The compositor reports the window in logical pixels; grim and the capture both have twice as many.
        var x = window[PropertyNames.At]![0]!.GetValue<int>( );
        var y = window[PropertyNames.At]![1]!.GetValue<int>( );
        var width = window[PropertyNames.Size]![0]!.GetValue<int>( );
        var height = window[PropertyNames.Size]![1]!.GetValue<int>( );
        using var plain = Png.Load( reference );
        using var expected = Png.Crop( plain, new SKRectI( x * Scale, y * Scale, (x + width) * Scale, (y + height) * Scale ) );
        using var captured = Png.Load( result );
        Proof.Require( captured.Width == width * Scale && captured.Height == height * Scale,
            $"The capture must be {width * Scale}x{height * Scale}, not {captured.Width}x{captured.Height}" );

        Proof.Require( Png.DifferenceBounds( expected, captured ) is null, "The capture must equal the plain grim crop of the window" );

        // The region picker snaps to the same window: over the frozen frame, a click without a drag picks it, cropped from that frame.
        await overlay
            .Chord( PropertyNames.S, "ctrl", "shift" )
            .ConfigureAwait( false );

        await app
            .SnapshotUntil( snapshot => snapshot
                                            .State[PropertyNames.Viewport]?[PropertyNames.Frozen]?[PropertyNames.Verified]
                                            ?.GetValue<bool>( ) ==
                                        true &&
                                        snapshot
                                            .Nodes( PropertyNames.RegionPicker )
                                            .Any( ), "The region picker over a verified freeze", cancellation: cancellation )
            .ConfigureAwait( false );

        // The compositor's windows arrive from hyprctl just after the picker opens.
        await Task
            .Delay( 500, cancellation )
            .ConfigureAwait( false );

        await overlay
            .Point( $"move {x + width / 2} {y + height / 2}\ndown\nup", cancellation )
            .ConfigureAwait( false );

        var picked = Path.Combine( captures, LocalNames.Window1Png );
        await OwnedOverlay
            .Wait( ( ) => File.Exists( picked ), app.Process, "The picked window", cancellation: cancellation )
            .ConfigureAwait( false );

        File.Copy( picked, Path.Combine( options.Output, LocalNames.PickedWindowPng ), overwrite: true );
        using var pickedImage = Png.Load( picked );
        Proof.Require( pickedImage.Width == width * Scale && pickedImage.Height == height * Scale,
            $"The picked window must be {width * Scale}x{height * Scale}, not {pickedImage.Width}x{pickedImage.Height}" );

        Png.SaveDifference( expected, pickedImage, Path.Combine( options.Output, LocalNames.PickedDifferencePng ) );
        Proof.Require( Png.DifferenceBounds( expected, pickedImage ) is null, "The picked window must equal the plain grim crop of the window" );
        await app
            .Stop( HarnessSignal.Terminate, 10 )
            .ConfigureAwait( false );

        return new JsonObject
        {
            [LocalNames.ScaledOutput] = Scale,
            [LocalNames.LogicalWindowRectangle] = new JsonArray( x, y, width, height ),
            [LocalNames.NativeCaptureSize] = new JsonArray( captured.Width, captured.Height ),
            [LocalNames.EqualsPlainGrimCrop] = true,
            [LocalNames.PickedWindowEqualsPlainGrimCrop] = true
        };
    }

    /// <summary>
    /// Takes the plain grim reference while the overlay is mapped and paints nothing: Shift+F9 hides the toolbar and F12 the status
    /// bar. Both come back before the capture, which must leave them out.
    /// </summary>
    private static async Task<string> Reference( OwnedOverlay overlay, OverlayApp app, CancellationToken cancellation )
    {
        await overlay
            .Chord( PropertyNames.F9, "shift" )
            .ConfigureAwait( false );

        await overlay
            .Press( PropertyNames.F12 )
            .ConfigureAwait( false );

        await OwnedOverlay
            .WaitAsync( async ( ) => Transparent( await app
                .Snapshot( cancellation: cancellation )
                .ConfigureAwait( false ) ), app.Process, "The overlay without its toolbar and status bar", cancellation: cancellation )
            .ConfigureAwait( false );

        var reference = await overlay
            .Screenshot( LocalNames.DesktopUnderOverlayPng )
            .ConfigureAwait( false );

        await overlay
            .Chord( PropertyNames.F9, "shift" )
            .ConfigureAwait( false );

        await overlay
            .Press( PropertyNames.F12 )
            .ConfigureAwait( false );

        await OwnedOverlay
            .WaitAsync( async ( ) => !Transparent( await app
                .Snapshot( cancellation: cancellation )
                .ConfigureAwait( false ) ), app.Process, "The overlay with its toolbar and status bar", cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Screenshot( LocalNames.OverlayPng )
            .ConfigureAwait( false );

        return reference;
    }

    private static bool Transparent( AppSnapshot snapshot )
    {
        using var frame = Png.Load( snapshot.Image );

        return Png.Colors( frame ) == 1 &&
               Png.Pixel( frame, 0, 0 )
                   .A ==
               0;
    }
}

file static class LocalNames
{
    internal const string DesktopUnderOverlayPng = "desktop-under-overlay.png";

    internal const string EqualsPlainGrimCrop = "equals_plain_grim_crop";

    internal const string LogicalWindowRectangle = "logical_window_rectangle";

    internal const string NativeCaptureSize = "native_capture_size";

    internal const string OverlayPng = "overlay.png";

    internal const string Phase7Window = "phase7-window";

    internal const string PickedDifferencePng = "picked-difference.png";

    internal const string PickedWindowEqualsPlainGrimCrop = "picked_window_equals_plain_grim_crop";

    internal const string PickedWindowPng = "picked-window.png";

    internal const string ScaledOutput = "scaled_output";

    internal const string Window1Png = "window_1.png";

    internal const string WindowPng = "window.png";

    internal const string WindowWayscriber = "window.wayscriber";
}
