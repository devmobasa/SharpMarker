using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

/// <summary>The timer tells its phases by colour and by shape, and its chip stays out of an export of the page.</summary>
public sealed class PresenterTimerPaintingTests
{
    private const int Width = 800;

    private const int Height = 600;

    /// <summary>In from the chip's end, past its rim and clear of its label.</summary>
    private const int PlateInset = 5;

    /// <summary>Whether the chip's rim and its middle differ from the plate of a counting timer, which says the phase without its colour.</summary>
    [Theory]
    [InlineData( 0, false, false )]
    [InlineData( 60 * 14 + 30, true, false )]
    [InlineData( 60 * 15 + 30, true, true )]
    public void EachPhaseHasItsOwnShape( int seconds, bool rim, bool filled )
    {
        using var counting = Paint( 0, out var chip );
        using var bitmap = Paint( seconds, out _ );
        var plate = counting.GetPixel( ( int ) chip.Right - PlateInset, ( int ) chip.Center.Y );

        Assert.Equal( rim, bitmap.GetPixel( ( int ) chip.Center.X, ( int ) chip.Top + 1 ) != plate );
        Assert.Equal( filled, bitmap.GetPixel( ( int ) chip.Right - PlateInset, ( int ) chip.Center.Y ) != plate );
    }

    [Fact]
    public void EachPhaseHasItsOwnInk( )
    {
        var counting = Ink( 0 );
        var lastMinute = Ink( 60 * 14 + 30 );
        var over = Ink( 60 * 15 + 30 );

        Assert.NotEqual( counting, lastMinute );
        Assert.NotEqual( lastMinute, over );
        Assert.True( lastMinute.Red > lastMinute.Blue * 2, lastMinute.ToString( ) );
        Assert.True( over.Red > over.Green, over.ToString( ) );
    }

    /// <summary>The most saturated ink inside the chip, after the timer has run for <paramref name="seconds"/>.</summary>
    private static SKColor Ink( int seconds )
    {
        using var bitmap = Paint( seconds, out var chip );

        return Inside( bitmap, chip )
            .MaxBy( pixel => Math.Max( pixel.Red, Math.Max( pixel.Green, pixel.Blue ) ) - Math.Min( pixel.Red, Math.Min( pixel.Green, pixel.Blue ) ) );
    }

    private static SKBitmap Paint( int seconds, out Rect2 chip )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        var time = new ManualTimeProvider( );
        var config = new AppConfig { Ui = new( ) { ReducedMotion = ReducedMotion.On } };
        var app = new InteractionController( config, time, text, new( Width, Height ) );

        app.Execute( CommandNames.TogglePresenterTimer );
        time.Advance( TimeSpan.FromSeconds( seconds ) );

        var nodes = app.Build( );
        chip = nodes.Single( node => node.Payload is TimerVisual ).Bounds;
        var bitmap = new SKBitmap( Width, Height, SKColorType.Rgba8888, SKAlphaType.Premul );
        composer.Render( bitmap, nodes, app.State.Viewport, 1 );
        Screenshot( bitmap, $"timer-{seconds}.png" );

        return bitmap;
    }

    private static IEnumerable<SKColor> Inside( SKBitmap bitmap, Rect2 chip )
    {
        for ( var y = ( int ) chip.Top + 4; y < chip.Bottom - 4; y++ )
        {
            for ( var x = ( int ) chip.Left + 8; x < chip.Right - 8; x++ )
            {
                yield return bitmap.GetPixel( x, y );
            }
        }
    }

    private static void Screenshot( SKBitmap bitmap, string name )
    {
        if ( Environment.GetEnvironmentVariable( "WAYSCRIBER_SCREENSHOT_OUTPUT" ) is not { } folder )
        {
            return;
        }

        Directory.CreateDirectory( folder );
        using var encoded = bitmap.Encode( SKEncodedImageFormat.Png, 100 );
        File.WriteAllBytes( Path.Combine( folder, name ), encoded.ToArray( ) );
    }
}
