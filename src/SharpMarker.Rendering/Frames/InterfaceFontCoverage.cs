using SkiaSharp;

namespace SharpMarker.Rendering;

/// <summary>Checks the same system fallback manager and language hint used for overlay chrome.</summary>
public static class InterfaceFontCoverage
{
    public static bool ContainsGlyph( int scalar )
    {
        using var face = SKFontManager.Default.MatchCharacter( null, SKFontStyle.Normal, [LocalNames.Language], scalar );
        if ( face is null )
        {
            return false;
        }

        using var font = new SKFont( face );

        return font.ContainsGlyph( scalar );
    }

    /// <summary>The family of the face the overlay would draw <paramref name="scalar"/> with, or null when no face matches it.</summary>
    public static string? Family( int scalar )
    {
        using var face = SKFontManager.Default.MatchCharacter( null, SKFontStyle.Normal, [LocalNames.Language], scalar );

        return face?.FamilyName;
    }
}

file static class LocalNames
{
    internal const string Language = "zh-Hans";
}
