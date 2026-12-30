using SkiaSharp;
using Wayscriber.Services.Capture;

namespace Wayscriber.Services.Tests;

public sealed class CaptureBundleMarksTests
{
    private const int ImageWidth = 160;

    private const int ImageHeight = 120;

    private const string LightMark = "#FFD83D";

    private const string DarkMark = "#29165980";

    private static readonly SKColor Yellow = new( 255, 216, 61 );

    private static readonly SKColor Purple = new( 41, 22, 89 );

    [Theory]
    [InlineData( 64, 52 )]
    [InlineData( 0, 52 )]
    [InlineData( 136, 52 )]
    [InlineData( 64, 0 )]
    [InlineData( 64, 100 )]
    [InlineData( 0, 0 )]
    [InlineData( 136, 0 )]
    [InlineData( 0, 100 )]
    [InlineData( 136, 100 )]
    public void AWholeBadgeStaysNextToTheMarkAtEveryEdge( int left, int top )
    {
        var mark = MarkAt( left, top );

        using var image = SKBitmap.Decode( Numbered( mark ) );
        using var reference = SKBitmap.Decode( Numbered( MarkAt( 64, 52 ) ) );
        var badge = YellowPixels( image );
        var referenceBadge = YellowPixels( reference );

        Assert.Equal( referenceBadge, badge );
        Assert.InRange( badge, 250, 400 );

        var bounds = BoundsOf( image, Yellow );
        Assert.InRange( bounds.Height, 22, 26 );
        Assert.InRange( bounds.Width, 22, 26 );
        Assert.InRange( GapBetween( bounds, mark.Pixels ), 0, 4 );
    }

    [Theory]
    [InlineData( LightMark )]
    [InlineData( DarkMark )]
    public void AReadableNumberHasContrastingInkOnAnOpaqueMarkColour( string color )
    {
        var fill = color == LightMark ? Yellow : Purple;
        var ink = color == LightMark ? SKColors.Black : SKColors.White;
        var mark = MarkAt( 64, 52 ) with { Color = color, Number = 8 };

        using var image = SKBitmap.Decode( Numbered( mark ) );
        var badge = BoundsOf( image, fill );
        var centre = SKRectI.Inflate( badge, -5, -5 );

        Assert.True( CountPixels( image, centre, ink ) >= 20 );
        Assert.InRange( CountPixels( image, badge, fill ), 200, 400 );
        Assert.True( CountPixels( image, badge, ink ) > CountPixels( image, centre, ink ) );
    }

    [Fact]
    public void BadgesForOverlappingMarksKeepTheirSizeAndGetSeparateSpace( )
    {
        var first = MarkAt( 64, 52 );
        var second = MarkAt( 66, 54 ) with { Number = 2, Color = DarkMark };

        var numbered = Numbered( first, second );
        using var image = SKBitmap.Decode( numbered );
        var firstBadge = BoundsOf( image, Yellow );
        var secondBadge = BoundsOf( image, Purple );

        Assert.InRange( GapBetween( firstBadge, new( secondBadge.Left, secondBadge.Top, secondBadge.Right, secondBadge.Bottom ) ), 0, 38 );
        Assert.InRange( GapBetween( secondBadge, second.Pixels ), 0, 4 );
        Assert.Equal( firstBadge.Height, secondBadge.Height );
        Assert.Equal( numbered, Numbered( first, second ) );
    }

    private static CaptureBundleMark MarkAt( int left, int top ) =>
        new( 1, "rectangle", default, new( left, top, left + 24, top + 20 ), LightMark, null, null, null, null, null );

    private static byte[] Numbered( params CaptureBundleMark[] marks )
    {
        var desktop = FakeDesktopCapture.Solid( ImageWidth, ImageHeight, 93, 97, 103 );

        // The bundle writer paints on the same BGRA premultiplied crop.
        using var bitmap = ExportPixels.CropBitmap( desktop, new( 0, 0, ImageWidth, ImageHeight ) );
        CaptureBundleMarks.PaintBadges( bitmap, marks, 1, TestContext.Current.CancellationToken );

        using var encoded = bitmap.Encode( SKEncodedImageFormat.Png, 100 );

        return encoded.ToArray( );
    }

    private static int YellowPixels( SKBitmap image ) => CountPixels( image, new( 0, 0, image.Width, image.Height ), Yellow );

    private static int CountPixels( SKBitmap image, SKRectI bounds, SKColor color )
    {
        var count = 0;
        for ( var y = bounds.Top; y < bounds.Bottom; y++ )
        {
            for ( var x = bounds.Left; x < bounds.Right; x++ )
            {
                if ( image.GetPixel( x, y ) == color )
                {
                    count++;
                }
            }
        }

        return count;
    }

    private static SKRectI BoundsOf( SKBitmap image, SKColor color )
    {
        var bounds = new SKRectI( image.Width, image.Height, 0, 0 );
        for ( var y = 0; y < image.Height; y++ )
        {
            for ( var x = 0; x < image.Width; x++ )
            {
                if ( image.GetPixel( x, y ) == color )
                {
                    bounds = new( Math.Min( bounds.Left, x ), Math.Min( bounds.Top, y ), Math.Max( bounds.Right, x + 1 ), Math.Max( bounds.Bottom, y + 1 ) );
                }
            }
        }

        Assert.True( bounds.Width > 0 && bounds.Height > 0 );

        return bounds;
    }

    private static float GapBetween( SKRectI badge, BundleBounds mark )
    {
        var horizontal = Math.Max( mark.Left - badge.Right, badge.Left - mark.Right );
        var vertical = Math.Max( mark.Top - badge.Bottom, badge.Top - mark.Bottom );

        return Math.Max( horizontal, vertical );
    }
}
