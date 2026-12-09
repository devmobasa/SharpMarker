using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;

namespace SharpMarker.Interaction.Canvas;

public readonly record struct CaptureBadge( int Number, Rect2 Bounds, Rgba Color );

public readonly record struct CaptureBadgeSource( int Number, Rect2 Pixels, CaptureBadgeAnchor? Anchor, Rgba Color );

/// <summary>Places the same badge bounds in the live question and in the saved raster.</summary>
public static class CaptureBadgeLayout
{
    private const float BadgeDiameterAtOneX = 28;

    private const float MinimumBadgeDiameterPixels = 18;

    private const float MaximumBadgeDiameterPixels = 64;

    private const float CompactBadgeDiameterPixels = 10;

    private const int FirstTwoDigitNumber = 10;

    private const float DigitWidthFraction = 0.5f;

    private const float NumberPaddingFraction = 0.6f;

    private const float BadgeGapPixels = 1;

    public static List<CaptureBadge> Place( IEnumerable<CaptureBadgeSource> marks, Size2 image, float scale,
        CancellationToken stop = default )
    {
        var badges = new List<CaptureBadge>( );
        var diameter = Math.Clamp( MathF.Round( BadgeDiameterAtOneX * scale ), MinimumBadgeDiameterPixels, MaximumBadgeDiameterPixels );

        foreach ( var (number, pixels, anchor, color) in marks )
        {
            stop.ThrowIfCancellationRequested( );

            var full = BadgeSize( number, diameter );
            var compact = BadgeSize( number, CompactBadgeDiameterPixels );
            var bounds = FindPlacement( pixels, anchor, full, compact, image, badges );
            if ( bounds is { } placed )
            {
                badges.Add( new( number, placed, color ) );
            }
        }

        return badges;
    }

    private static Rect2? FindPlacement( Rect2 pixels, CaptureBadgeAnchor? anchor, Size2 full, Size2 compact, Size2 image, List<CaptureBadge> badges )
    {
        if ( anchor is { } path )
        {
            var near = PlaceNearPath( path, full, image, full.Height, badges ) ?? PlaceNearPath( path, compact, image, full.Height, badges );
            if ( near is not null )
            {
                return near;
            }
        }

        return PlaceBadge( pixels, full, image, badges ) ?? PlaceBadge( pixels, compact, image, badges );
    }

    private static Size2 BadgeSize( int number, float diameter )
    {
        if ( number < FirstTwoDigitNumber )
        {
            return new( diameter, diameter );
        }

        var digits = ( int ) Math.Log10( number ) + 1;
        var width = MathF.Ceiling( diameter * (digits * DigitWidthFraction + NumberPaddingFraction) );

        return new( width, diameter );
    }

    private static Rect2? PlaceBadge( Rect2 mark, Size2 badge, Size2 image, List<CaptureBadge> occupied )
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

    private static Rect2? PlaceNearPath( CaptureBadgeAnchor anchor, Size2 badge, Size2 image, float maximumGap, List<CaptureBadge> occupied )
    {
        var maxLeft = image.Width - badge.Width;
        var maxTop = image.Height - badge.Height;
        if ( maxLeft < 0 || maxTop < 0 )
        {
            return null;
        }

        var (point, clearance) = (anchor.Point, anchor.Clearance);
        var x = point.X - badge.Width / 2;
        var y = point.Y - badge.Height / 2;
        var left = point.X - clearance - badge.Width;
        var right = point.X + clearance;
        var top = point.Y - clearance - badge.Height;
        var bottom = point.Y + clearance;
        var dx = badge.Width + BadgeGapPixels;
        var dy = badge.Height + BadgeGapPixels;

        // Step farther along each side at corners where clamping puts the first candidates back on the stroke.
        ReadOnlySpan<(float Left, float Top)> positions =
        [
            (x, top), (left, y), (right, y), (x, bottom),
            (x + dx, top), (x - dx, top), (left, y + dy), (left, y - dy),
            (right, y + dy), (right, y - dy), (x + dx, bottom), (x - dx, bottom),
            (x + 2 * dx, top), (x - 2 * dx, top), (left, y + 2 * dy), (left, y - 2 * dy),
            (right, y + 2 * dy), (right, y - 2 * dy), (x + 2 * dx, bottom), (x - 2 * dx, bottom)
        ];

        foreach ( var (px, py) in positions )
        {
            var candidate = BadgeAt( Math.Clamp( px, 0, maxLeft ), Math.Clamp( py, 0, maxTop ), badge );
            if ( IsNearAnchor( candidate, point, maximumGap ) && !anchor.Intersects( candidate ) && !OverlapsAny( candidate, occupied ) )
            {
                return candidate;
            }
        }

        return null;
    }

    private static bool IsNearAnchor( Rect2 candidate, Point2 point, float maximumGap )
    {
        var x = Math.Clamp( point.X, candidate.Left, candidate.Right );
        var y = Math.Clamp( point.Y, candidate.Top, candidate.Bottom );

        return (new Point2( x, y ) - point).Length <= maximumGap;
    }

    private static Rect2? FindSpaceInImage( Rect2 mark, Size2 badge, float maxLeft, float maxTop, List<CaptureBadge> occupied )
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

    private static bool OverlapsAny( Rect2 candidate, List<CaptureBadge> occupied )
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
