namespace Wayscriber.Domain;

public enum StampGlyph
{
    Check, Cross, Question, Exclamation, Star, Heart, ThumbUp, Flag
}

public static class StampLimits
{
    public const float DefaultSize = 48;

    public const float MinimumSize = 8;

    public const float MaximumSize = 1000;

    /// <summary>A stamp's line: bolder than the pen, so a mark reads at its default size.</summary>
    public const float DefaultWidth = 5;

    /// <summary>The widest a stamp's line draws, as a share of its size, so a thick pen never fills the mark in.</summary>
    public const float MaximumStrokeShare = 0.2f;
}

/// <summary>A vector mark centred on its placement origin; size is the side of its square in scene units.</summary>
public sealed record StampShape : Shape
{
    public StampGlyph Glyph { get; init; }

    public float Size { get; init; } = StampLimits.DefaultSize;
}
