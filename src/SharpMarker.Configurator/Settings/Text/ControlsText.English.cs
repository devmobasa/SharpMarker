using System.Collections.Frozen;
using SharpMarker.Domain;

namespace SharpMarker.Configurator;

public sealed partial class ControlsText
{
    public static ControlsText English { get; } = new( )
    {
        QuickColors = new EnglishColorCaptionsText( ),
        Cut = "Cut",
        Copy = "Copy",
        Paste = "Paste",
        Cancel = "Cancel",
        Reset = "Reset",
        Modified = "Modified",
        Empty = "empty",
        On = "On",
        Off = "Off",
        None = "None",
        Choose = "Choose…",
        Browse = "Browse…",
        NoFileDialog = "This desktop has no file dialog. Type the path instead.",
        DrawingColors = "Drawing colours",
        Hex = "Hex",
        HexPlaceholder = "#rrggbb",
        ColorProblem = "Use #rrggbb or #rrggbbaa.",
        EmptyColorHelp = "Nothing leaves the setting empty.",
        Lightness = "Lightness",
        Chroma = "Chroma",
        Hue = "Hue",
        HueAndChroma = "Hue and chroma",
        FontUnavailable = "Font unavailable on this machine; a fallback is used.",
        FontCatalogUnavailable = "Installed fonts could not be loaded; typed names are kept.",
        MoveUp = "Move up",
        MoveDown = "Move down",
        Remove = "Remove",
        ScrollLineUp = "Line up",
        ScrollLineDown = "Line down",
        ScrollPageUp = "Page up",
        ScrollPageDown = "Page down",
        ScrollPosition = "Position",
        CopySettingKey = "Copy setting key",
        ListSeparator = ", ",
        ResetOneFormat = "Reset {0} setting?",
        ResetManyFormat = "Reset {0} settings?",
        ResetSettingFormat = "Reset {0} to default",
        DefaultValueFormat = "Reset to default: {0}",
        BrowseForFormat = "Browse for {0}",
        ColorAsHexFormat = "{0} as hex",
        NoColorFormat = "No {0}",
        MoveUpItemFormat = "Move {0} up",
        MoveDownItemFormat = "Move {0} down",
        RemoveItemFormat = "Remove {0}",
        NamedFormat = "{0}, {1}",
        ChosenFormat = "{0}, chosen",
        NumberWithUnitFormat = "{0} {1}",
        LightnessValueFormat = "{0}%",
        ChromaValueFormat = "{0:0.000}",
        HueValueFormat = "{0}°",
        DefaultCaptionFormat = "default {0}",
        ResetDefaultFormat = "Reset to default ({0})",
        LowercaseLabel = true,
        Colors = new Dictionary<string, string>( StringComparer.Ordinal )
        {
            ["red"] = "Red",
            ["green"] = "Green",
            ["blue"] = "Blue",
            ["yellow"] = "Yellow",
            ["orange"] = "Orange",
            ["pink"] = "Pink",
            ["purple"] = "Purple",
            ["cyan"] = "Cyan",
            ["white"] = "White",
            ["black"] = "Black"
        }.ToFrozenDictionary( StringComparer.Ordinal )
    };
}
