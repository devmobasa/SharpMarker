using SharpMarker.Config;

namespace SharpMarker.Configurator;

/// <summary>The Help overlay's authored setting labels, descriptions and units.</summary>
public sealed partial class EnglishSettingsText : SettingsText
{
    private static readonly IReadOnlyDictionary<string, SettingText> HelpSettings = new Dictionary<string, SettingText>( StringComparer.Ordinal )
    {
        [HelpOverlayNames.FontSize] = new( "Base label size; headings and shortcut badges scale with it.", "px", "Font size" ),
        [HelpOverlayNames.LineHeight] = new( "Height of each Help row.", "px", "Line height" ),
        [HelpOverlayNames.Padding] = new( "Extra space inside the Help panel, around its existing content.", "px", "Padding" ),
        [HelpOverlayNames.Background] = new( "A hex colour, or None to use the theme.", Label: "Background" ),
        [HelpOverlayNames.BorderColor] = new( "A hex colour, or None to use the theme.", Label: "Border colour" ),
        [HelpOverlayNames.BorderWidth] = new( "Width of the inside border. Zero hides it.", "px", "Border width" ),
        [HelpOverlayNames.TextColor] = new( "A hex colour for Help text, or None to keep each theme token.", Label: "Text colour" )
    };

}
