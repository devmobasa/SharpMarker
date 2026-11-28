using System.Text.Json.Nodes;
using SharpMarker.Tooling;
using SkiaSharp;
using ToolingTokens = global::SharpMarker.Tooling;

namespace SharpMarker.Proofs.Demos;

/// <summary>
/// Save all boards as PDF from the owned compositor: two whiteboard scenes, each with a stroke in its own place. The PDF has a page per scene
/// at the screen's size in points, leaving out the live desktop's blank page, and poppler's rendering of each page shows that scene's stroke
/// where the overlay drew it, and not the other's.
/// </summary>
internal static partial class PdfExport
{
    internal static readonly Proof Proof = new( ProofGroups.Demo, ProtocolNames.PdfExport, "Save two scenes as a PDF and compare its pages with the overlay.",
        [ProofOptions.AppOption], [], [], Run );

    /// <summary>The whiteboard's colour.</summary>
    private static readonly SKColor Board = new( 248, 249, 252 );

    /// <summary>Where each scene's stroke is drawn, apart from the toolbar, the status bar and each other.</summary>
    private static readonly SKRectI[] Strokes = [new( 200, 300, 360, 420 ), new( 800, 300, 960, 420 )];

    private static async Task<JsonObject> Run( ProofOptions options, CancellationToken cancellation )
    {
        await using var overlay = await OwnedOverlay
            .Start( options, 1280, 800, cancellation: cancellation )
            .ConfigureAwait( false );

        var folder = Directory.CreateDirectory( overlay.Private( "TMPDIR", "saved" ) ).FullName;

        var config = overlay.Config( ProtocolNames.PdfJson,
            new JsonObject
            {
                [ToolingTokens.PropertyNames.SchemaVersion] = 1,
                [PropertyNames.Overlay] = new JsonObject { [PropertyNames.DefaultMode] = "whiteboard" },
                [PropertyNames.Capture] =
                    new JsonObject { [ToolingTokens.PropertyNames.ScreenshotDirectory] = folder, [PropertyNames.PdfFilenameTemplate] = "deck" },
                [PropertyNames.Session] = new JsonObject { [ToolingTokens.PropertyNames.Save] = false }
            } );

        var app = await overlay
            .Launch( "app", [CliOptions.Active, CliOptions.Verbose, CliOptions.Config, config], cancellation: cancellation )
            .ConfigureAwait( false );

        for ( var index = 0; index < Strokes.Length; index++ )
        {
            if ( index > 0 )
            {
                await overlay
                    .Palette( "new page" )
                    .ConfigureAwait( false );

                await app
                    .SnapshotUntil( snapshot => snapshot.Shapes.Count == 0, "A new, empty scene", cancellation: cancellation )
                    .ConfigureAwait( false );
            }

            var stroke = Strokes[index];
            await overlay
                .Point(
                    $"warp {stroke.Left + 10} {stroke.Top + 10}\ndown\nmove {stroke.MidX} {stroke.Bottom - 10}\nmove {stroke.Right - 10} " +
                    $"{stroke.Top + 10}\nup\nwarp 640 600", cancellation )
                .ConfigureAwait( false );

            await app
                .SnapshotUntil( snapshot => snapshot.Shapes.Count == 1, "Scene " + (index + 1) + "'s stroke", cancellation: cancellation )
                .ConfigureAwait( false );

            await overlay
                .Screenshot( $"scene-{index + 1}.png" )
                .ConfigureAwait( false );
        }

        await overlay
            .Chord( PropertyNames.K, "ctrl" )
            .ConfigureAwait( false );

        await overlay
            .Type( "save all boards as pdf" )
            .ConfigureAwait( false );

        await Task
            .Delay( 300, cancellation )
            .ConfigureAwait( false );

        await overlay
            .Screenshot( ProtocolNames.PalettePng )
            .ConfigureAwait( false );

        await overlay
            .Press( PropertyNames.Return )
            .ConfigureAwait( false );

        await app
            .SnapshotUntil( snapshot => snapshot
                .Ui.OfType<JsonObject>( )
                .Any( node => node[PropertyNames.Label]
                                  ?.GetValue<string>( ) ==
                              TokenNames.SavedDeckPdf ), "The saved toast naming deck.pdf", cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Screenshot( ProtocolNames.SavedPng )
            .ConfigureAwait( false );

        var pdf = Path.Combine( folder, PathNames.DeckPdf );
        Proof.Require( File.Exists( pdf ), "The PDF must be saved as " + pdf );
        File.Copy( pdf, Path.Combine( options.Output, PathNames.DeckPdf ), overwrite: true );

        var info = await Tool( "pdfinfo", [pdf], cancellation )
            .ConfigureAwait( false );

        Proof.Require( info.Contains( "Pages:           2", StringComparison.Ordinal ), "The PDF must have a page per scene:\n" + info );
        Proof.Require( info.Contains( "Page size:       1280 x 800 pts", StringComparison.Ordinal ), "Each page must be the screen's size:\n" + info );
        Proof.Require( info.Contains( "Creator:         Wayscriber", StringComparison.Ordinal ), "The PDF must name its creator:\n" + info );

        // A point to a pixel, as the overlay drew at scale 1.
        await Tool( "pdftoppm", [CliOptions.R, "72", CliOptions.Png, pdf, Path.Combine( options.Output, PathNames.Page )], cancellation )
            .ConfigureAwait( false );

        for ( var index = 0; index < Strokes.Length; index++ )
        {
            using var page = Png.Load( Path.Combine( options.Output, $"page-{index + 1}.png" ) );
            Proof.Require( page is { Width: 1280, Height: 800 }, $"Page {index + 1} must render at 1280 × 800, found {page.Width} × {page.Height}" );
            for ( var other = 0; other < Strokes.Length; other++ )
            {
                var marked = Marked( page, Strokes[other] );
                Proof.Require( other == index ? marked > 200 : marked == 0,
                    $"Page {index + 1} must " + (other == index ? "show" : "not show") + $" scene {other + 1}'s stroke, found {marked} marked pixels" );
            }

            // The stroke is where the overlay drew it: the same pixels are ink on the page and in the overlay's screenshot.
            using var screen = Png.Load( Path.Combine( options.Output, $"scene-{index + 1}.png" ) );
            var agreeing = Agreeing( page, screen, Strokes[index] );
            Proof.Require( agreeing > 0.9, $"Page {index + 1}'s stroke must lie where the overlay drew it, {agreeing:P0} of its ink agrees" );
        }

        await app
            .Stop( )
            .ConfigureAwait( false );

        await ExportWithOptions( overlay, options, folder, cancellation )
            .ConfigureAwait( false );

        await ImageUnderlays( overlay, options, folder, cancellation )
            .ConfigureAwait( false );

        return new JsonObject
        {
            [PropertyNames.Pages] = 2,
            [ProtocolNames.PageSizePoints] = "1280 × 800",
            [ProtocolNames.EachPageShowsItsScene] = true,
            [ProtocolNames.StrokesWhereTheOverlayDrewThem] = true,
            [ProtocolNames.A4PortraitWithMarginAndVectorLabels] = true,
            [ProtocolNames.FitContentPreservesTransparentImageUnderlays] = true
        };
    }

    private static async Task ExportWithOptions( OwnedOverlay overlay, ProofOptions options, string folder, CancellationToken cancellation )
    {
        var config = overlay.Config( ProtocolNames.OptionsJson,
            new JsonObject
            {
                [PropertyNames.Overlay] =
                    new JsonObject { [PropertyNames.DefaultMode] = "whiteboard", [ToolingTokens.PropertyNames.PreferredOutput] = "TEST" },
                [PropertyNames.Capture] =
                    new JsonObject { [ToolingTokens.PropertyNames.ScreenshotDirectory] = folder, [PropertyNames.PdfFilenameTemplate] = "options" },
                [PropertyNames.Pdf] = new JsonObject
                {
                    [PropertyNames.PageSize] = "A4",
                    [PropertyNames.Orientation] = "Portrait",
                    [PropertyNames.Fit] = "FitViewportToPage",
                    [PropertyNames.PageMargin] = 36,
                    [PropertyNames.Labels] = true,
                    [PropertyNames.LabelPosition] = "TopLeft",
                    [PropertyNames.LabelTemplate] = "{board_name} | {page_name} | {app_board}/{app_boards} | " +
                                                    "{export_board}/{export_boards} | {page}/{pages} | {document_page}/{document_pages}"
                },
                [PropertyNames.Session] = new JsonObject { [ToolingTokens.PropertyNames.Save] = false }
            } );

        var app = await overlay
            .Launch( ProtocolNames.OptionsApp, [CliOptions.Active, CliOptions.Verbose, CliOptions.Config, config], cancellation: cancellation )
            .ConfigureAwait( false );

        for ( var index = 0; index < 2; index++ )
        {
            if ( index > 0 )
            {
                await overlay
                    .Palette( "new page" )
                    .ConfigureAwait( false );
            }

            await overlay
                .Point( "warp 200 300\ndown\nmove 280 410\nmove 350 310\nup\nwarp 640 600", cancellation )
                .ConfigureAwait( false );
        }

        await overlay
            .Type( "t" )
            .ConfigureAwait( false );

        await overlay
            .Point( "click 500 400", cancellation )
            .ConfigureAwait( false );

        await overlay
            .Type( "PRIVATE CONTENT" )
            .ConfigureAwait( false );

        await overlay
            .Press( PropertyNames.Return )
            .ConfigureAwait( false );

        await app
            .SnapshotUntil( snapshot => snapshot.Shapes.Count == 2 &&
                                        snapshot
                                            .Session.ToJsonString( )
                                            .Contains( "PRIVATE CONTENT", StringComparison.Ordinal ), "The source text exists before redaction",
            cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Palette( "Redaction" )
            .ConfigureAwait( false );

        await overlay
            .Point( "warp 480 380\ndown\nmove 850 460\nup", cancellation )
            .ConfigureAwait( false );

        await overlay
            .Palette( "save all boards as pdf" )
            .ConfigureAwait( false );

        await app
            .SnapshotUntil( snapshot => snapshot
                .Ui.OfType<JsonObject>( )
                .Any( node => node[PropertyNames.Label]
                                  ?.GetValue<string>( ) ==
                              TokenNames.SavedOptionsPdf ), "Options PDF saved", cancellation: cancellation )
            .ConfigureAwait( false );

        var pdf = Path.Combine( folder, PathNames.OptionsPdf );
        File.Copy( pdf, Path.Combine( options.Output, PathNames.OptionsPdf ), overwrite: true );
        var info = await Tool( "pdfinfo", [pdf], cancellation )
            .ConfigureAwait( false );

        // Skia rounds page boxes to its 216 dpi effect grid; each dimension can grow or shrink by at most a third of a point.
        Proof.Require( info.Contains( "595.333 x 842 pts", StringComparison.Ordinal ), "Options PDF must use portrait A4:\n" + info );
        var text = await Tool( "pdftotext", [CliOptions.Layout, pdf, "-"], cancellation )
            .ConfigureAwait( false );

        Proof.Require(
            text.Contains( "Whiteboard | Page 1 | 2/3 | 1/1 | 1/2 | 1/2", StringComparison.Ordinal ) &&
            text.Contains( "Whiteboard | Page 2 | 2/3 | 1/1 | 2/2 | 2/2", StringComparison.Ordinal ),
            "All ten placeholders must resolve to saved and exported positions:\n" + text );

        Proof.Require( !text.Contains( "PRIVATE", StringComparison.Ordinal ), "Redacted content must not become PDF text when labels are enabled" );
        var images = await Tool( "pdfimages", [CliOptions.List, pdf], cancellation )
            .ConfigureAwait( false );

        Proof.Require( images
                           .Split( '\n' )
                           .Count( line => line.Contains( " image ", StringComparison.Ordinal ) ) ==
                       1, "Only the redacted page must be rasterized; the first page stays vector:\n" + images );

        await Tool( "pdftoppm", [CliOptions.R, "72", CliOptions.Png, pdf, Path.Combine( options.Output, PathNames.OptionsPage )], cancellation )
            .ConfigureAwait( false );

        using var page = Png.Load( Path.Combine( options.Output, PathNames.OptionsPage1Png ) );

        // Independent paper geometry: 1280 × 800 fits into 523.276 × 769.89 at x=36, y=257.421.
        Proof.Require( page is { Width: 596, Height: 842 }, "A4 raster dimensions at 72 dpi" );
        Proof.Require( page.GetPixel( 10, 400 ) == SKColors.White, "Blank paper margins must remain outside the board" );
        Proof.Require( Marked( page, new( 110, 375, 185, 430 ) ) > 50, "The fitted stroke must land at its centred paper position" );
        Proof.Require( page.GetPixel( 36, 258 )
            .Red is > 230 and < 255, "The board must begin inside the paper margin" );

        await overlay
            .Screenshot( ProtocolNames.OptionsSavedPng )
            .ConfigureAwait( false );

        await app
            .Stop( )
            .ConfigureAwait( false );
    }

    private static async Task<string> Tool( string name, string[] arguments, CancellationToken cancellation )
    {
        var result = await ToolProcess
            .Run( name, arguments, timeout: TimeSpan.FromSeconds( 30 ), cancellation: cancellation, maxCharacters: 64 * 1024 )
            .ConfigureAwait( false );

        Proof.Require( result.ExitCode == 0, $"{name} failed: {result.Error}\n{name} comes with poppler; check that it is installed." );

        return result.Output;
    }

    /// <summary>The pixels in an area that are not the board's colour.</summary>
    private static int Marked( SKBitmap image, SKRectI area )
    {
        var marked = 0;
        for ( var y = Math.Max( 0, area.Top ); y < Math.Min( image.Height, area.Bottom ); y++ )
        {
            for ( var x = Math.Max( 0, area.Left ); x < Math.Min( image.Width, area.Right ); x++ )
            {
                marked += Ink( image.GetPixel( x, y ) ) ? 1 : 0;
            }
        }

        return marked;
    }

    /// <summary>Of the clear ink in an area on either image, the share that is ink on both.</summary>
    private static double Agreeing( SKBitmap page, SKBitmap screen, SKRectI area )
    {
        var both = 0;
        var either = 0;
        for ( var y = area.Top; y < area.Bottom; y++ )
        {
            for ( var x = area.Left; x < area.Right; x++ )
            {
                var (onPage, onScreen) = (Strong( page.GetPixel( x, y ) ), Strong( screen.GetPixel( x, y ) ));
                both += onPage && onScreen ? 1 : 0;
                either += onPage || onScreen ? 1 : 0;
            }
        }

        return either == 0 ? 0 : ( double ) both / either;
    }

    private static bool Ink( SKColor color ) =>
        Math.Abs( color.Red - Board.Red ) + Math.Abs( color.Green - Board.Green ) + Math.Abs( color.Blue - Board.Blue ) > 24;

    /// <summary>The stroke's body, not its antialiased edge, whose shade the two renderers draw a little differently.</summary>
    private static bool Strong( SKColor color ) =>
        Math.Abs( color.Red - Board.Red ) + Math.Abs( color.Green - Board.Green ) + Math.Abs( color.Blue - Board.Blue ) > 200;
}
