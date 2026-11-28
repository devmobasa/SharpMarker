using SharpMarker.Domain;

namespace SharpMarker.Interaction.Pickers;

/// <summary>A picker beside its target; upward pickers keep their first controls at the bottom, nearest the target.</summary>
public readonly record struct PickerPosition( Rect2 Bounds, bool Upward );

/// <summary>Places both pickers in free space, flipping before shrinking and never clamping over a target or IME window.</summary>
public static class PickerPlacement
{
    private const float Gap = 8;

    public static PickerPosition Place( Rect2 free, Size2 preferred, Rect2? anchor = null, Rect2? candidates = null, Rect2? editedLine = null )
    {
        Span<Rect2> areas = stackalloc Rect2[LocalNames.MaximumAreas];
        var protectedArea = editedLine is { } line ? anchor?.Union( line ) ?? line : anchor;
        var count = Split( free, protectedArea, areas );
        Span<Rect2> clear = stackalloc Rect2[LocalNames.MaximumAreas];
        var total = 0;
        for ( var index = 0; index < count; index++ )
        {
            total += Split( areas[index], candidates, clear[total..] );
        }

        var best = free;
        var score = -1f;
        for ( var index = 0; index < total; index++ )
        {
            var area = clear[index];
            if ( area.Width >= preferred.Width && area.Height >= preferred.Height )
            {
                return Position( area, preferred, anchor );
            }

            var fit = MathF.Min( area.Width, preferred.Width ) * MathF.Min( area.Height, preferred.Height );
            if ( fit > score )
            {
                best = area;
                score = fit;
            }
        }

        return Position( best, preferred, anchor );
    }

    private static int Split( Rect2 area, Rect2? obstacle, Span<Rect2> output )
    {
        if ( obstacle is not { } blocked || area.Intersect( blocked ) is null )
        {
            output[0] = area;

            return 1;
        }

        var below = Math.Clamp( blocked.Bottom + Gap, area.Top, area.Bottom );
        var above = Math.Clamp( blocked.Top - Gap, area.Top, area.Bottom );
        var right = Math.Clamp( blocked.Right + Gap, area.Left, area.Right );
        var left = Math.Clamp( blocked.Left - Gap, area.Left, area.Right );
        output[0] = new( area.Left, below, area.Right, area.Bottom );
        output[1] = new( area.Left, area.Top, area.Right, above );
        output[2] = new( right, area.Top, area.Right, area.Bottom );
        output[3] = new( area.Left, area.Top, left, area.Bottom );

        return LocalNames.Sides;
    }

    private static PickerPosition Position( Rect2 area, Size2 preferred, Rect2? anchor )
    {
        var width = MathF.Min( preferred.Width, area.Width );
        var height = MathF.Min( preferred.Height, area.Height );
        var upward = anchor is { } target && area.Bottom <= target.Top;
        var x = anchor?.Left ?? area.Center.X - width / 2;
        var y = anchor?.Bottom + Gap ?? area.Center.Y - height / 2;
        if ( upward )
        {
            y = area.Bottom - height;
        }

        x = Math.Clamp( x, area.Left, area.Right - width );
        y = Math.Clamp( y, area.Top, area.Bottom - height );
        upward = anchor is { } placedTarget && y + height / 2 < placedTarget.Center.Y;

        return new( new( x, y, x + width, y + height ), upward );
    }
}

file static class LocalNames
{
    internal const int Sides = 4;

    internal const int MaximumAreas = Sides * Sides;
}
