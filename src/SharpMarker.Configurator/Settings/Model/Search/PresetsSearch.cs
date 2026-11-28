using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Services.Styles;

namespace SharpMarker.Configurator.Model;

/// <summary>The search results of the Presets &amp; colours page: a palette by its name, a slot by its summary, a named preset by its name.</summary>
internal static class PresetsSearch
{
    /// <summary>A result for each palette, each slot and each named preset, whose keys the page's Reveal reads.</summary>
    internal static IEnumerable<SearchResult> Items( StyleLibrary library, PresetsText text, PresetsText canonical )
    {
        yield return new SearchResult( ConfiguratorSections.Presets, SearchKind.LibraryAction, text.AddBuiltInPalette, text.QuickColors,
            PresetsNames.AddBuiltInPalette, string.Join( '\n', text.AddBuiltInPalette, canonical.AddBuiltInPalette ) );

        for ( var index = 0; index < library.Palettes.Length; index++ )
        {
            yield return Palette( index, library.Palettes[index], text, canonical );
        }

        for ( var index = 0; index < library.Slots.Length; index++ )
        {
            yield return Slot( index, library.Slots[index], text, canonical );
        }

        for ( var index = 0; index < library.Presets.Length; index++ )
        {
            yield return Preset( index, library.Presets[index], text, canonical );
        }
    }

    private static SearchResult Palette( int index, ColorPalette palette, PresetsText captions, PresetsText canonical )
    {
        var text = string.Join( '\n', palette.Name, captions.QuickColors, captions.PaletteKeywords, canonical.QuickColors, canonical.PaletteKeywords );

        return new SearchResult( ConfiguratorSections.Presets, SearchKind.Palette, palette.Name, captions.PaletteDescription( palette.Colors.Length ),
            PresetsNames.Key( PresetsNames.PalettePrefix, index ), text );
    }

    private static SearchResult Slot( int index, PresetSlot? slot, PresetsText captions, PresetsText canonical )
    {
        var label = captions.Slot( index, slot );
        var detail = slot is null ? captions.NothingSaved : captions.SlotSearchDetail( slot.Style.Width, StyleColors.Hex( slot.Style.Stroke ) );
        var englishDetail = slot is null ? canonical.NothingSaved : canonical.SlotSearchDetail( slot.Style.Width, StyleColors.Hex( slot.Style.Stroke ) );
        var text = string.Join( '\n', label, captions.SlotCaption, detail, canonical.Slot( index, slot ), canonical.SlotCaption, englishDetail );

        return new SearchResult( ConfiguratorSections.Presets, SearchKind.Slot, label, captions.SlotSearch( detail ),
            PresetsNames.Key( PresetsNames.SlotPrefix, index ), text );
    }

    private static SearchResult Preset( int index, ToolPreset preset, PresetsText captions, PresetsText canonical )
    {
        var tool = captions.Tools[preset.Tool];
        var text = string.Join( '\n', preset.Name, captions.PresetCaption, tool, canonical.PresetCaption, canonical.Tools[preset.Tool] );

        return new SearchResult( ConfiguratorSections.Presets, SearchKind.Preset, preset.Name, captions.PresetSearch( tool ),
            PresetsNames.Key( PresetsNames.PresetPrefix, index ), text );
    }
}
