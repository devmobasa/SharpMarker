using System.Collections.Immutable;

namespace SharpMarker.Domain;

/// <summary>Whole-box text properties, shared by shape edits, session defaults and reversible previews.</summary>
public static class TextFormatting
{
    public const int MinimumWeight = 100;

    public const int Light = 300;

    public const int Regular = 400;

    public const int Medium = 500;

    public const int Semibold = 600;

    public const int Bold = 700;

    public const int Black = 900;

    public static ImmutableArray<int> Weights { get; } = [Light, Regular, Medium, Semibold, Bold, Black];

    private static bool IsWeight( float value ) => value is >= MinimumWeight and <= Black && value == ( int ) value;

    public static TextStyle? WithProperty( TextStyle style, string id, PropertyValue value ) => (id, value) switch
    {
        (DrawingPropertyNames.FontWeight, PropertyValue.Number number ) when IsWeight( number.Value ) =>
            style with { Weight = ( int ) number.Value },
        (DrawingPropertyNames.FontItalic, PropertyValue.Toggle toggle ) => style with { Italic = toggle.Value },
        (DrawingPropertyNames.TextHalo, PropertyValue.Toggle toggle ) => style with { Halo = toggle.Value },
        _ => null
    };
}
