using SharpMarker.Config;

namespace SharpMarker.TestSupport;

/// <summary>Language choices shared by bilingual scenarios and rendering fixtures.</summary>
internal static class TestLanguages
{
    public static UiText TextFor( string language )
    {
        if ( language == UiLanguageNames.English )
        {
            return UiText.English;
        }

        return UiText.SimplifiedChinese;
    }

    public static string Other( string language )
    {
        if ( language == UiLanguageNames.English )
        {
            return UiLanguageNames.SimplifiedChinese;
        }

        return UiLanguageNames.English;
    }
}
