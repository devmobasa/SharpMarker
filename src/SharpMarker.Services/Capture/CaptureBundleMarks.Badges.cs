using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Rendering;
using SkiaSharp;

namespace SharpMarker.Services.Capture;

internal static partial class CaptureBundleMarks
{
    internal static byte[] NumberedImage( byte[] png, CaptureBundleMark[] marks, float scale, CancellationToken stop )
    {
        if ( marks.Length == 0 || marks[0].Number is null )
        {
            return png;
        }

        using var bitmap = SKBitmap.Decode( png );
        using var canvas = new SKCanvas( bitmap );
        var sources = marks
            .TakeWhile( static mark => mark.Number.HasValue )
            .Select( BadgeSource );
        var layout = CaptureBadgeLayout.Place( sources, new( bitmap.Width, bitmap.Height ), scale, stop );
        var badges = MarkBadges.Prepare( layout );

        MarkBadges.Paint( canvas, badges, stop );

        using var encoded = bitmap.Encode( SKEncodedImageFormat.Png, 100 );

        return encoded.ToArray( );
    }

    private static CaptureBadgeSource BadgeSource( CaptureBundleMark mark )
    {
        Rgba.TryParseHex( mark.Color, out var fill );
        var bounds = new Rect2( mark.Pixels.Left, mark.Pixels.Top, mark.Pixels.Right, mark.Pixels.Bottom );

        return new( mark.Number.GetValueOrDefault( ), bounds, mark.Anchor, fill );
    }
}
