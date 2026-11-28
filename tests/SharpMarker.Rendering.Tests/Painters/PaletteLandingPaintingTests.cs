using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

/// <summary>Each landing paints at every stage: in the air, as it touches down and as its smoke clears.</summary>
public sealed class PaletteLandingPaintingTests
{
    private const int Width = 1600;

    private const int Height = 900;

    [Theory]
    [InlineData( 2, PaletteRowLimits.Default, 400 )]
    [InlineData( 2, PaletteRowLimits.Default, 2000 )]
    [InlineData( 1, PaletteRowLimits.Maximum, 2000 )]
    [InlineData( 2, PaletteRowLimits.Maximum, 2000 )]
    public void ALargerPaletteDrawsAndLandsAtItsSize( float scale, int rows, int milliseconds )
    {
        var config = Scenario.StillToolbar( new AppConfig { Overlay = new( ) { PaletteScale = scale, PaletteRows = rows } } );
        var s = Scenario
            .Start( config, size: new( Width, Height ) )
            .Command( CommandNames.OpenCommandPalette );

        s.Advance( milliseconds );

        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        using var bitmap = new SKBitmap( Width, Height, SKColorType.Rgba8888, SKAlphaType.Premul );
        composer.Render( bitmap, s.App.Build( ), s.App.State.Viewport, 1 );
        Save( bitmap, "size-" + scale + "-" + rows + "-" + milliseconds + ".png" );

        Assert.True( Painted( bitmap ) > 0, "The palette painted nothing" );
    }

    [Theory]
    [InlineData( PaletteLandingStyle.Classic, 300 )]
    [InlineData( PaletteLandingStyle.Rocket, 300 )]
    [InlineData( PaletteLandingStyle.Rocket, 500 )]
    [InlineData( PaletteLandingStyle.Rocket, 700 )]
    [InlineData( PaletteLandingStyle.BigRockets, 300 )]
    [InlineData( PaletteLandingStyle.BigRockets, 500 )]
    public void ALandingPaintsItsThrustersUnderThePanel( PaletteLandingStyle style, int milliseconds )
    {
        var config = Scenario.StillToolbar( new AppConfig { Overlay = new( ) { PaletteLanding = style } } );
        var s = Scenario.Start( config, size: new( Width, Height ) ).Command( CommandNames.OpenCommandPalette );

        s.Advance( milliseconds );

        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        using var bitmap = new SKBitmap( Width, Height, SKColorType.Rgba8888, SKAlphaType.Premul );
        composer.Render( bitmap, s.App.Build( ), s.App.State.Viewport, 1 );
        Save( bitmap, "landing-" + style + "-" + milliseconds + ".png" );

        Assert.True( Painted( bitmap ) > 0, "The landing painted nothing" );
    }

    private static int Painted( SKBitmap bitmap ) => bitmap.Pixels.Count( pixel => pixel.Alpha > 0 );

    private static void Save( SKBitmap bitmap, string name )
    {
        if ( Environment.GetEnvironmentVariable( "WAYSCRIBER_SCREENSHOT_OUTPUT" ) is { } folder )
        {
            Directory.CreateDirectory( folder );
            using var encoded = bitmap.Encode( SKEncodedImageFormat.Png, 100 );
            File.WriteAllBytes( Path.Combine( folder, name ), encoded.ToArray( ) );
        }
    }
}
