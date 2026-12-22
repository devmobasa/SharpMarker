using SkiaSharp;

namespace SharpMarker.Platform.Wayland;

/// <summary>
/// A pointer image the overlay draws itself, black with a white edge so that it shows on any page. Lines lie on whole pixels, which keeps
/// them sharp at every whole scale.
/// </summary>
internal sealed class CursorPicture
{
    /// <summary>The width and height of every picture, in surface coordinates.</summary>
    internal const int Size = 24;

    private const int Edge = 1;

    internal static CursorPicture Arrow { get; } = new( new( 2, 2 ), DrawArrow );

    internal static CursorPicture Crosshair { get; } = new( new( 11, 11 ),
        canvas => DrawBars( canvas, [new( 11, 2, 12, 21 ), new( 2, 11, 21, 12 )] ) );

    internal static CursorPicture TextBeam { get; } = new( new( 11, 11 ),
        canvas => DrawBars( canvas, [new( 11, 3, 12, 20 ), new( 8, 3, 15, 4 ), new( 8, 19, 15, 20 )] ) );

    private readonly Action<SKCanvas> _draw;

    private CursorPicture( SKPointI hotspot, Action<SKCanvas> draw )
    {
        Hotspot = hotspot;
        _draw = draw;
    }

    /// <summary>The pixel that points, in surface coordinates.</summary>
    internal SKPointI Hotspot { get; }

    /// <summary>Draws the picture over a transparent <paramref name="bitmap"/> of <see cref="Size"/> times <paramref name="scale"/> pixels.</summary>
    internal void Draw( SKBitmap bitmap, int scale )
    {
        using var canvas = new SKCanvas( bitmap );
        canvas.Scale( scale );
        _draw( canvas );
    }

    private static void DrawBars( SKCanvas canvas, SKRect[] bars )
    {
        using var paint = new SKPaint { Color = SKColors.White };
        foreach ( var bar in bars )
        {
            canvas.DrawRect( SKRect.Inflate( bar, Edge, Edge ), paint );
        }

        paint.Color = SKColors.Black;
        foreach ( var bar in bars )
        {
            canvas.DrawRect( bar, paint );
        }
    }

    private static void DrawArrow( SKCanvas canvas )
    {
        using var outline = new SKPathBuilder( );
        outline.AddPoly( [new( 2, 2 ), new( 2, 17 ), new( 5.5f, 13.6f ), new( 8, 19.4f ), new( 10.6f, 18.3f ), new( 8.1f, 12.6f ), new( 13, 12.6f )] );
        using var arrow = outline.Detach( );

        // Half of the stroke lies outside the arrow.
        using var paint = new SKPaint { Color = SKColors.White, IsAntialias = true, IsStroke = true, StrokeWidth = 2 * Edge };
        canvas.DrawPath( arrow, paint );

        paint.IsStroke = false;
        paint.Color = SKColors.Black;
        canvas.DrawPath( arrow, paint );
    }
}
