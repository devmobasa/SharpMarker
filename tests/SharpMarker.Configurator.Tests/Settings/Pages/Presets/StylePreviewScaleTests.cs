using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using SharpMarker.Config;
using SharpMarker.Services.Previews;

namespace SharpMarker.Configurator.Tests;

/// <summary>Checks the displayed frame, because a correctly sized source bitmap alone cannot detect a cropped Image source rectangle.</summary>
public sealed class StylePreviewScaleTests
{
    [AvaloniaTheory]
    [InlineData( 1, 400 )]
    [InlineData( 2, 400 )]
    [InlineData( 1.3, 325 )]
    public async Task TheDisplayedArrowStaysInItsRegionAtEachScale( double scale, int width )
    {
        var config = new AppConfig( );
        using var renderer = new StylePreviewRenderer( );
        using var image = new StylePreviewImage( "sample", ( width, height, scaling ) =>
            renderer.Render( config, StylePreviewBoard.Whiteboard, width, height, scaling, new EnglishStylePreviewText( ) ).Pixels,
            reason => Assert.Null( reason ) )
        { Width = width, Height = 176 };
        var window = new Window { Width = width, Height = 176, Content = image };
        window.Show( );
        try
        {
            image.Show( config.Drawing );
            window.UpdateLayout( );
            await AboutWindowTests.Settle( );
            window.SetRenderScaling( scale );
            image.Show( config.Drawing );
            window.UpdateLayout( );
            await AboutWindowTests.Settle( );
            AvaloniaHeadlessPlatform.ForceRenderTimerTick( 3 );
            using var frame = window.CaptureRenderedFrame( )!;
            var count = ArrowPixels( frame, scale, width );
            Assert.True( count > 100 * scale * scale, $"{count} arrow pixels, {frame.Format}, image {image.Bounds}, source {image.Source?.Size}" );
        }
        finally
        {
            window.Close( );
        }
    }

    [Fact]
    public void TheReportedFractionalSizeMatchesTheComposer( )
    {
        using var renderer = new StylePreviewRenderer( );
        var pixels = renderer.Render( new( ), StylePreviewBoard.Whiteboard, 325, 176, 1.3, new EnglishStylePreviewText( ) ).Pixels;
        Assert.Equal( (422, 229), (pixels.Width, pixels.Height) );
    }

    private static int ArrowPixels( Bitmap frame, double scale, int width )
    {
        var format = frame.Format ?? PixelFormat.Rgba8888;
        var red = format == PixelFormat.Rgba8888 ? 0 : 2;
        var blue = format == PixelFormat.Rgba8888 ? 2 : 0;
        using var copy = new WriteableBitmap( frame.PixelSize, new Vector( 96, 96 ), format, AlphaFormat.Premul );
        using var pixels = copy.Lock( );
        frame.CopyPixels( new PixelRect( frame.PixelSize ), pixels.Address, pixels.RowBytes * pixels.Size.Height, pixels.RowBytes );
        var bytes = new byte[pixels.RowBytes * pixels.Size.Height];
        Marshal.Copy( pixels.Address, bytes, 0, bytes.Length );
        var count = 0;
        var left = width == 400 ? 270 : 215;
        var right = width == 400 ? 375 : 310;
        for ( var y = ( int ) (90 * scale); y < ( int ) (150 * scale); y++ )
        {
            for ( var x = ( int ) (left * scale); x < ( int ) (right * scale); x++ )
            {
                var offset = y * pixels.RowBytes + x * 4;
                if ( bytes[offset + red] == 255 && bytes[offset + 1] == 64 && bytes[offset + blue] == 64 )
                {
                    count++;
                }
            }
        }

        return count;
    }
}
