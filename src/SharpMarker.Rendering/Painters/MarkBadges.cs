using System.Globalization;
using SharpMarker.Domain;
using SharpMarker.Interaction.Canvas;
using SkiaSharp;

namespace SharpMarker.Rendering;

public readonly record struct MarkBadge( Rect2 Bounds, string Label, SKRect Glyph, Rgba Fill, SKColor Ink );

/// <summary>Places and draws the number plates for both the screen question and its saved image.</summary>
public static class MarkBadges
{
    private const float NumberFontSizeFraction = 0.7f;

    private const float OutlineThicknessFraction = 0.07f;

    private const float MinimumOutlinePixels = 1;

    private static readonly Rgba BlackInk = new( 0, 0, 0 );

    private static readonly Rgba WhiteInk = new( 255, 255, 255 );

    public static List<MarkBadge> Prepare( List<CaptureBadge> layout )
    {
        using var font = new SKFont( SKTypeface.Default ) { Embolden = true };
        var badges = new List<MarkBadge>( layout.Count );

        foreach ( var (number, bounds, fill) in layout )
        {
            var label = number.ToString( CultureInfo.InvariantCulture );
            var ink = ChromeAccent.Contrast( fill, BlackInk ) >= ChromeAccent.Contrast( fill, WhiteInk ) ? SKColors.Black : SKColors.White;
            font.Size = bounds.Height * NumberFontSizeFraction;
            font.MeasureText( label, out var glyph );

            badges.Add( new( bounds, label, glyph, fill, ink ) );
        }

        return badges;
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

    internal static void DrawBadge( SKCanvas canvas, SKFont font, SKPaint paint, MarkBadge badge )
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
}
