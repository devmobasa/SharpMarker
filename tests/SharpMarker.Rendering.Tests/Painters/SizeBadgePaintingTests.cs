using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

public sealed class SizeBadgePaintingTests
{
    private const int ViewportWidth = 800;

    private const int ViewportHeight = 600;

    private const int LightChannel = 200;

    private const int MinimumTextPixels = 20;

    [Fact]
    public void TheBadgeByADraggedShapePaintsItsSizeInsideItsBounds( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text, decodedAssets: _ => null );
        using var pixels = new SKBitmap( ViewportWidth, ViewportHeight, SKColorType.Bgra8888, SKAlphaType.Premul );
        var s = Scenario
            .Start( new AppConfig { Toolbar = new( ) { Visible = false } } )
            .Command( CommandNames.EnterRectangleMode )
            .Press( 100, 100 )
            .Move( 340, 260 );

        var frame = s
            .App.Build( )
            .Where( node => node.Payload is SizeBadgeVisual )
            .ToImmutableArray( );

        var node = Assert.Single( frame );
        Assert.Equal( "240 × 160", Assert.IsType<SizeBadgeVisual>( node.Payload )
            .Text );

        composer.Render( pixels, frame, s.App.State.Viewport, 1, forceFull: true );

        Assert.True( LightPixels( pixels, node.Bounds ) > MinimumTextPixels, "The size text is not painted inside the badge." );
        Assert.Equal( 0, LightPixels( pixels, new( 0, 0, node.Bounds.Left - 1, ViewportHeight ) ) );
    }

    private static int LightPixels( SKBitmap pixels, Rect2 area )
    {
        var count = 0;
        for ( var y = ( int ) area.Top; y < ( int ) area.Bottom; y++ )
        {
            for ( var x = ( int ) area.Left; x < ( int ) area.Right; x++ )
            {
                var pixel = pixels.GetPixel( x, y );
                if ( pixel is { Red: > LightChannel, Green: > LightChannel, Blue: > LightChannel } )
                {
                    count++;
                }
            }
        }

        return count;
    }
}
