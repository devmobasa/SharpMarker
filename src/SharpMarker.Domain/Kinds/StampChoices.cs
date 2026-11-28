using System.Collections.Immutable;

namespace SharpMarker.Domain;

public static class StampChoices
{
    public static ImmutableArray<PropertyChoice> All =>
    [
        .. Enum
            .GetValues<StampGlyph>( )
            .Select( glyph => new PropertyChoice( Value( glyph ), Caption( glyph ) ) )
    ];

    public static StampGlyph? GlyphOf( Shape? shape ) => (shape as StampShape)?.Glyph;

    public static float? SizeOf( Shape? shape ) => (shape as StampShape)?.Size;

    public static string Value( StampGlyph glyph ) => glyph.ToString( );

    public static StampGlyph? Parse( string? value ) => Enum.TryParse<StampGlyph>( value, out var glyph ) && Enum.IsDefined( glyph ) ? glyph : null;

    public static string Caption( StampGlyph glyph ) => DomainText.Captions.StampGlyphs[glyph];
}
