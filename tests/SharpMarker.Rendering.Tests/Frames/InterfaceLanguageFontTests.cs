using SharpMarker.Domain;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

/// <summary>The Phase 0 seam is closed over fixture bytes and language-aware in both shaping paths.</summary>
public sealed class InterfaceLanguageFontTests
{
    [Fact]
    public void ChromePaintingUsesTheMeasuredLanguageAndInvalidatesIdenticalTextOnSwitch( )
    {
        var han = File.ReadAllBytes( Path.Combine( AppContext.BaseDirectory, "Fixtures", "InterfaceLanguages", "NotoSansCJKsc-Catalogue.otf" ) );
        using var engine = new SkiaTextLayoutEngine( han, fallbackFont: han );
        ITextLayoutEngine measurement = engine;
        var style = new TextStyle( "sans-serif", 13 );
        var chinese = measurement.Layout( "骨直令", style, null, "zh-Hans" );
        var document = measurement.Layout( "骨直令", style, null );
        using var composer = new FrameComposer( engine );
        using var target = new SKBitmap( 200, 100 );
        var node = new DisplayNode( new( NodeLayer.Chrome, "language-probe", 0 ), new( 0, 0, 200, 100 ), NodeSpace.Screen,
            new WidgetVisual( WidgetKinds.Label, "骨直令" ) )
        { Language = "zh-Hans" };
        var viewport = new Viewport( new( 200, 100 ) );
        composer.Render( target, [node], viewport );
        var pixels = target.Bytes;
        Assert.Same( chinese, measurement.Layout( "骨直令", style, null, "zh-Hans" ) );
        composer.Render( target, [node with { Language = "ja" }], viewport );
        Assert.NotEqual( pixels, target.Bytes );
        composer.Render( target, [node], viewport );
        Assert.Equal( pixels, target.Bytes );
        Assert.Same( document, measurement.Layout( "骨直令", style, null ) );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void LanguageChangesGlyphFormsWithFallbackAndWithAPrimaryHanFont( bool primaryCoversHan )
    {
        var han = File.ReadAllBytes( Path.Combine( AppContext.BaseDirectory, "Fixtures", "InterfaceLanguages", "NotoSansCJKsc-Catalogue.otf" ) );
        var primary = primaryCoversHan ? han : ComposerTests.Font( );
        using var engine = new SkiaTextLayoutEngine( primary, fallbackFont: han );
        var style = new TextStyle( "sans-serif", 40 );
        ITextLayoutEngine measurement = engine;
        var chinese = measurement.Layout( "骨直令", style, null, "zh-Hans" );
        var pixels = Paint( engine, style, "zh-Hans" );
        var japanese = engine.Layout( "骨直令", style, null, "ja" );
        var otherPixels = Paint( engine, style, "ja" );
        Assert.NotSame( chinese, japanese );
        Assert.Same( chinese, engine.Layout( "骨直令", style, null, "zh-Hans" ) );
        Assert.NotEqual( pixels, otherPixels );
        Assert.Equal( primaryCoversHan ? 0 : 2, engine.FallbackMatches );
        Assert.Equal( 2, engine.Usage.Entries );

        // The ordinary document path has its own key and never inherits the chrome's last language.
        var document = engine.Layout( "骨直令", style, null );
        Assert.NotSame( chinese, document );
        Assert.Same( document, engine.Layout( "骨直令", style, null ) );
    }

    private static byte[] Paint( SkiaTextLayoutEngine engine, TextStyle style, string language )
    {
        using var surface = SKSurface.Create( new SKImageInfo( 160, 80 ) );
        using var paint = new SKPaint { Color = SKColors.Black };
        surface.Canvas.Clear( SKColors.White );
        engine.Draw( surface.Canvas, "骨直令", style, null, new( 4, 4 ), paint, language );
        using var image = surface.Snapshot( );
        using var encoded = image.Encode( SKEncodedImageFormat.Png, 100 );

        return encoded.ToArray( );
    }
}
