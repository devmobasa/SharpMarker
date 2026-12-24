using System.Collections.Frozen;
using SharpMarker.Domain;

namespace SharpMarker.Configurator;

public sealed partial class PresetsText
{
    public static PresetsText English { get; } = new( )
    {
        Label = "Label",
        QuickColors = "Quick colours",
        QuickColorsHelp = "The colours the overlay offers for the next drawing. Click a colour to change it. " +
            "Point at a colour, or Tab to it, to move it with the arrows or remove it with the cross; + adds one. " +
            "The colour keys choose the first eight colours of the palette in use, Red to Black in order; past the end of a shorter palette " +
            "they keep their built-in colours.",
        AddPalette = "Add palette",
        AddBuiltInPalette = "Add built-in palette",
        RestorePalettes = "Restore built-in palettes",
        Restore = "Restore",
        RestoreQuestion = "Replace every palette with the built-in palettes?",
        Slots = "Preset slots",
        SlotsHelp = "Each slot keeps one tool's next-drawing settings. A saved slot's colour, width and opacity can be " +
            "changed here; the overlay saves the tool itself.",
        NamedPresets = "Named presets",
        NamedPresetsHelp = "Saved in the overlay with Save style preset. Rename, reorder or delete them here; their " +
            "settings are edited in the overlay.",
        ResetPage = "Reset this page",
        PresetName = "Preset name",
        Delete = "Delete",
        DeletePresetHelp = "Delete this preset",
        KeepPreset = "Keep at least one preset",
        MovePresetUp = "Move preset up",
        MovePresetDown = "Move preset down",
        PaletteName = "Palette name",
        DeletePalette = "Delete palette",
        DeletePaletteHelp = "Delete this palette",
        KeepPalette = "Keep at least one palette",
        DeleteUnnamedPalette = "Delete this palette?",
        AddColor = "Add a colour",
        Color = "Colour",
        WidthLabel = "Width",
        OpacityLabel = "Opacity",
        Clear = "Clear",
        Empty = "Empty",
        NoPalette = "Keep at least one palette.",
        NoPreset = "Keep at least one named preset.",
        NeedsName = "Give it a name.",
        NeedsColor = "Add at least one colour.",
        NoControls = "Leave out control characters.",
        NothingSaved = "nothing saved",
        PaletteKeywords = "palette",
        SlotCaption = "Preset slot",
        PresetCaption = "Named preset",
        BalancedPalette = "Balanced palette…",
        BalancedPaletteTitle = "Balanced palette",
        BalancedPaletteHelp = "Evenly spaced hues at one perceived lightness, so no colour looks lighter or heavier than another. " +
            "It adds a palette to the draft; Discard takes it back.",
        ColorCount = "Colours",
        ReadsOn = "For",
        AddBalancedPalette = "Add palette",
        HardToSeeOnWhiteboard = "Hard to see on the whiteboard",
        HardToSeeOnBlackboard = "Hard to see on the blackboard",
        LightBoards = "Light boards",
        DarkBoards = "Dark boards",
        BothBoards = "Light and dark boards",
        BalancedPaletteNameFormat = "Balanced · {0}",
        ChipWarningFormat = "{0} · {1}",
        DeleteQuestionFormat = "Delete “{0}”?",
        DeletePresetNameFormat = "Delete preset {0}",
        DeletePaletteNameFormat = "Delete palette {0}",
        MoveColorLeftFormat = "Move colour {0} left",
        MoveColorRightFormat = "Move colour {0} right",
        RemoveColorFormat = "Remove colour {0}",
        ColorNameFormat = "Colour {0}",
        KeyedColorFormat = "{0} · shortcut {1}",
        OnlyFirstShownFormat = "Only the first {0} colours show on the toolbar and in the radial menu.",
        SlotTitleFormat = "Slot {0} · {1}",
        ClearSlotQuestionFormat = "Clear {0}? The draft changes until you save.",
        ClearSlotNameFormat = "Clear slot {0}",
        SlotColorFormat = "Slot {0} colour",
        SlotWidthFormat = "Slot {0} width",
        SlotOpacityFormat = "Slot {0} opacity",
        WidthFormat = "{0:0.#} px",
        PercentFormat = "{0} %",
        SlotSummaryFormat = "Width {0:0.#} px · Opacity {1} %",
        UnboundSlotFormat = "Save preset {0} has no shortcut; assign one in Keybindings.",
        SaveSlotFormat = "In the overlay, {0} saves the current tool here.",
        TooLongFormat = "Use at most {0} characters.",
        TooManyColorsFormat = "A palette holds at most {0} colours.",
        TakenFormat = "Another one is named “{0}”.",
        PaletteIssueFormat = "Palette {0}: {1}",
        PresetIssueFormat = "Preset {0}: {1}",
        SlotIssueFormat = "Slot {0}: {1}",
        OneColorFormat = "Quick colours · {0} colour",
        ManyColorsFormat = "Quick colours · {0} colours",
        SlotSearchFormat = "Preset slot · {0}",
        SlotSearchDetailFormat = "{0:0.#} px · {1}",
        PresetSearchFormat = "Named preset · {0}",
        Tools = BuildEnglishTools( ),
        AlternativeKeysSeparator = " or "
    };

    private static FrozenDictionary<Tool, string> BuildEnglishTools( ) => Enum
        .GetValues<Tool>( )
        .ToFrozenDictionary( tool => tool, ToolCaptions.Name );
}
