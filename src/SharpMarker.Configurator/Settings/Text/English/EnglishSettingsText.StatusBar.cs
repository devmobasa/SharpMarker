using SharpMarker.Config;

namespace SharpMarker.Configurator;

/// <summary>The status bar's authored item labels and complete descriptions.</summary>
public sealed partial class EnglishSettingsText : SettingsText
{
    private static readonly IReadOnlyDictionary<string, SettingText> StatusSettings = new Dictionary<string, SettingText>( StringComparer.Ordinal )
    {
        ["showStatusSelectionInfo"] = new( "The selected objects' size, with a count when several are selected.", Label: "Selection info" ),
        ["showStatusBoard"] = new( "The board's name.", Label: "Board" ),
        ["showStatusPage"] = new( "The page's place among the board's pages, and its name.", Label: "Page" ),
        ["showStatusColor"] = new( "The colour dot, or a plain bullet.", Label: "Colour" ),
        ["showStatusTool"] = new( "The current tool, or the presentation mode.", Label: "Tool" ),
        ["showStatusSize"] = new(
            "The stroke or text size, the redaction strength, or the spotlight's magnification.", Label: "Size" ),
        ["showStatusContextIndicators"] = new(
            "Image, Moved, the colour profile, Click highlights and activity, when they apply.", Label: "Context indicators" ),
        ["showStatusToolbarHint"] = new( "How to bring back a hidden toolbar.", Label: "Toolbar hint" ),
        ["showStatusHelp"] = new( "The Commands and Help shortcuts.", Label: "Help" ),
        ["showStatusAbout"] = new( "The running build; clicking it opens About.", Label: "About" ),
        [StatusBarNames.InteractiveKey] = new( "Off lets left clicks pass through and hides hover and tooltips.", Label: "Interactive" ),
        [StatusBarNames.PositionKey] = new( "Corner for the status pill, clear of the zoom and other controls.", Label: "Position" ),
        [StatusBarNames.FontSizeKey] = new( "Size of the status bar's text.", "px", "Font size" ),
        [StatusBarNames.PaddingKey] = new( "Space around the status bar's text.", "px", "Padding" ),
        [StatusBarNames.DotRadiusKey] = new( "Radius of the colour dot.", "px", "Dot radius" ),
        [StatusBarNames.BackgroundKey] = new( "A hex colour, or None to use the theme.", Label: "Background" ),
        [StatusBarNames.TextKey] = new( "A hex colour, or None to use the theme.", Label: "Text colour" )
    };

}
