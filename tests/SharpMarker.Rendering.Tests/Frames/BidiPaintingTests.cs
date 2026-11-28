using HarfBuzzSharp;
using SharpMarker.Domain;
using SharpMarker.TestSupport;
using SkiaSharp;
using SkiaSharp.HarfBuzz;

namespace SharpMarker.Rendering.Tests;

public sealed class BidiPaintingTests
{
    [Theory]
    [InlineData( "אבג", false )]
    [InlineData( "سلام", true )]
    [InlineData( "السَّلَامُ", true )]
    [InlineData( "(אבג)", false )]
    public void PixelsMatchIndependentDirectionalHarfBuzzShaping( string value, bool arabic )
    {
        var bytes = arabic ? BidirectionalFonts.Arabic( ) : BidirectionalFonts.Hebrew( );
        using var engine = new SkiaTextLayoutEngine( bytes );
        using var data = SKData.CreateCopy( bytes );
        using var face = SKTypeface.FromData( data );
        using var font = new SKFont( face, 32 ) { Hinting = SKFontHinting.None, LinearMetrics = true, Subpixel = true, Edging = SKFontEdging.Antialias };
        using var buffer = new HarfBuzzSharp.Buffer( );
        buffer.AddUtf16( value );
        buffer.GuessSegmentProperties( );
        buffer.Direction = Direction.RightToLeft;
        using var shaper = new SKShaper( face );
        var shaped = shaper.Shape( buffer, font );
        Assert.All( shaped.Codepoints, glyph => Assert.NotEqual( 0u, glyph ) );
        if ( value == "سلام" )
        {
            // Contextual forms differ from the font's nominal, isolated glyphs. Some fonts use separate lam/alef glyphs.
            var nominal = font.GetGlyphs( value );
            var contextual = shaped.Codepoints.Select( glyph => ( ushort ) glyph );

            Assert.NotEqual( nominal.Order( ), contextual.Order( ) );
        }

        using var expected = new SKBitmap( 320, 100 );
        using var actual = new SKBitmap( 320, 100 );
        using var referenceCanvas = new SKCanvas( expected );
        using var actualCanvas = new SKCanvas( actual );
        using var paint = new SKPaint { Color = SKColors.Black, IsAntialias = true };
        referenceCanvas.Clear( SKColors.White );
        actualCanvas.Clear( SKColors.White );
        using var builder = new SKTextBlobBuilder( );
        var glyphs = shaped.Codepoints
            .Select( glyph => ( ushort ) glyph )
            .ToArray( );
        builder.AddPositionedRun( glyphs, font, shaped.Points );
        using var blob = builder.Build( );
        var baseline = -font.Metrics.Ascent;
        referenceCanvas.DrawText( blob, 10, 10 + baseline, paint );
        engine.Draw( actualCanvas, value, new( "Fixture", 32 ), null, new( 10, 10 ), paint );

        Assert.Equal( expected.Pixels, actual.Pixels );
    }

    [Fact]
    public void MarkedArabicCaretsFollowGlyphAdvancesRatherThanMarkOffsets( )
    {
        const string value = "السَّلَامُ";
        var bytes = BidirectionalFonts.Arabic( );
        using var engine = new SkiaTextLayoutEngine( bytes );
        using var data = SKData.CreateCopy( bytes );
        using var face = SKTypeface.FromData( data );
        using var font = new SKFont( face, 32 ) { Hinting = SKFontHinting.None, LinearMetrics = true };
        using var buffer = new HarfBuzzSharp.Buffer( );
        buffer.AddUtf16( value );
        buffer.GuessSegmentProperties( );
        buffer.Direction = Direction.RightToLeft;
        using var shaper = new SKShaper( face );
        var shaped = shaper.Shape( buffer, font );
        var positions = buffer.GlyphPositions;
        var scale = shaped.Width / positions.Sum( position => position.XAdvance );
        var line = engine.Layout( value, new( "Fixture", 32 ), null ).Lines[0];
        foreach ( var caret in line.Carets )
        {
            var advance = 0f;
            for ( var index = 0; index < shaped.Clusters.Length; index++ )
            {
                if ( shaped.Clusters[index] < caret.Offset )
                {
                    advance += positions[index].XAdvance * scale;
                }
            }

            Assert.Equal( shaped.Width - advance, caret.X, 3 );
        }
    }

    [Fact]
    public void LatinPrimaryFallsBackToHebrewAndArabicFixtureGlyphs( )
    {
        var primary = File.ReadAllBytes( Path.Combine( AppContext.BaseDirectory, "Fixtures", "ListGlyphs", "FiraCodeNerdFontMono-Regular.ttf" ) );
        foreach ( var (text, fallback) in new[] { ("abc אבג 123", BidirectionalFonts.Hebrew( )), ("abc سلام 123", BidirectionalFonts.Arabic( )) } )
        {
            using var engine = new SkiaTextLayoutEngine( primary, fallbackFont: fallback );
            var line = engine.Layout( text, new( "Fixture", 24 ), null ).Lines[0];

            Assert.True( engine.FallbackMatches > 0 );
            Assert.True( line.Carets.Single( stop => stop.Offset == 5 ).X > line.Carets.Single( stop => stop.Offset == 6 ).X );
        }
    }
}
