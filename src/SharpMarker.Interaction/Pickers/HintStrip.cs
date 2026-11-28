using SharpMarker.Domain;

namespace SharpMarker.Interaction.Pickers;

/// <summary>The one-line strip near the bottom of an area where the eyedropper's hint and the region picker's legend are drawn.</summary>
public static class HintStrip
{
    private const float MaximumWidth = 600;

    /// <summary>How far above the area's bottom the strip's top lies.</summary>
    private const float TopInset = 70;

    /// <summary>How far above the area's bottom the strip's bottom lies.</summary>
    private const float BottomInset = 34;

    /// <summary>The strip in <paramref name="area"/>: centred, at most 600 pixels wide, 70 to 34 pixels above its bottom.</summary>
    public static Rect2 In( Rect2 area )
    {
        var width = MathF.Min( area.Width, MaximumWidth );
        var left = area.Center.X - width / 2;

        return new( left, area.Bottom - TopInset, left + width, area.Bottom - BottomInset );
    }
}
