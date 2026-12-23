using System.Collections.Immutable;
using SharpMarker.Domain;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

/// <summary>The border of a redaction with antialiasing turned on and off.</summary>
public sealed class RedactionBorderTests
{
    /// <summary>A scale at which a smooth border is not a whole number of pixels wide.</summary>
    private const float BetweenPixels = 1.5f;

    private static readonly Backdrop Board = new( new( 250, 250, 250 ), null );

    // Over the live desktop with nothing frozen, a blur or pixelate waits for pixels and has a dashed border. Nothing else on the page can
    // follow the setting.
    [Theory]
    [InlineData( RedactionMode.Blur, false, true )]
    [InlineData( RedactionMode.Pixelate, false, true )]
    [InlineData( RedactionMode.Blur, true, true )]
    [InlineData( RedactionMode.Pixelate, true, true )]
    [InlineData( RedactionMode.Secure, false, false )]
    [InlineData( RedactionMode.BlackOut, false, false )]
    public void OnlyTheBorderOfAVisualRedactionFollowsTheAntialiasingSetting( RedactionMode mode, bool live, bool follows )
    {
        var frame = ComposerTests.Frame( [RedactionPaintingTests.Shape( mode )], backdrop: live ? Backdrop.Live : Board );

        using var smooth = Painted( frame, BetweenPixels, antialiasing: true );
        using var hard = Painted( frame, BetweenPixels, antialiasing: false );

        Assert.Equal( follows, !smooth.Bytes.SequenceEqual( hard.Bytes ) );
    }

    [Theory]
    [InlineData( RedactionMode.Blur )]
    [InlineData( RedactionMode.Pixelate )]
    public void AHardBorderIsOnePixelWideOnEverySide( RedactionMode mode )
    {
        var border = new SKColor( 90, 95, 105 );
        var frame = ComposerTests.Frame( [RedactionPaintingTests.Shape( mode )], backdrop: Board );

        using var target = Painted( frame, 1, antialiasing: false );

        // The redaction covers the pixels from 60 to 159 in both directions.
        Assert.Equal( border, target.GetPixel( 60, 110 ) );
        Assert.Equal( border, target.GetPixel( 159, 110 ) );
        Assert.Equal( border, target.GetPixel( 110, 60 ) );
        Assert.Equal( border, target.GetPixel( 110, 159 ) );

        Assert.NotEqual( border, target.GetPixel( 61, 110 ) );
        Assert.NotEqual( border, target.GetPixel( 158, 110 ) );
        Assert.NotEqual( border, target.GetPixel( 110, 61 ) );
        Assert.NotEqual( border, target.GetPixel( 110, 158 ) );
    }

    [Theory]
    [InlineData( RedactionMode.Blur )]
    [InlineData( RedactionMode.Pixelate )]
    public void ABorderBelowAnotherRedactionIsSampledSmooth( RedactionMode mode )
    {
        var below = RedactionPaintingTests.Shape( RedactionMode.Blur );
        var above = RedactionPaintingTests.Shape( mode ) with { Placement = new( new( 140, 140 ), 0 ) };
        var frame = ComposerTests.Frame( [below, above], backdrop: Board );

        using var smooth = Painted( frame, BetweenPixels, antialiasing: true );
        using var hard = Painted( frame, BetweenPixels, antialiasing: false );

        // The upper redaction covers the pixels from 210 to 359, and its own border follows the setting.
        var inside = new SKRectI( 215, 215, 355, 355 );
        Assert.Equal( Pixels( smooth, inside ), Pixels( hard, inside ) );
    }

    private static SKBitmap Painted( ImmutableArray<DisplayNode> frame, float scale, bool antialiasing )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text, antialiasing: ( ) => antialiasing );
        var target = new SKBitmap( ( int ) (400 * scale), ( int ) (300 * scale), SKColorType.Bgra8888, SKAlphaType.Premul );
        composer.Render( target, frame, new( new( 400, 300 ) ), scale );

        return target;
    }

    private static SKColor[] Pixels( SKBitmap bitmap, SKRectI area )
    {
        var pixels = new SKColor[area.Width * area.Height];
        for ( var index = 0; index < pixels.Length; index++ )
        {
            pixels[index] = bitmap.GetPixel( area.Left + index % area.Width, area.Top + index / area.Width );
        }

        return pixels;
    }
}
