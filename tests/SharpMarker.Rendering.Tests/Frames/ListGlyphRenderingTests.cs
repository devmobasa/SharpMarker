using System.Text;
using System.Xml.Linq;
using SharpMarker.Domain;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

public sealed class ListGlyphRenderingTests
{
    public enum FontSource
    {
        Default, Owner, MissingBoxes
    }

    private const string OwnerFamily = "FiraCode Nerd Font Mono";

    private const byte InkThreshold = 200;

    private const double MaximumMaskDifference = 0.1;

    [Theory]
    [InlineData( "•", FontSource.Default )]
    [InlineData( "☐", FontSource.Default )]
    [InlineData( "☑", FontSource.Default )]
    [InlineData( "•", FontSource.MissingBoxes )]
    [InlineData( "☐", FontSource.MissingBoxes )]
    [InlineData( "☑", FontSource.MissingBoxes )]
    [InlineData( "•", FontSource.Owner )]
    [InlineData( "☐", FontSource.Owner )]
    [InlineData( "☑", FontSource.Owner )]
    public void CanvasDrawsTheCoveredGlyphWithTheOwnersFontAndWithDefaultFontFallback( string glyph, FontSource source )
    {
        var bytes = PrimaryFont( source );
        using var data = bytes is null ? null : SKData.CreateCopy( bytes.Value.Span );
        using var primary = data is null ? SKTypeface.FromFamilyName( "Sans" ) : SKTypeface.FromData( data );
        Assert.NotNull( primary );
        using var primaryFont = new SKFont( primary, 40 );
        var covered = primaryFont.GetGlyph( glyph[0] ) != 0;
        if ( source == FontSource.Owner )
        {
            Assert.Equal( OwnerFamily, primary.FamilyName );
        }
        else if ( source == FontSource.MissingBoxes && glyph != "•" )
        {
            Assert.False( covered );
        }

        using var fallback = SKFontManager.Default.MatchCharacter( "Sans", glyph[0] );
        var face = covered ? primary : fallback;
        Assert.NotNull( face );
        using var font = new SKFont( face, 40 )
        {
            Hinting = SKFontHinting.None,
            Edging = SKFontEdging.Antialias,
            Subpixel = true,
            LinearMetrics = true
        };
        Assert.NotEqual( 0, font.GetGlyph( glyph[0] ) );
        using var engine = new SkiaTextLayoutEngine( bytes );
        var style = new TextStyle( "Sans", 40, Halo: false );
        var baseline = engine.Layout( glyph, style, null ).Lines[0].Baseline;
        using var expected = new SKBitmap( 100, 100 );
        using var actual = new SKBitmap( 100, 100 );
        using var paint = new SKPaint { Color = SKColors.Black, IsAntialias = true };
        using ( var canvas = new SKCanvas( expected ) )
        {
            canvas.Clear( SKColors.White );
            canvas.DrawText( glyph, 10, 10 + baseline, SKTextAlign.Left, font, paint );
        }

        using ( var canvas = new SKCanvas( actual ) )
        {
            canvas.Clear( SKColors.White );
            engine.Draw( canvas, glyph, style, null, new( 10, 10 ), paint );
        }

        Assert.Equal( expected.Bytes, actual.Bytes );
        Assert.Contains( actual.Pixels, pixel => pixel.Red < InkThreshold );
        Assert.Equal( covered ? 0 : 1, engine.FallbackMatches );
    }

    [Theory]
    [InlineData( FontSource.Default )]
    [InlineData( FontSource.MissingBoxes )]
    [InlineData( FontSource.Owner )]
    [Trait( "Category", "MacKnownFailure" )]
    public void PngPdfAndSvgExportEachSymbolUsingCoveredGlyphs( FontSource source )
    {
        var primary = PrimaryFont( source );
        var scene = Scene.Create( "Symbols" ) with
        {
            Shapes = [new TextShape
            {
                Id = ShapeId.New( ),
                Placement = new( new( 20, 20 ), 0 ),
                Style = new( new( 20, 20, 20 ), 1, null, 1, LineCap.Round, LineJoin.Round ),
                TextStyle = new( "Sans", 40, Halo: false ),
                Text = "• ☐ ☑"
            }]
        };
        var viewport = new Viewport( new( 240, 120 ) );
        var backdrop = Backdrop.Of( BoardLook.Solid( new( 255, 255, 255 ) ), scene.Background );
        var page = new PdfPage( scene, backdrop, viewport );
        var png = DocumentRaster.Render( scene, backdrop, viewport, 240, 120, _ => null, _ => null, primary, stop: TestContext.Current.CancellationToken );
        using var bitmap = SKBitmap.Decode( png );
        Assert.Contains( bitmap.Pixels, pixel => pixel.Red < InkThreshold );
        var svg = Assert.Single( DocumentSvg.Render( [page], 1, _ => null, _ => null, primary, TestContext.Current.CancellationToken ) );
        var xml = XDocument.Parse( Encoding.UTF8.GetString( svg ) );
        XNamespace ns = "http://www.w3.org/2000/svg";
        Assert.Empty( xml.Descendants( ns + "text" ) );
        var images = xml.Descendants( ns + "image" ).ToArray( );
        if ( images.Length == 0 )
        {
            Assert.NotEmpty( xml.Descendants( ns + "path" ) );
        }
        else
        {
            XNamespace xlink = "http://www.w3.org/1999/xlink";
            var uri = ( string? ) Assert.Single( images ).Attribute( xlink + "href" );
            Assert.NotNull( uri );
            using var embedded = SKBitmap.Decode( Convert.FromBase64String( uri[(uri.IndexOf( ',' ) + 1)..] ) );
            AssertMatchingInk( bitmap, embedded );
        }

        var pdf = DocumentPdf.Render( [page], "Symbols", 1, _ => null, _ => null, DateTimeOffset.UnixEpoch, primary, TestContext.Current.CancellationToken );
        Assert.Contains( "/FontFile", Encoding.Latin1.GetString( pdf ), StringComparison.Ordinal );
        Assert.StartsWith( "%PDF-", Encoding.Latin1.GetString( pdf ) );
    }

    private static void AssertMatchingInk( SKBitmap expected, SKBitmap actual )
    {
        Assert.Equal( expected.Width, actual.Width );
        Assert.Equal( expected.Height, actual.Height );
        var pairs = expected.Pixels.Zip( actual.Pixels ).ToArray( );
        var ink = pairs.Count( pair => pair.First.Red < InkThreshold || pair.Second.Red < InkThreshold );
        var mismatched = pairs.Count( pair => (pair.First.Red < InkThreshold) != (pair.Second.Red < InkThreshold) );
        Assert.InRange( ( double ) mismatched / ink, 0, MaximumMaskDifference );
    }

    private static ReadOnlyMemory<byte>? PrimaryFont( FontSource source )
    {
        if ( source == FontSource.Owner )
        {
            return File.ReadAllBytes( Path.Combine( AppContext.BaseDirectory, "Fixtures", "ListGlyphs", "FiraCodeNerdFontMono-Regular.ttf" ) );
        }

        if ( source == FontSource.Default )
        {
            return null;
        }

        return File.ReadAllBytes( Path.Combine( AppContext.BaseDirectory, "Fixtures", "ExportBaseline", "LiberationSans-Regular.ttf" ) );
    }
}
