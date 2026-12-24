using System.Text.Json.Nodes;
using SharpMarker.Domain;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Rendering;
using SharpMarker.Tooling;
using SkiaSharp;
using ToolingTokens = global::SharpMarker.Tooling;

namespace SharpMarker.Proofs.Demos;

/// <summary>Offline raster, PDF and SVG parity, with independent Poppler and librsvg rasterization.</summary>
internal static class BidiExports
{
    internal static readonly Proof Proof = new( ProofGroups.Demo, "rtl-exports",
        "Compare Hebrew, Arabic and mixed text in PNG, PDF and SVG, without a desktop.", [], [], [], Run );

    private const int Width = 640;

    private const int Height = 200;

    private const int InkThreshold = 200;

    private const int RasterTolerance = 1;

    private const double MaximumUnmatchedFraction = .01;

    private static async Task<JsonObject> Run( ProofOptions options, CancellationToken cancellation )
    {
        var cases = new JsonArray( );
        foreach ( var (name, value, font) in new[]
        {
            ("hebrew", "שלום עולם", "NotoSansHebrew-Subset.ttf"),
            ("arabic", "مرحبا بالعالم", "NotoSansArabic-Subset.ttf"),
            ("mixed", "אב abc 123 גד", "NotoSansHebrew-Subset.ttf")
        } )
        {
            var bytes = File.ReadAllBytes( Path.Combine( options.Root, "tests", "SharpMarker.TestSupport", "Fixtures", "Bidi", font ) );
            var result = await Compare( options.Output, name, value, bytes, cancellation ).ConfigureAwait( false );
            cases.Add( result );
        }

        return new( )
        {
            ["cases"] = cases,
            [ToolingTokens.ProtocolNames.OwnedCompositor] = false,
            ["desktopConnected"] = false
        };
    }

    private static async Task<JsonObject> Compare( string output, string name, string value, byte[] font, CancellationToken cancellation )
    {
        var style = new TextStyle( "Fixture", 36 );
        ValidateDirection( font, value, style );
        var shape = new TextShape
        {
            Id = ShapeId.New( ),
            Placement = new( new( 40, 50 ), 0 ),
            Text = value,
            TextStyle = style,
            Style = Session.Create( ).Tools.StyleFor( Tool.Text ) with { Stroke = new( 0, 0, 0 ) }
        };
        var scene = Scene.Create( name, new InheritBackground( ) ) with { Shapes = [shape] };
        var backdrop = Backdrop.Of( BoardLook.Solid( new( 255, 255, 255 ) ), scene.Background );
        var view = new Viewport( new( Width, Height ) );
        var page = new PdfPage( scene, backdrop, view );
        var prefix = Path.Combine( output, name );
        File.WriteAllBytes( prefix + ".png", DocumentRaster.Render( scene, backdrop, view, Width, Height, _ => null, _ => null, font ) );
        File.WriteAllBytes( prefix + ".pdf", DocumentPdf.Render( [page], name, 1, _ => null, _ => null, DateTimeOffset.UnixEpoch, font ) );
        File.WriteAllBytes( prefix + ".svg", DocumentSvg.Render( [page], 1, _ => null, _ => null, font )[0] );
        await Rasterize( "pdftoppm", ["-singlefile", "-r", "72", "-png", prefix + ".pdf", prefix + "-pdf"], cancellation )
            .ConfigureAwait( false );
        await Rasterize( "rsvg-convert", ["--background-color", "white", "--output", prefix + "-svg.png", prefix + ".svg"], cancellation )
            .ConfigureAwait( false );
        using var png = Png.Load( prefix + ".png" );
        using var pdf = Png.Load( prefix + "-pdf.png" );
        using var svg = Png.Load( prefix + "-svg.png" );
        var pdfError = CompareMasks( png, pdf );
        var svgError = CompareMasks( png, svg );
        Proof.Require( pdfError <= MaximumUnmatchedFraction, $"{name} PDF changes text coverage: {pdfError:P3}." );
        Proof.Require( svgError <= MaximumUnmatchedFraction, $"{name} SVG changes text coverage: {svgError:P3}." );

        return new( ) { ["name"] = name, ["text"] = value, ["pdfUnmatched"] = pdfError, ["svgUnmatched"] = svgError };
    }

    private static void ValidateDirection( byte[] font, string value, TextStyle style )
    {
        // FreeType can dlopen the system shaper for variable fonts. Load the bundled shaper first.
        using var buffer = new HarfBuzzSharp.Buffer( );
        buffer.AddUtf16( value );

        using var engine = new SkiaTextLayoutEngine( font );
        var line = engine.Layout( value, style, null ).Lines[0];
        Proof.Require( line.Carets[0].X > line.Carets[1].X, "The exported paragraph must actually run right to left." );
    }

    private static async Task Rasterize( string executable, string[] arguments, CancellationToken cancellation )
    {
        var result = await ToolProcess.Run( executable, arguments, timeout: TimeSpan.FromSeconds( 30 ), cancellation: cancellation )
            .ConfigureAwait( false );
        Proof.Require( result.ExitCode == 0, executable + ": " + result.Error );
    }

    private static double CompareMasks( SKBitmap expected, SKBitmap actual )
    {
        Proof.Require( expected.Width == actual.Width && expected.Height == actual.Height, "Export raster sizes differ." );
        var (missing, first) = Missing( expected, actual );
        var (extra, second) = Missing( actual, expected );
        Proof.Require( first > 0 && second > 0, "An export contains no text pixels." );

        return ( double ) (missing + extra) / (first + second);
    }

    private static (int Missing, int Ink) Missing( SKBitmap source, SKBitmap target )
    {
        var ink = 0;
        var missing = 0;
        for ( var y = 0; y < source.Height; y++ )
        {
            for ( var x = 0; x < source.Width; x++ )
            {
                if ( source.GetPixel( x, y ).Red >= InkThreshold )
                {
                    continue;
                }

                ink++;
                if ( !HasNearbyInk( target, x, y ) )
                {
                    missing++;
                }
            }
        }

        return (missing, ink);
    }

    private static bool HasNearbyInk( SKBitmap image, int x, int y )
    {
        for ( var row = Math.Max( 0, y - RasterTolerance ); row <= Math.Min( image.Height - 1, y + RasterTolerance ); row++ )
        {
            for ( var column = Math.Max( 0, x - RasterTolerance ); column <= Math.Min( image.Width - 1, x + RasterTolerance ); column++ )
            {
                if ( image.GetPixel( column, row ).Red < InkThreshold )
                {
                    return true;
                }
            }
        }

        return false;
    }
}
