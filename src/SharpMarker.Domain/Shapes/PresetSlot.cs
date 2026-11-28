using System.Collections.Immutable;

namespace SharpMarker.Domain;

/// <summary>A numbered snapshot of one tool's next-drawing settings, separate from the named style library.</summary>
public sealed record PresetSlot( Tool Tool, Style Style, TextStyle Text )
{
    public int SmoothingPasses { get; init; }

    public int? RecognitionSensitivity { get; init; }

    public ArrowDefaults? Arrow { get; init; }

    public PolygonGenerator? Polygon { get; init; }

    public RedactionDefaults? Redaction { get; init; }

    public StampGlyph StampGlyph { get; init; }

    public float StampSize { get; init; } = StampLimits.DefaultSize;

    public bool PixelEraser { get; init; }

    /// <summary>A pixel-eraser slot's brush is Wayscriber's rectangle rather than round, as its presets' <c>eraser_kind</c>.</summary>
    public bool RectangleEraser { get; init; }

    public bool StickyNote { get; init; }

    public Rgba? NoteColor { get; init; }
}

public static class PresetSlots
{
    public const int Count = 5;

    public const int MaximumSmoothingPasses = 6;

    public const int MaximumRecognitionSensitivity = 4;

    public static ImmutableArray<PresetSlot?> Empty => [.. Enumerable.Repeat<PresetSlot?>( null, Count )];
}
