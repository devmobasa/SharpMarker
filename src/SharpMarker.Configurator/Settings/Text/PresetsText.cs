using System.Collections.Frozen;
using SharpMarker.Domain;

namespace SharpMarker.Configurator;

/// <summary>Captions, actions and messages for preset, slot and palette editors.</summary>
public abstract partial class PresetsText
{
    public abstract string Label { get; }

    public abstract string QuickColors { get; }

    public abstract string QuickColorsHelp { get; }

    public abstract string AddPalette { get; }

    public abstract string AddBuiltInPalette { get; }

    public abstract string RestorePalettes { get; }

    public abstract string Restore { get; }

    public abstract string RestoreQuestion { get; }

    public abstract string Slots { get; }

    public abstract string SlotsHelp { get; }

    public abstract string NamedPresets { get; }

    public abstract string NamedPresetsHelp { get; }

    public abstract string ResetPage { get; }

    public abstract string PresetName { get; }

    public abstract string Delete { get; }

    public abstract string DeletePresetHelp { get; }

    public abstract string KeepPreset { get; }

    public abstract string MovePresetUp { get; }

    public abstract string MovePresetDown { get; }

    public abstract string PaletteName { get; }

    public abstract string DeletePalette { get; }

    public abstract string DeletePaletteHelp { get; }

    public abstract string KeepPalette { get; }

    public abstract string DeleteUnnamedPalette { get; }

    public abstract string AddColor { get; }

    public abstract string Color { get; }

    public abstract string WidthLabel { get; }

    public abstract string OpacityLabel { get; }

    public abstract string Clear { get; }

    public abstract string Empty { get; }

    public abstract string NoPalette { get; }

    public abstract string NoPreset { get; }

    public abstract string NeedsName { get; }

    public abstract string NeedsColor { get; }

    public abstract string NoControls { get; }

    public abstract string NothingSaved { get; }

    public abstract string PaletteKeywords { get; }

    public abstract string SlotCaption { get; }

    public abstract string PresetCaption { get; }
}

public sealed partial class EnglishPresetsText : PresetsText
{
    public EnglishPresetsText( Func<string, string>? transform = null )
    {
        transform ??= static value => value;
        Label = transform( "Label" );
        QuickColors = transform( "Quick colours" );
        QuickColorsHelp = transform( "The colours the overlay offers for the next drawing. Click a colour to change it. " +
            "Point at a colour, or Tab to it, to move it with the arrows or remove it with the cross; + adds one. " +
            "The colour keys choose the first eight colours of the palette in use, Red to Black in order; past the end of a shorter palette " +
            "they keep their built-in colours." );
        AddPalette = transform( "Add palette" );
        AddBuiltInPalette = transform( "Add built-in palette" );
        RestorePalettes = transform( "Restore built-in palettes" );
        Restore = transform( "Restore" );
        RestoreQuestion = transform( "Replace every palette with the built-in palettes?" );
        Slots = transform( "Preset slots" );
        SlotsHelp = transform( "Each slot keeps one tool's next-drawing settings. A saved slot's colour, width and opacity can be " +
            "changed here; the overlay saves the tool itself." );
        NamedPresets = transform( "Named presets" );
        NamedPresetsHelp = transform( "Saved in the overlay with Save style preset. Rename, reorder or delete them here; their " +
            "settings are edited in the overlay." );
        ResetPage = transform( "Reset this page" );
        PresetName = transform( "Preset name" );
        Delete = transform( "Delete" );
        DeletePresetHelp = transform( "Delete this preset" );
        KeepPreset = transform( "Keep at least one preset" );
        MovePresetUp = transform( "Move preset up" );
        MovePresetDown = transform( "Move preset down" );
        PaletteName = transform( "Palette name" );
        DeletePalette = transform( "Delete palette" );
        DeletePaletteHelp = transform( "Delete this palette" );
        KeepPalette = transform( "Keep at least one palette" );
        DeleteUnnamedPalette = transform( "Delete this palette?" );
        AddColor = transform( "Add a colour" );
        Color = transform( "Colour" );
        WidthLabel = transform( "Width" );
        OpacityLabel = transform( "Opacity" );
        Clear = transform( "Clear" );
        Empty = transform( "Empty" );
        NoPalette = transform( "Keep at least one palette." );
        NoPreset = transform( "Keep at least one named preset." );
        NeedsName = transform( "Give it a name." );
        NeedsColor = transform( "Add at least one colour." );
        NoControls = transform( "Leave out control characters." );
        NothingSaved = transform( "nothing saved" );
        PaletteKeywords = transform( "palette" );
        SlotCaption = transform( "Preset slot" );
        PresetCaption = transform( "Named preset" );
        InitializeMessages( transform );
        InitializeBalance( transform );
        BalancedPalette = transform( "Balanced palette…" );
        BalancedPaletteTitle = transform( "Balanced palette" );
        BalancedPaletteHelp = transform( "Evenly spaced hues at one perceived lightness, so no colour looks lighter or heavier than another. " +
            "It adds a palette to the draft; Discard takes it back." );
        ColorCount = transform( "Colours" );
        ReadsOn = transform( "For" );
        AddBalancedPalette = transform( "Add palette" );
        HardToSeeOnWhiteboard = transform( "Hard to see on the whiteboard" );
        HardToSeeOnBlackboard = transform( "Hard to see on the blackboard" );
        _alternativeKeys = transform( " or " );
        Tools = Enum.GetValues<Tool>( ).ToFrozenDictionary( tool => tool, tool => transform( ToolCaptions.Name( tool ) ) );
    }

    public override string Label { get; }

    public override string QuickColors { get; }

    public override string QuickColorsHelp { get; }

    public override string AddPalette { get; }

    public override string AddBuiltInPalette { get; }

    public override string RestorePalettes { get; }

    public override string Restore { get; }

    public override string RestoreQuestion { get; }

    public override string Slots { get; }

    public override string SlotsHelp { get; }

    public override string NamedPresets { get; }

    public override string NamedPresetsHelp { get; }

    public override string ResetPage { get; }

    public override string PresetName { get; }

    public override string Delete { get; }

    public override string DeletePresetHelp { get; }

    public override string KeepPreset { get; }

    public override string MovePresetUp { get; }

    public override string MovePresetDown { get; }

    public override string PaletteName { get; }

    public override string DeletePalette { get; }

    public override string DeletePaletteHelp { get; }

    public override string KeepPalette { get; }

    public override string DeleteUnnamedPalette { get; }

    public override string AddColor { get; }

    public override string Color { get; }

    public override string WidthLabel { get; }

    public override string OpacityLabel { get; }

    public override string Clear { get; }

    public override string Empty { get; }

    public override string NoPalette { get; }

    public override string NoPreset { get; }

    public override string NeedsName { get; }

    public override string NeedsColor { get; }

    public override string NoControls { get; }

    public override string NothingSaved { get; }

    public override string PaletteKeywords { get; }

    public override string SlotCaption { get; }

    public override string PresetCaption { get; }
}
