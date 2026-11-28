using System.Globalization;

namespace SharpMarker.Configurator;

/// <summary>
/// Control names on the Presets and colours page. A palette, a slot and a preset are named by their kind and number, and every control
/// of one adds a part to that.
/// </summary>
internal static class PresetsNames
{
    internal const string PalettePrefix = "palette_";

    internal const string SlotPrefix = "slot_";

    internal const string PresetPrefix = "preset_";

    internal const string AddPalette = "add_palette";

    internal const string AddBuiltInPalette = "add_builtin_palette";

    internal const string RestorePalettes = "restore_palettes";

    internal const string BalancedPalette = "balanced_palette";

    /// <summary>The part that names the container of a slot, a palette or a preset.</summary>
    internal const string CardPart = "card";

    /// <summary>The part that names the line of a preset.</summary>
    internal const string RowPart = "row";

    /// <summary>The key of a palette, slot or preset, as a search result carries it and Reveal reads it: its prefix and number.</summary>
    internal static string Key( string prefix, int index ) => prefix + Digits( index );

    /// <summary>What names every control of a palette, slot or preset: its key and a separator.</summary>
    internal static string Scope( string prefix, int index ) => Key( prefix, index ) + NameParts.Separator;

    /// <summary>The name of one control of a palette, slot or preset.</summary>
    internal static string Of( string prefix, int index, string part ) => Scope( prefix, index ) + part;

    /// <summary>The name of one control of a palette.</summary>
    internal static string PaletteName( int palette, string part ) => Of( PalettePrefix, palette, part );

    /// <summary>The name of one control of a slot.</summary>
    internal static string SlotName( int slot, string part ) => Of( SlotPrefix, slot, part );

    /// <summary>The name of one control of a preset.</summary>
    internal static string PresetName( int preset, string part ) => Of( PresetPrefix, preset, part );

    /// <summary>The name of a colour of a palette, from the palette's number and the colour's place in it.</summary>
    internal static string PaletteColor( int palette, int color ) => PaletteName( palette, PaletteCard.ColorInfix + Digits( color ) );

    /// <summary>The name of a tool of a colour of a palette: the infix says which, such as move left or remove.</summary>
    internal static string PaletteTool( int palette, string infix, int color ) => PaletteName( palette, infix + Digits( color ) );

    private static string Digits( int number ) => number.ToString( CultureInfo.InvariantCulture );
}
