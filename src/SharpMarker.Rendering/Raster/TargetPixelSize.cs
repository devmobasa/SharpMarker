using SharpMarker.Domain;

namespace SharpMarker.Rendering;

/// <summary>One float computation sizes both the target and the composer's viewport.</summary>
public static class TargetPixelSize
{
    private const double HalfPixel = 0.5;

    public static (int Width, int Height) For( Size2 viewport, float scale )
    {
        var width = checked(( int ) MathF.Round( viewport.Width * scale, MidpointRounding.AwayFromZero ));
        var height = checked(( int ) MathF.Round( viewport.Height * scale, MidpointRounding.AwayFromZero ));

        return (width, height);
    }

    /// <summary>Uses the width's scale when it fits both dimensions, or a scale their rounding ranges share.</summary>
    public static float ScaleFor( Size2 viewport, int width, int height )
    {
        var fromWidth = width / viewport.Width;
        if ( !float.IsFinite( fromWidth ) || fromWidth <= 0 || For( viewport, fromWidth ) == (width, height) )
        {
            return fromWidth;
        }

        var minimum = Math.Max( (width - HalfPixel) / viewport.Width, (height - HalfPixel) / viewport.Height );
        var maximum = Math.Min( (width + HalfPixel) / viewport.Width, (height + HalfPixel) / viewport.Height );

        return minimum < maximum ? ( float ) ((minimum + maximum) / 2) : fromWidth;
    }
}
