using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

/// <summary>
/// Clicking a toolbar slider's value chip opens Wayscriber's typing box under it: the slider stays visible, the current digits show
/// selected so the first key replaces them, and typed digits replace them. With WAYSCRIBER_SCREENSHOT_OUTPUT set it also writes both
/// frames.
/// </summary>
public sealed class SliderValueFieldScreenshots
{
    private static readonly SKColor Panel = new( 24, 25, 28 );

    [Fact]
    public void ATypedValueShowsInATypingBoxUnderTheChipBesideTheVisibleSlider( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        var s = Scenario
            .Start( size: new( 960, 400 ) )
            .Command( CommandNames.EnterTextMode );

        var slider = s
            .App.Build( )
            .Single( node => node.Key.Owner == "toolbar:opacity" ).Bounds;

        var chip = Slider.CompactEntry( slider );
        s
            .Press( chip.Center.X, chip.Center.Y )
            .Release( );

        var box = s
            .App.Build( )
            .Single( node => node.Key.Owner == "toolbar:entry" ).Bounds;

        Assert.True( box.Top >= chip.Bottom, "The typing box opens under the chip" );
        var field = new Rect2( box.Left + 16, box.Top + 40, box.Right - 16, box.Top + 62 );

        using var current = Render( composer, s, "slider-value-current.png" );
        var track = Slider.CompactTrack( slider );
        Assert.NotEqual( Panel, current.GetPixel( ( int ) track.Left + 4, ( int ) track.Top ) );
        Assert.True( Selected( current, field ) > 0, "The current digits show selected before anything is typed" );

        s.Text( "75" );
        using var typed = Render( composer, s, "slider-value-typed.png" );
        Assert.Equal( 0, Selected( typed, field ) );
        Assert.True( White( typed, field ) > 0, "Typed digits are drawn in white" );
    }

    private static SKBitmap Render( FrameComposer composer, Scenario s, string name )
    {
        var target = new SKBitmap( 960, 400, SKColorType.Bgra8888, SKAlphaType.Premul );
        composer.Render( target, s.App.Build( ), s.App.State.Viewport, 1 );
        if ( Environment.GetEnvironmentVariable( "WAYSCRIBER_SCREENSHOT_OUTPUT" ) is { } folder )
        {
            Directory.CreateDirectory( folder );
            using var encoded = target.Encode( SKEncodedImageFormat.Png, 100 );
            File.WriteAllBytes( Path.Combine( folder, name ), encoded.ToArray( ) );
        }

        return target;
    }

    private static int White( SKBitmap image, Rect2 box ) => Count( image, box, pixel => pixel is { Red: > 230, Green: > 230, Blue: > 230 } );

    /// <summary>The selection's accent tint behind the digits: clearly blue, darker than the focus ring.</summary>
    private static int Selected( SKBitmap image, Rect2 box ) => Count( image, box, pixel => pixel.Blue > pixel.Red + 50 && pixel.Blue is > 90 and < 160 );

    private static int Count( SKBitmap image, Rect2 box, Func<SKColor, bool> match )
    {
        var count = 0;
        for ( var y = ( int ) box.Top; y < ( int ) box.Bottom; y++ )
        {
            for ( var x = ( int ) box.Left; x < ( int ) box.Right; x++ )
            {
                count += match( image.GetPixel( x, y ) ) ? 1 : 0;
            }
        }

        return count;
    }
}
