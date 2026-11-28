using SharpMarker.Config;

namespace SharpMarker.Configurator;

public sealed partial class EnglishSettingsText : SettingsText
{
    private static readonly IReadOnlyDictionary<string, SettingText> ZoomSettings = new Dictionary<string, SettingText>( StringComparer.Ordinal )
    {
        [ZoomPillNames.OnlyWhenZoomedKey] = new(
            "Hide at 100% while the desktop is live. Show the zoom controls when zoomed or frozen.", Label: "Show only while zoomed" ),
        [ZoomPillNames.PositionKey] = new( "Corner for the zoom controls. A shared corner stacks above or below the status bar.", Label: "Position" ),
        [ZoomPillNames.FontSizeKey] = new(
            $"Text and button size, from {ZoomPillNames.MinimumFontSize} to {ZoomPillNames.MaximumFontSize} px.", "px", "Font size" ),
        [ZoomPillNames.PaddingKey] = new(
            $"Space inside the pill, from {ZoomPillNames.MinimumPadding} to {ZoomPillNames.MaximumPadding} px.", "px", "Padding" ),
        [ZoomPillNames.BackgroundKey] = new( "A hex colour, or None to use the theme.", Label: "Background" ),
        [ZoomPillNames.TextKey] = new( "A hex colour, or None to use the theme.", Label: "Text colour" ),
        [ZoomPillNames.FontFamilyKey] = new( "Font family for the zoom controls. Leave empty to use the chrome font.", Label: "Font family" ),
        [StatusBarNames.FontFamilyKey] = new( "Font family for the status bar. Leave empty to use the chrome font.", Label: "Font family" )
    };
}
