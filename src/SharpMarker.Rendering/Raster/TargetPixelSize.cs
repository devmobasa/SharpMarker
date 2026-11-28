using SharpMarker.Domain;

namespace SharpMarker.Rendering;

/// <summary>One float computation sizes both the target and the composer's viewport.</summary>
public static class TargetPixelSize
{
    public static (int Width, int Height) For( Size2 viewport, float scale )
    {
        var width = checked(( int ) MathF.Round( viewport.Width * scale, MidpointRounding.AwayFromZero ));
        var height = checked(( int ) MathF.Round( viewport.Height * scale, MidpointRounding.AwayFromZero ));

        return (width, height);
    }
}
