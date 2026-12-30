using SkiaSharp;
using Wayscriber.Domain;
using Wayscriber.Domain.Kinds;
using Wayscriber.Interaction.Canvas;
using Wayscriber.Rendering;

namespace Wayscriber.Services.Capture;

internal static partial class CaptureBundleMarks
{
    internal static byte[] NumberedImage( byte[] png, CaptureBundleMark[] marks, float scale, CancellationToken stop )
    {
        if ( !HasNumberedMarks( marks ) )
        {
            return png;
        }

        using var bitmap = ExportPixels.Decode( png, immutable: false );
        PaintBadges( bitmap, marks, scale, stop );

        using var encoded = bitmap.Encode( SKEncodedImageFormat.Png, 100 );

        return encoded.ToArray( );
    }

    internal static bool HasNumberedMarks( CaptureBundleMark[] marks ) => marks.Length > 0 && marks[0].Number is not null;

    internal static void PaintBadges( SKBitmap bitmap, CaptureBundleMark[] marks, float scale, CancellationToken stop )
    {
        if ( !HasNumberedMarks( marks ) )
        {
            return;
        }

        if ( bitmap.IsImmutable )
        {
            throw new InvalidOperationException( "Cannot paint badges onto an immutable bitmap" );
        }

        using var canvas = new SKCanvas( bitmap );
        var sources = marks
            .TakeWhile( static mark => mark.Number.HasValue )
            .Select( BadgeSource );
        var layout = CaptureBadgeLayout.Place( sources, new( bitmap.Width, bitmap.Height ), scale, stop );
        var badges = MarkBadges.Prepare( layout );

        MarkBadges.Paint( canvas, badges, stop );
    }

    private static CaptureBadgeSource BadgeSource( CaptureBundleMark mark )
    {
        Rgba.TryParseHex( mark.Color, out var fill );
        var bounds = new Rect2( mark.Pixels.Left, mark.Pixels.Top, mark.Pixels.Right, mark.Pixels.Bottom );

        return new( mark.Number.GetValueOrDefault( ), bounds, mark.Anchor, fill );
    }
}
