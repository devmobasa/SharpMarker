using System.Text.Json.Nodes;
using SkiaSharp;
using ToolingTokens = global::SharpMarker.Tooling;

namespace SharpMarker.Proofs.Demos;

/// <summary>
/// A picture of all monitors. TEST and SECOND side by side with a gap between them, an image of four coloured quadrants floating on SECOND,
/// and a stroke drawn on each monitor. Screenshot: all monitors saves one picture of the whole layout: TEST's desktop with its stroke,
/// SECOND's desktop with the image and its stroke, each where it stands in the layout, and none of the overlay's chrome.
/// </summary>
internal static class MonitorPicture
{
    internal static readonly Proof Proof = new( ProofGroups.Demo, LocalNames.MonitorPicture,
        "Save one picture of every monitor taking part, each with its own drawing.", [ProofOptions.AppOption], [], [], Run );

    private const int Width = 960;

    private const int Height = 540;

    private const int LayoutWidth = 1960;

    /// <summary>Where SECOND sits in the layout, 40 past TEST's right edge.</summary>
    private const int SecondLeft = 1000;

    /// <summary>How long the pointer rests, and a frame or two after a change shows.</summary>
    private const int SettleMs = 600;

    /// <summary>The image's place on SECOND, in SECOND's own coordinates, as the window rule floats it.</summary>
    private static readonly SKRectI Pattern = SKRectI.Create( 100, 50, 400, 300 );

    /// <summary>Where each stroke is drawn, in the layout, below the image.</summary>
    private const int StrokeY = 450;

    private static async Task<JsonObject> Run( ProofOptions options, CancellationToken cancellation )
    {
        await using var overlay = await OwnedOverlay
            .Start( options, Width, Height, cancellation: cancellation )
            .ConfigureAwait( false );

        await MonitorSteps
            .AddSecond( overlay, "mode=\"960x540@60\",position=\"1000x0\",scale=1" )
            .ConfigureAwait( false );

        await overlay
            .PlacePattern( 1100, 50, 400, 300 )
            .ConfigureAwait( false );

        // The overlay owns the image viewer, and ends it with the compositor.
        await overlay
            .ShowPattern( cancellation, Pattern.Width, Pattern.Height )
            .ConfigureAwait( false );

        await overlay
            .Gesture( $"move 300 300\nsleep {SettleMs}", LayoutWidth, Height, cancellation, desktop: true )
            .ConfigureAwait( false );

        var pictures = Directory.CreateDirectory( overlay.Private( "TMPDIR", LocalNames.Pictures ) ).FullName;
        var app = await Launch( overlay, pictures, cancellation )
            .ConfigureAwait( false );

        await DrawOnBoth( overlay, app, cancellation )
            .ConfigureAwait( false );

        var picture = await SaveAllMonitors( overlay, pictures, cancellation )
            .ConfigureAwait( false );

        var whole = Checked( picture );

        await app
            .Stop( )
            .ConfigureAwait( false );

        return new JsonObject { [LocalNames.EveryMonitorPictured] = whole };
    }

    private static async Task<OverlayApp> Launch( OwnedOverlay overlay, string pictures, CancellationToken cancellation )
    {
        var config = overlay.Config( LocalNames.ConfigJson,
            new JsonObject
            {
                [ToolingTokens.PropertyNames.SchemaVersion] = 1,
                [PropertyNames.Overlay] = new JsonObject { [PropertyNames.DefaultMode] = "transparent", [LocalNames.UseSeveralMonitors] = true },
                [PropertyNames.Toolbar] = new JsonObject { [PropertyNames.IdleFade] = false },
                [LocalNames.Capture] = new JsonObject { [LocalNames.ScreenshotDirectory] = pictures, [LocalNames.CopyToClipboard] = false },
                [PropertyNames.Session] = new JsonObject { [ToolingTokens.PropertyNames.Save] = false }
            } );

        var app = await overlay
            .Launch( LocalNames.Picturing, [CliOptions.Active, CliOptions.Verbose, CliOptions.Config, config], cancellation: cancellation )
            .ConfigureAwait( false );

        await MonitorSteps.FocusDrawing( overlay, app, cancellation )
            .ConfigureAwait( false );

        await OwnedOverlay
            .WaitAsync( ( ) => MonitorSteps.MappedOn( overlay, [overlay.TestOutput, overlay.SecondOutput] ), app.Process, "Both monitors",
                cancellation: cancellation )
            .ConfigureAwait( false );

        await app
            .SnapshotUntil( snapshot => MonitorSteps.ActiveOutput( snapshot ) == overlay.TestOutput, "The showing opening on TEST",
                cancellation: cancellation )
            .ConfigureAwait( false );

        return app;
    }

    /// <summary>A stroke on TEST, then one on SECOND, which draws there at once with the pen while the toolbar is on TEST.</summary>
    private static async Task DrawOnBoth( OwnedOverlay overlay, OverlayApp app, CancellationToken cancellation )
    {
        foreach ( var left in new[] { 200, SecondLeft + 200 } )
        {
            await overlay
                .Gesture( $"move {left} {StrokeY}\nsleep 150\ndown\nsleep 60\npath {left + 100},{StrokeY} {left + 200},{StrokeY}\nsleep 150\nup",
                    LayoutWidth, Height, cancellation, desktop: true )
                .ConfigureAwait( false );
        }

        await app
            .SnapshotUntil( snapshot => snapshot.Shapes.Count == 2, "A stroke on each monitor", cancellation: cancellation )
            .ConfigureAwait( false );
    }

    /// <summary>Screenshot: all monitors, from the palette on the toolbar's monitor, and the picture it saves.</summary>
    private static async Task<string> SaveAllMonitors( OwnedOverlay overlay, string pictures, CancellationToken cancellation )
    {
        await overlay
            .Gesture( $"move 300 300\nsleep {SettleMs}", LayoutWidth, Height, cancellation, desktop: true )
            .ConfigureAwait( false );

        await overlay
            .Chord( PropertyNames.K, "ctrl" )
            .ConfigureAwait( false );

        await overlay
            .Type( LocalNames.Query )
            .ConfigureAwait( false );

        // Two monitors paint each keystroke; the palette filters before Enter chooses its first result.
        await Task
            .Delay( SettleMs, cancellation )
            .ConfigureAwait( false );

        await overlay
            .Press( PropertyNames.Return )
            .ConfigureAwait( false );

        string? saved = null;
        await OwnedOverlay
            .WaitAsync( ( ) =>
            {
                saved = Directory
                    .EnumerateFiles( pictures, "*.png" )
                    .FirstOrDefault( );

                return Task.FromResult( saved is not null && new FileInfo( saved ).Length > 0 );
            }, null, "The picture of all monitors", cancellation: cancellation )
            .ConfigureAwait( false );

        File.Copy( saved!, Path.Combine( overlay.Output, LocalNames.PicturePng ), overwrite: true );

        return saved!;
    }

    /// <summary>
    /// The picture spans the whole layout, TEST and SECOND with the gap between, and shows each monitor's stroke and SECOND's image where
    /// they stand in the layout.
    /// </summary>
    private static bool Checked( string picture )
    {
        using var image = Png.Load( picture );
        var size = (image.Width, image.Height);
        var testStroke = image.GetPixel( 300, StrokeY );
        var secondStroke = image.GetPixel( SecondLeft + 300, StrokeY );
        var green = image.GetPixel( SecondLeft + Pattern.Left + 300, Pattern.Top + 60 );
        var whole = size == (LayoutWidth, Height) && IsInk( testStroke ) && IsInk( secondStroke ) && IsGreen( green );
        Proof.Require( whole,
            $"The picture must be {LayoutWidth}x{Height} with both strokes ({testStroke}, {secondStroke}) and SECOND's image ({green}), found {size}." );

        var chromeless = !HasBrightPixel( image, ToolbarBand ) && !HasBrightPixel( image, StatusBand );
        Proof.Require( chromeless, "The picture must hold none of the overlay's chrome where TEST shows its toolbar and status line." );

        return whole && chromeless;
    }

    /// <summary>Where TEST shows the toolbar's light icons, across its top.</summary>
    private static readonly SKRectI ToolbarBand = SKRectI.Create( 0, 4, Width, 36 );

    /// <summary>Where TEST shows the status line's white text, at its bottom left.</summary>
    private static readonly SKRectI StatusBand = SKRectI.Create( 8, 508, 580, 24 );

    /// <summary>The least each channel of the chrome's light icons and text has; the desktop beneath them is dark.</summary>
    private const int BrightChannel = 180;

    /// <summary>Whether any pixel in an area is as bright as chrome's icons and text, checked every other pixel.</summary>
    private static bool HasBrightPixel( SKBitmap image, SKRectI area )
    {
        for ( var y = area.Top; y < area.Bottom; y += 2 )
        {
            for ( var x = area.Left; x < area.Right; x += 2 )
            {
                var color = image.GetPixel( x, y );
                if ( color.Red > BrightChannel && color.Green > BrightChannel && color.Blue > BrightChannel )
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>The least strong channel of a strong colour.</summary>
    private const int StrongChannel = 120;

    /// <summary>The most a strong colour has of a channel it lacks.</summary>
    private const int WeakChannel = 80;

    /// <summary>The pen's default red ink.</summary>
    private static bool IsInk( SKColor color ) => color.Red > StrongChannel && color.Green < WeakChannel && color.Blue < WeakChannel;

    private static bool IsGreen( SKColor color ) => color.Green > StrongChannel && color.Red < WeakChannel && color.Blue < WeakChannel;
}

file static class LocalNames
{
    internal const string Capture = "capture";

    internal const string ConfigJson = "picturing.json";

    internal const string CopyToClipboard = "copyToClipboard";

    internal const string EveryMonitorPictured = "every_monitor_pictured";

    internal const string MonitorPicture = "monitor-picture";

    internal const string Picturing = "picturing";

    internal const string PicturePng = "all-monitors.png";

    internal const string Pictures = "pictures";

    internal const string Query = "all monitors";

    internal const string ScreenshotDirectory = "screenshotDirectory";

    internal const string UseSeveralMonitors = "useSeveralMonitors";
}
