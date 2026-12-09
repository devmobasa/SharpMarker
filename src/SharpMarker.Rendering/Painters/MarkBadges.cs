using System.Globalization;
using SharpMarker.Domain;
using SkiaSharp;

namespace SharpMarker.Rendering;

public readonly record struct MarkBadge( Rect2 Bounds, string Label, SKRect Glyph, Rgba Fill, SKColor Ink );

/// <summary>Places and draws the number plates for both the screen question and its saved image.</summary>
public static class MarkBadges
{
    private const float BadgeDiameterAtOneX = 28;

    private const float MinimumBadgeDiameterPixels = 18;

    private const float MaximumBadgeDiameterPixels = 64;

    private const float CompactBadgeDiameterPixels = 10;

    private const float NumberFontSizeFraction = 0.7f;

    private const float NumberPaddingFraction = 0.6f;

    private const float OutlineThicknessFraction = 0.07f;

    private const float MinimumOutlinePixels = 1;

    private const float BadgeGapPixels = 1;

    private static readonly Rgba BlackInk = new( 0, 0, 0 );

    private static readonly Rgba WhiteInk = new( 255, 255, 255 );

    public static List<MarkBadge> Layout( IEnumerable<(int Number, Rect2 Pixels, Rgba Color)> marks, Size2 image, float scale,
        CancellationToken stop = default )
    {
        using var font = new SKFont( SKTypeface.Default ) { Embolden = true };
        var badges = new List<MarkBadge>( );
        var diameter = Math.Clamp( MathF.Round( BadgeDiameterAtOneX * scale ), MinimumBadgeDiameterPixels, MaximumBadgeDiameterPixels );

        foreach ( var (number, pixels, color) in marks )
        {
            stop.ThrowIfCancellationRequested( );

            var label = number.ToString( CultureInfo.InvariantCulture );
            var badge = Place( pixels, color, diameter, image, badges, label, font ) ??
                        Place( pixels, color, CompactBadgeDiameterPixels, image, badges, label, font );
            if ( badge is { } placed )
            {
                badges.Add( placed );
            }
        }

        return badges;
    }

    private static MarkBadge? Place( Rect2 mark, Rgba fill, float diameter, Size2 image, List<MarkBadge> badges, string label, SKFont font )
    {
        font.Size = diameter * NumberFontSizeFraction;
        font.MeasureText( label, out var glyph );
        var width = MathF.Max( diameter, MathF.Ceiling( glyph.Width + diameter * NumberPaddingFraction ) );
        if ( PlaceBadge( mark, new( width, diameter ), image, badges ) is not { } bounds )
        {
            return null;
        }

        var ink = ChromeAccent.Contrast( fill, BlackInk ) >= ChromeAccent.Contrast( fill, WhiteInk ) ? SKColors.Black : SKColors.White;

        return new( bounds, label, glyph, fill, ink );
    }

    public static void Paint( SKCanvas canvas, List<MarkBadge> badges, CancellationToken stop = default )
    {
        using var font = new SKFont( SKTypeface.Default ) { Embolden = true };
        using var paint = new SKPaint { IsAntialias = true };
        foreach ( var badge in badges )
        {
            stop.ThrowIfCancellationRequested( );
            DrawBadge( canvas, font, paint, badge );
        }
    }

    private static void DrawBadge( SKCanvas canvas, SKFont font, SKPaint paint, MarkBadge badge )
    {
        var (bounds, label, glyph, fill, ink) = badge;
        var outline = MathF.Max( MinimumOutlinePixels, bounds.Height * OutlineThicknessFraction );
        font.Size = bounds.Height * NumberFontSizeFraction;

        paint.Color = ink;
        DrawPill( canvas, bounds, paint );

        // Keep the plate opaque even when the stroke was translucent.
        paint.Color = new SKColor( fill.R, fill.G, fill.B );
        DrawPill( canvas, bounds.Inflate( -outline ), paint );

        paint.Color = ink;
        canvas.DrawText( label, bounds.Center.X - glyph.MidX, bounds.Center.Y - glyph.MidY, SKTextAlign.Left, font, paint );
    }

    private static void DrawPill( SKCanvas canvas, Rect2 bounds, SKPaint paint )
    {
        var radius = bounds.Height / 2;
        canvas.DrawRoundRect( new SKRect( bounds.Left, bounds.Top, bounds.Right, bounds.Bottom ), radius, radius, paint );
    }

    private static Rect2? PlaceBadge( Rect2 mark, Size2 badge, Size2 image, List<MarkBadge> occupied )
    {
        var maxLeft = image.Width - badge.Width;
        var maxTop = image.Height - badge.Height;
        if ( maxLeft < 0 || maxTop < 0 )
        {
            return null;
        }

        // Follow the top and left edges before trying the far sides of a clipped mark.
        var x = mark.Left - badge.Width / 2;
        var y = mark.Top - badge.Height / 2;
        var nextX = MathF.Min( mark.Right - badge.Width / 2, Math.Clamp( x, 0, maxLeft ) + badge.Width + BadgeGapPixels );
        var nextY = MathF.Min( mark.Bottom - badge.Height / 2, Math.Clamp( y, 0, maxTop ) + badge.Height + BadgeGapPixels );
        ReadOnlySpan<(float Left, float Top)> positions =
        [
            (x, mark.Top - badge.Height),
            (nextX, mark.Top - badge.Height),
            (mark.Left - badge.Width, y),
            (mark.Left - badge.Width, nextY),
            (mark.Right, y),
            (mark.Right, nextY),
            (x, mark.Bottom),
            (nextX, mark.Bottom)
        ];

        foreach ( var (left, top) in positions )
        {
            var candidate = BadgeAt( Math.Clamp( left, 0, maxLeft ), Math.Clamp( top, 0, maxTop ), badge );
            if ( !Overlaps( candidate, mark ) && !OverlapsAny( candidate, occupied ) )
            {
                return candidate;
            }
        }

        return FindSpaceInImage( mark, badge, maxLeft, maxTop, occupied );
    }

    private static Rect2? FindSpaceInImage( Rect2 mark, Size2 badge, float maxLeft, float maxTop, List<MarkBadge> occupied )
    {
        Rect2? overMark = null;
        for ( var top = 0f; top < maxTop + badge.Height; top += badge.Height )
        {
            for ( var left = 0f; left < maxLeft + badge.Width; left += badge.Width )
            {
                var candidate = BadgeAt( MathF.Min( left, maxLeft ), MathF.Min( top, maxTop ), badge );
                if ( OverlapsAny( candidate, occupied ) )
                {
                    continue;
                }

                if ( !Overlaps( candidate, mark ) )
                {
                    return candidate;
                }

                overMark ??= candidate;
            }
        }

        return overMark;
    }

    private static Rect2 BadgeAt( float left, float top, Size2 size ) => new( left, top, left + size.Width, top + size.Height );

    private static bool OverlapsAny( Rect2 candidate, List<MarkBadge> occupied )
    {
        foreach ( var badge in occupied )
        {
            if ( Overlaps( candidate, badge.Bounds ) )
            {
                return true;
            }
        }

        return false;
    }

    private static bool Overlaps( Rect2 first, Rect2 second ) => first.Intersect( second ) is { IsEmpty: false };
}
