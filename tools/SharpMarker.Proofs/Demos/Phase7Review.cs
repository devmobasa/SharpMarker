using System.Globalization;
using System.Text.Json.Nodes;
using SharpMarker.Tooling;
using SkiaSharp;
using ConfigTokens = global::SharpMarker.Config;
using ToolingTokens = global::SharpMarker.Tooling;

namespace SharpMarker.Proofs.Demos;

/// <summary>
/// Exports a canvas with ink and text, then crops it in review and delivers the crop to the real clipboard and to a file. Pointer
/// positions are logical, as on a scale-1 output; the output can be larger and scaled.
/// </summary>
internal static class Phase7Review
{
    private const string WidthOption = "--width";

    private const string HeightOption = "--height";

    private const string ScaleOption = "--scale";

    internal static readonly Proof Proof = new( ProofGroups.Demo, LocalNames.Phase7Review, "Export a canvas and deliver a review crop exactly.",
        [ProofOptions.AppOption], [WidthOption, HeightOption, ScaleOption], [], Run );

    private static async Task<JsonObject> Run( ProofOptions options, CancellationToken cancellation )
    {
        var width = int.Parse( options.Arguments.Optional( WidthOption ) ?? "1280", CultureInfo.InvariantCulture );
        var height = int.Parse( options.Arguments.Optional( HeightOption ) ?? "720", CultureInfo.InvariantCulture );
        var scale = double.Parse( options.Arguments.Optional( ScaleOption ) ?? "1", CultureInfo.InvariantCulture );
        await using var overlay = await OwnedOverlay
            .Start( options, width, height, scale, cancellation: cancellation )
            .ConfigureAwait( false );

        // The pointer spans the output in physical pixels; these scripts place it in logical ones.
        string At( int x, int y ) => $"{( int ) Math.Round( x * scale )} {( int ) Math.Round( y * scale )}";

        Task Point( string script ) => overlay.Point( script, cancellation );

        await Point( $"warp {At( 2, 700 )}" )
            .ConfigureAwait( false );

        var captures = Directory.CreateDirectory( overlay.Private( "TMPDIR", "captures" ) ).FullName;

        var config = overlay.Config( ProtocolNames.ReviewJson,
            new JsonObject
            {
                [ToolingTokens.PropertyNames.SchemaVersion] = 1,
                [PropertyNames.Overlay] = new JsonObject { [PropertyNames.DefaultMode] = "whiteboard" },
                [PropertyNames.Session] = new JsonObject { [ToolingTokens.PropertyNames.Save] = false },
                [PropertyNames.Capture] = new JsonObject
                {
                    [ToolingTokens.PropertyNames.ScreenshotDirectory] = captures,
                    [PropertyNames.FilenameTemplate] = "canvas",
                    [ToolingTokens.PropertyNames.CopyToClipboard] = false
                }
            } );

        string[] arguments =
        [
            CliOptions.Active, CliOptions.Verbose, CliOptions.Config, config, CliOptions.Session,
            Path.Combine( overlay.Nested.Root, LocalNames.ReviewWayscriber )
        ];

        var app = await overlay
            .Launch( "app", arguments, cancellation: cancellation )
            .ConfigureAwait( false );

        await Point( $"move {At( 400, 300 )}\ndown\nmove {At( 600, 450 )}\nup" )
            .ConfigureAwait( false );

        await overlay
            .Press( PropertyNames.T )
            .ConfigureAwait( false );

        await Point( $"move {At( 500, 400 )}\ndown\nup" )
            .ConfigureAwait( false );

        await overlay
            .Type( "Review export" )
            .ConfigureAwait( false );

        await overlay
            .Press( ConfigTokens.PropertyNames.Escape )
            .ConfigureAwait( false );

        await Point( $"warp {At( 2, 700 )}" )
            .ConfigureAwait( false );

        await overlay
            .Chord( PropertyNames.E, "ctrl", "alt" )
            .ConfigureAwait( false );

        var exported = Path.Combine( captures, LocalNames.CanvasPng );
        await OwnedOverlay
            .Wait( ( ) => File.Exists( exported ), app.Process, "The canvas export", cancellation: cancellation )
            .ConfigureAwait( false );

        File.Copy( exported, Path.Combine( options.Output, LocalNames.CanvasPng ), overwrite: true );
        using var image = Png.Load( exported );
        RequireExport( image, width, height );

        var review = new Review( overlay, app, cancellation );
        await overlay
            .Chord( PropertyNames.V, "ctrl", "alt" )
            .ConfigureAwait( false );

        await review
            .Until( PropertyNames.ReviewImage, _ => true, "The review" )
            .ConfigureAwait( false );

        var shapes = review.Latest!.Shapes;
        Proof.Require( shapes.Any( shape => shape[PropertyNames.Type]
                                                ?.GetValue<string>( ) ==
                                            TokenNames.Stroke ), "The reviewed canvas must hold the pen stroke" );

        Proof.Require( shapes.Any( shape => shape[PropertyNames.Type]
                                                ?.GetValue<string>( ) ==
                                            TokenNames.Text &&
                                            shape[PropertyNames.Text]
                                                ?.GetValue<string>( ) ==
                                            LocalNames.ReviewExport ), "The reviewed canvas must hold the text \"Review export\"" );

        await overlay
            .Key( CliOptions.CliOptionsM, "ctrl", CliOptions.CliOptionsM, "alt", CliOptions.K, "Right",
                CliOptions.K, "Down", CliOptions.M, "alt", CliOptions.M, "ctrl" )
            .ConfigureAwait( false );

        await overlay
            .Screenshot( LocalNames.ReviewCroppedPng )
            .ConfigureAwait( false );

        using var expected = Png.Crop( image, new SKRectI( 1, 1, width, height ) );
        await DeliverToClipboard( overlay, app, expected, cancellation )
            .ConfigureAwait( false );

        await review
            .Until( LocalNames.ReviewStatus, label => label.StartsWith( "Copied ", StringComparison.Ordinal ), "The Copied status" )
            .ConfigureAwait( false );

        await overlay
            .Chord( PropertyNames.S, "ctrl" )
            .ConfigureAwait( false );

        var saved = Path.Combine( captures, LocalNames.Canvas1Png );
        await OwnedOverlay
            .Wait( ( ) => File.Exists( saved ), app.Process, "The saved crop", cancellation: cancellation )
            .ConfigureAwait( false );

        File.Copy( saved, Path.Combine( options.Output, LocalNames.CropFilePng ), overwrite: true );
        using ( var file = Png.Load( saved ) )
        {
            Proof.Require( Png.DifferenceBounds( expected, file ) is null, "The saved crop must equal the selected export pixels" );
        }

        Proof.Require( !app.Process.HasExited, "Copying a review crop must not exit" );
        await overlay
            .Screenshot( ProtocolNames.ReviewDeliveredPng )
            .ConfigureAwait( false );

        await review
            .Until( LocalNames.ReviewStatus, label => label.StartsWith( "Saved ", StringComparison.Ordinal ), "The Saved status" )
            .ConfigureAwait( false );

        await overlay
            .Press( ConfigTokens.PropertyNames.Escape )
            .ConfigureAwait( false );

        await OwnedOverlay
            .WaitAsync( async ( ) => !(await review
                .Snapshot( )
                .ConfigureAwait( false )).Any( node => Key( node ) == LocalNames.ReviewImage ), app.Process, "Closing the review", cancellation: cancellation )
            .ConfigureAwait( false );

        await app
            .Stop( HarnessSignal.Terminate, 10 )
            .ConfigureAwait( false );

        return new JsonObject
        {
            [LocalNames.NativeExportWithInkAndText] = true,
            [LocalNames.ToolbarExcluded] = true,
            [LocalNames.CropClipboardExact] = true,
            [LocalNames.CropFileExact] = true,
            [LocalNames.ReviewCopyKeepsAppRunning] = true,
            [LocalNames.OutputSize] = new JsonArray( width, height ),
            [LocalNames.OutputScale] = scale
        };
    }

    private static void RequireExport( SKBitmap image, int width, int height )
    {
        Proof.Require( image.Width == width && image.Height == height, $"The export must be {width}x{height}, not {image.Width}x{image.Height}" );
        Proof.Require( Png.Pixel( image, 30, 30 ) is { R: 248, G: 249, B: 252 }, "Toolbar must not enter the export" );
        Proof.Require( Png.Colors( image ) > 20, "Committed ink and text must be present" );
    }

    /// <summary>Ctrl+C copies the crop: the real clipboard must offer exactly the selected pixels as PNG.</summary>
    private static async Task DeliverToClipboard( OwnedOverlay overlay, OverlayApp app, SKBitmap expected, CancellationToken cancellation )
    {
        await overlay
            .Chord( PropertyNames.C, "ctrl" )
            .ConfigureAwait( false );

        byte[]? clipboard = null;
        await OwnedOverlay
            .WaitAsync( async ( ) => (clipboard = await overlay
                .ClipboardRead( FormatNames.ImagePng )
                .ConfigureAwait( false )) is not null, app.Process, "The copied crop", cancellation: cancellation )
            .ConfigureAwait( false );

        var copy = Path.Combine( overlay.Output, LocalNames.CropClipboardPng );
        await File
            .WriteAllBytesAsync( copy, clipboard!, cancellation )
            .ConfigureAwait( false );

        using var actual = Png.Load( copy );
        Proof.Require( actual.Width == expected.Width && actual.Height == expected.Height,
            $"The copied crop must be {expected.Width}x{expected.Height}, not {actual.Width}x{actual.Height}" );

        Proof.Require( Png.DifferenceBounds( expected, actual ) is null, "The copied crop must equal the selected export pixels" );
    }

    private static string? Key( JsonObject node ) => node[PropertyNames.Key]
        ?.GetValue<string>( );

    /// <summary>Snapshots of the review that keep the latest session and every UI tree as evidence.</summary>
    private sealed class Review( OwnedOverlay overlay, OverlayApp app, CancellationToken cancellation )
    {
        private int _step;

        public AppSnapshot? Latest { get; private set; }

        public async Task<List<JsonObject>> Snapshot( )
        {
            Latest = await app
                .Snapshot( cancellation: cancellation )
                .ConfigureAwait( false );

            File.Copy( Latest.Image + StorageNames.SessionJson, Path.Combine( overlay.Output, LocalNames.SessionJson ), overwrite: true );
            var ui = Latest.Ui;
            overlay.Keep( ProtocolNames.Ui + (++_step).ToString( CultureInfo.InvariantCulture ) + StorageNames.Json, ui );

            return [.. ui.OfType<JsonObject>( )];
        }

        /// <summary>Waits until a node with this key has a label the condition accepts.</summary>
        public Task Until( string key, Func<string, bool> label, string what ) => OwnedOverlay.WaitAsync( async ( ) => (await Snapshot( )
            .ConfigureAwait( false )).Any( node => Key( node ) == key &&
                                                   label( node[PropertyNames.Label]
                                                              ?.GetValue<string>( ) ??
                                                          "" ) ), app.Process, what, cancellation: cancellation );
    }
}

file static class LocalNames
{
    internal const string Canvas1Png = "canvas_1.png";

    internal const string CanvasPng = "canvas.png";

    internal const string CropClipboardExact = "crop_clipboard_exact";

    internal const string CropClipboardPng = "crop-clipboard.png";

    internal const string CropFileExact = "crop_file_exact";

    internal const string CropFilePng = "crop-file.png";

    internal const string NativeExportWithInkAndText = "native_export_with_ink_and_text";

    internal const string OutputScale = "output_scale";

    internal const string OutputSize = "output_size";

    internal const string Phase7Review = "phase7-review";

    internal const string ReviewCopyKeepsAppRunning = "review_copy_keeps_app_running";

    internal const string ReviewCroppedPng = "review-cropped.png";

    internal const string ReviewExport = "Review export";

    internal const string ReviewImage = "review:image";

    internal const string ReviewWayscriber = "review.wayscriber";

    internal const string ReviewStatus = "review:status";

    internal const string SessionJson = "session.json";

    internal const string ToolbarExcluded = "toolbar_excluded";
}
