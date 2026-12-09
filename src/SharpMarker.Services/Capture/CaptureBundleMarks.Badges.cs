using SharpMarker.Domain;
using SharpMarker.Rendering;
using SkiaSharp;

namespace SharpMarker.Services.Capture;

internal static partial class CaptureBundleMarks
{
    internal static byte[] NumberedImage( byte[] png, CaptureBundleMark[] marks, float scale, CancellationToken stop )
    {
        if ( marks.Length == 0 )
        {
            return png;
        }

        using var bitmap = SKBitmap.Decode( png );
        using var canvas = new SKCanvas( bitmap );
        var badges = MarkBadges.Layout( marks.Select( BadgeSource ), new( bitmap.Width, bitmap.Height ), scale, stop );

        MarkBadges.Paint( canvas, badges, stop );

        using var encoded = bitmap.Encode( SKEncodedImageFormat.Png, 100 );

        return encoded.ToArray( );
    }

    private static (int Number, Rect2 Pixels, Rgba Color) BadgeSource( CaptureBundleMark mark )
    {
        Rgba.TryParseHex( mark.Color, out var fill );
        var pixels = new Rect2( mark.Pixels.Left, mark.Pixels.Top, mark.Pixels.Right, mark.Pixels.Bottom );

        return (mark.Number, pixels, fill);
    }
}
