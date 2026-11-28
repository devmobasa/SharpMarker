using System.Globalization;
using Avalonia.Media;
using SharpMarker.Config;

namespace SharpMarker.Configurator;

public sealed partial class EditorWindow
{
    private readonly InterfaceFontNotice _interfaceFontNotice;

    private string? _interfaceFontMessage;

    private void UpdateInterfaceFontNotice( )
    {
        _interfaceFontMessage = _interfaceFontNotice.Take( _text.Language );
    }

    private static bool ContainsInterfaceGlyph( int scalar )
    {
        var matched = FontManager.Current.TryMatchCharacter( scalar, FontStyle.Normal, FontWeight.Normal,
            FontStretch.Normal, null, CultureInfo.GetCultureInfo( LocalNames.FontCulture ), out var typeface );

        return matched && typeface.GlyphTypeface.CharacterToGlyphMap.GetGlyph( scalar ) != 0;
    }
}

file static class LocalNames
{
    internal const string FontCulture = "zh-Hans";
}
