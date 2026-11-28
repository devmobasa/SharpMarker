namespace SharpMarker.Config;

/// <summary>One inexpensive coverage check and at most one notice per runtime or Settings window.</summary>
public sealed class InterfaceFontNotice( Func<int, bool> containsGlyph )
{
    private bool _checked;

    /// <summary>A Chinese character whose matched font names the face that draws the Chinese interface.</summary>
    public static int ChineseSample => LocalNames.HanProbe[0];

    public string? Take( string language )
    {
        if ( language != UiLanguageNames.SimplifiedChinese || _checked )
        {
            return null;
        }

        _checked = true;
        if ( !CoversChinese( containsGlyph ) )
        {
            // English-only recovery guidance stays readable when the Chinese interface has no CJK font.
            return new EnglishInterfaceFontNoticeText( ).MissingFonts;
        }

        return null;
    }

    /// <summary>Whether the fonts <paramref name="containsGlyph"/> searches draw every character of the probe.</summary>
    public static bool CoversChinese( Func<int, bool> containsGlyph )
    {
        ArgumentNullException.ThrowIfNull( containsGlyph );

        return LocalNames.HanProbe.All( character => containsGlyph( character ) );
    }
}

file static class LocalNames
{
    internal const string HanProbe = "语设骨直令";
}
