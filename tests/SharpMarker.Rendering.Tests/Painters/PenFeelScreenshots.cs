using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

/// <summary>
/// Wayscriber's Pen feel popover under its chip: bars lit up to each level and the smoothing preview. With
/// WAYSCRIBER_SCREENSHOT_OUTPUT set it also writes the frame.
/// </summary>
public sealed class PenFeelScreenshots
{
    private static readonly SKColor Accent = new( 32, 114, 213 );

    [Theory]
    [InlineData( CommandNames.ToggleShapePen, 2 )]
    [InlineData( CommandNames.EnterPenMode, 1 )]
    public void ThePopoverLightsEachSettingsBarsUpToItsLevelAndPreviewsTheSmoothing( string tool, int settings )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        var s = Scenario
            .Start( size: new( 960, 480 ) )
            .Command( tool );

        var chip = s
            .App.Build( )
            .Single( node => node.Key.Owner == "toolbar:pen-feel" ).Bounds;

        s
            .Press( chip.Center.X, chip.Center.Y )
            .Release( );

        var feel = Assert.IsType<PenFeelVisual>( s
            .App.Build( )
            .Single( node => node.Key.Owner == "pen-feel" )
            .Payload );

        Assert.Equal( settings, feel.Meters.Length );

        using var frame = Render( composer, s, "pen-feel-" + settings + ".png" );
        for ( var section = 0; section < settings; section++ )
        {
            var meter = feel.Meters[section];
            var stop = PenFeelLayout.Stop( feel.Panel, section );
            Assert.Equal( Accent, frame.GetPixel( ( int ) stop.Left + 6, ( int ) stop.Center.Y ) );
            for ( var bar = 0; bar < meter.Bars; bar++ )
            {
                var center = PenFeelLayout.Bar( feel.Panel, section, bar, meter.Bars ).Center;

                Assert.Equal( bar < meter.Lit, frame.GetPixel( ( int ) center.X, ( int ) center.Y ) == Accent );
            }
        }

        var well = PenFeelLayout.Preview( feel.Panel );
        Assert.True( Count( frame, well, pixel => pixel == Accent ) > 100, "The smoothed preview line is drawn in accent" );
    }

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

    private static SKBitmap Render( FrameComposer composer, Scenario s, string name )
    {
        var target = new SKBitmap( 960, 480, SKColorType.Bgra8888, SKAlphaType.Premul );
        composer.Render( target, s.App.Build( ), s.App.State.Viewport, 1 );
        if ( Environment.GetEnvironmentVariable( "WAYSCRIBER_SCREENSHOT_OUTPUT" ) is { } folder )
        {
            Directory.CreateDirectory( folder );
            using var encoded = target.Encode( SKEncodedImageFormat.Png, 100 );
            File.WriteAllBytes( Path.Combine( folder, name ), encoded.ToArray( ) );
        }

        return target;
    }
}
