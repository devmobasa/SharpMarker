using SharpMarker.Domain;

namespace SharpMarker.Interaction.Capture;

/// <summary>
/// Where the size chip of the region picker and the measure ruler goes. It sits below and right of its point, on the other side near an edge,
/// as it always has; where the pixel loupe would cover it, it moves beside the loupe; and it never covers its point.
/// </summary>
internal static class SizeChipLayout
{
    internal const float Width = 112;

    internal const float Height = 24;

    /// <summary>How far the chip sits from its point on each axis.</summary>
    private const float Gap = 16;

    /// <summary>The space between the loupe and the chip beside it.</summary>
    private const float LoupeGap = 4;

    private const int Places = 11;

    /// <summary>
    /// The first of these places that lies inside the output, off <paramref name="at"/> and clear of the <paramref name="loupe"/>: below and
    /// right of the point, flipped near an edge; below, above, right of or left of the loupe; then each corner around the point. None where
    /// no place is clear, as on an output smaller than the chip.
    /// </summary>
    internal static Rect2? Place( Point2 at, Size2 output, Rect2? loupe )
    {
        if ( output.Width < Width || output.Height < Height )
        {
            return null;
        }

        for ( var index = 0; index < Places; index++ )
        {
            if ( Candidate( index, at, output, loupe ) is { } chip && IsClear( chip, at, output, loupe ) )
            {
                return chip;
            }
        }

        return null;
    }

    private static Rect2? Candidate( int index, Point2 at, Size2 output, Rect2? loupe ) => (index, loupe) switch
    {
        (0, _ ) => Fitted( Flipped( at.X, Width, output.Width ), Flipped( at.Y, Height, output.Height ), output ),
        (1, { } panel ) => Chip( Fit( panel.Left, Width, output.Width ), panel.Bottom + LoupeGap ),
        (2, { } panel ) => Chip( Fit( panel.Left, Width, output.Width ), panel.Top - LoupeGap - Height ),
        (3, { } panel ) => Chip( panel.Right + LoupeGap, Fit( panel.Top, Height, output.Height ) ),
        (4, { } panel ) => Chip( panel.Left - LoupeGap - Width, Fit( panel.Top, Height, output.Height ) ),
        (5, { } panel ) => Chip( panel.Right + LoupeGap, Fit( panel.Bottom - Height, Height, output.Height ) ),
        (6, { } panel ) => Chip( panel.Left - LoupeGap - Width, Fit( panel.Bottom - Height, Height, output.Height ) ),
        (7, _ ) => Fitted( at.X + Gap, at.Y + Gap, output ),
        (8, _ ) => Fitted( at.X - Gap - Width, at.Y + Gap, output ),
        (9, _ ) => Fitted( at.X + Gap, at.Y - Gap - Height, output ),
        (10, _ ) => Fitted( at.X - Gap - Width, at.Y - Gap - Height, output ),
        _ => null
    };

    /// <summary>Past the point by the gap, or before it where the chip would leave the output.</summary>
    private static float Flipped( float point, float size, float extent ) => point + Gap + size <= extent ? point + Gap : point - Gap - size;

    private static float Fit( float start, float size, float extent ) => Math.Clamp( start, 0, extent - size );

    private static Rect2 Fitted( float left, float top, Size2 output ) => Chip( Fit( left, Width, output.Width ), Fit( top, Height, output.Height ) );

    private static Rect2 Chip( float left, float top ) => new( left, top, left + Width, top + Height );

    private static bool IsClear( Rect2 chip, Point2 at, Size2 output, Rect2? loupe ) =>
        IsInside( chip, output ) && !chip.Contains( at ) && !(loupe is { } panel && Overlaps( chip, panel ));

    private static bool IsInside( Rect2 chip, Size2 output ) => chip is { Left: >= 0, Top: >= 0 } && chip.Right <= output.Width && chip.Bottom <= output.Height;

    private static bool Overlaps( Rect2 a, Rect2 b ) => a.Left < b.Right && b.Left < a.Right && a.Top < b.Bottom && b.Top < a.Bottom;
}
