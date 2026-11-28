using System.Text.Json.Nodes;
using SkiaSharp;
using ToolingTokens = global::SharpMarker.Tooling;

namespace SharpMarker.Proofs.Demos;

internal static partial class PdfExport
{
    private static async Task ImageUnderlays( OwnedOverlay overlay, ProofOptions options, string folder, CancellationToken cancellation )
    {
        using var transparent = new SKBitmap( 40, 20 );
        transparent.Erase( SKColors.Transparent );
        using var png = transparent.Encode( SKEncodedImageFormat.Png, 100 );
        var failures = new List<string>( );
        foreach ( var redacted in new[] { false, true } )
        {
            var name = redacted ? LocalNames.ImageRedacted : LocalNames.ImageVector;
            var config = overlay.Config( name + StorageNames.Json,
                new JsonObject
                {
                    [PropertyNames.Overlay] =
                        new JsonObject { [PropertyNames.DefaultMode] = "blackboard", [ToolingTokens.PropertyNames.PreferredOutput] = "TEST" },
                    [PropertyNames.Capture] =
                        new JsonObject { [ToolingTokens.PropertyNames.ScreenshotDirectory] = folder, [PropertyNames.PdfFilenameTemplate] = name },
                    [PropertyNames.Pdf] = new JsonObject
                    {
                        [PropertyNames.PageSize] = "Custom",
                        [LocalNames.CustomWidth] = 320,
                        [LocalNames.CustomHeight] = 240,
                        [PropertyNames.Fit] = "FitContentToPage"
                    },
                    [PropertyNames.Session] = new JsonObject { [ToolingTokens.PropertyNames.Save] = false }
                } );

            var app = await overlay
                .Launch( name, [CliOptions.Active, CliOptions.Verbose, CliOptions.Config, config], cancellation: cancellation )
                .ConfigureAwait( false );

            await overlay
                .ClipboardOffer( FormatNames.ImagePng, png.ToArray( ), cancellation: cancellation )
                .ConfigureAwait( false );

            await overlay
                .Palette( "Paste image as page" )
                .ConfigureAwait( false );

            await app
                .SnapshotUntil( snapshot => snapshot
                                                .ActiveScene[PropertyNames.Background]?[PropertyNames.Type]
                                                ?.ToString( ) ==
                                            TokenNames.Image, "The transparent PNG is the page background", cancellation: cancellation )
                .ConfigureAwait( false );

            await overlay
                .Palette( "Colour: White" )
                .ConfigureAwait( false );

            await overlay
                .Point( "warp 600 400\ndown\nmove 640 440\nmove 680 400\nup", cancellation )
                .ConfigureAwait( false );

            if ( redacted )
            {
                await overlay
                    .Palette( "Redaction" )
                    .ConfigureAwait( false );

                await overlay
                    .Point( "warp 620 410\ndown\nmove 650 430\nup", cancellation )
                    .ConfigureAwait( false );
            }

            await app
                .SnapshotUntil( snapshot => snapshot.Shapes.Count == (redacted ? 2 : 1), "The off-origin annotations are committed",
                    cancellation: cancellation )
                .ConfigureAwait( false );

            await overlay
                .Palette( "save page as pdf" )
                .ConfigureAwait( false );

            await app
                .SnapshotUntil( snapshot => snapshot
                    .Ui.OfType<JsonObject>( )
                    .Any( node => node[PropertyNames.Label]
                                      ?.GetValue<string>( ) ==
                                  "Saved " + name + LocalNames.Pdf ), "The fit-content image PDF is saved", cancellation: cancellation )
                .ConfigureAwait( false );

            var pdf = Path.Combine( folder, name + LocalNames.Pdf );
            File.Copy( pdf, Path.Combine( options.Output, name + LocalNames.Pdf ), overwrite: true );
            await Tool( "pdftoppm", [LocalNames.Singlefile, CliOptions.R, "72", CliOptions.Png, pdf, Path.Combine( options.Output, name )], cancellation )
                .ConfigureAwait( false );

            using var rendered = Png.Load( Path.Combine( options.Output, name + ToolingTokens.PathNames.Png ) );
            using var content = Png.Crop( rendered, new( 40, 40, 280, 200 ) );
            var ink = content.Pixels.Count( pixel => pixel is { Red: > 200, Green: > 200, Blue: > 200 } );
            Proof.Require( ink > 80, "The white annotations must remain visible against the image page's underlay" );
            foreach ( var point in new[] { new SKPointI( 20, 120 ), new( 300, 120 ), new( 160, 25 ), new( 160, 215 ) } )
            {
                var pixel = rendered.GetPixel( point.X, point.Y );
                if ( pixel.Red >= 60 || pixel.Green >= 60 || pixel.Blue >= 60 )
                {
                    failures.Add( $"{name}: underlay at {point} is {pixel}, expected the blackboard" );
                }
            }

            var images = await Tool( "pdfimages", [CliOptions.List, pdf], cancellation )
                .ConfigureAwait( false );

            var pageRaster = images
                .Split( '\n' )
                .Any( line => line.Split( ( char[]? ) null, StringSplitOptions.RemoveEmptyEntries ) is { Length: > 5 } fields &&
                              fields[2] == TokenNames.Image &&
                              int.TryParse( fields[3], out var width ) &&
                              width > 40 );

            Proof.Require( pageRaster == redacted, "Only the redacted page should embed a raster larger than its 40-pixel source image" );
            await app
                .Stop( )
                .ConfigureAwait( false );
        }

        Proof.Require( failures.Count == 0, string.Join( '\n', failures ) );
    }
}

file static class LocalNames
{
    internal const string CustomHeight = "customHeight";

    internal const string CustomWidth = "customWidth";

    internal const string ImageRedacted = "image-redacted";

    internal const string ImageVector = "image-vector";

    internal const string Pdf = ".pdf";

    internal const string Singlefile = "-singlefile";
}
