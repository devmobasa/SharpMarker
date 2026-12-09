using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.XUnit;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

public sealed partial class StylePreviewTests
{
    [AvaloniaTheory]
    [InlineData( "strokeHalo" )]
    [InlineData( "textHaloColor" )]
    public async Task PresetPreviewsCoalesceOnlyHaloDraftChanges( string key )
    {
        await PresetsTestHost.Run( async host =>
        {
            var thickness = host.Find<NumericUpDown>( FieldNames.Of( SettingsCatalogNames.Drawing, "defaultThickness" ) );
            var halo = host.Find<ComboBox>( FieldNames.Of( SettingsCatalogNames.Drawing, key ) );
            EditorTests.SelectSection( host.Window, ConfiguratorSections.Presets );
            await Settle( host );
            var slot = host.Find<StylePreviewImage>( PresetsNames.Scope( PresetsNames.SlotPrefix, 1 ) + StylePreviewNames.StripSuffix );
            var preset = host.Find<StylePreviewImage>( PresetsNames.Scope( PresetsNames.PresetPrefix, 0 ) + StylePreviewNames.StripSuffix );
            PageScroll.BringIntoView( preset );
            await Settle( host );
            PageScroll.BringIntoView( slot );
            await Settle( host );
            var slotCount = slot.RenderCount;
            var presetCount = preset.RenderCount;
            thickness.Value = 13;
            await Settle( host );
            Assert.Equal( slotCount, slot.RenderCount );
            Assert.Equal( presetCount, preset.RenderCount );
            var original = halo.SelectedItem;
            var edited = key == "strokeHalo" ? "on" : "Background";
            halo.SelectedItem = edited;
            halo.SelectedItem = original;
            halo.SelectedItem = edited;
            await Settle( host );
            Assert.Equal( slotCount + 1, slot.RenderCount );

            PageScroll.BringIntoView( preset );
            await Settle( host );

            Assert.Equal( presetCount + 1, preset.RenderCount );
        }, seed: PresetsTestHost.Seeded( ), section: SettingsCatalogNames.Drawing );
    }
}
