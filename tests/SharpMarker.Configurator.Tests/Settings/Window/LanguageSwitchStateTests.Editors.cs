using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Services.Styles;

namespace SharpMarker.Configurator.Tests;

public sealed partial class LanguageSwitchStateTests
{
    [AvaloniaFact]
    public async Task SwitchKeepsUnappliedFontCycleTextWithoutAddingItToTheDocument( )
    {
        await Run( "drawing", async host =>
        {
            var fonts = host.Document.Config.Drawing.FontCycle;
            FontPopoverTests.ChooseTyped( host.Window, "drawing_fontCycle", "Unapplied font" );
            await Switch( host );
            Assert.Equal( "Unapplied font", FontPopoverTests.Field( host.Window, "drawing_fontCycle" ).Value );
            Assert.Equal( fonts.ToArray( ), host.Document.Config.Drawing.FontCycle.ToArray( ) );
            Assert.False( host.Document.Dirty );
        } );
    }

    [AvaloniaFact]
    public async Task SwitchKeepsPaletteNamesAfterADeletionRenumbersTheirControls( )
    {
        await Run( "presets", async host =>
        {
            host.Click( PresetsNames.AddPalette );
            host.Click( PresetsNames.AddPalette );
            host.Type( PresetsNames.PaletteName( 1, PaletteCard.NameSuffix ), "Second" );
            host.Type( PresetsNames.PaletteName( 2, PaletteCard.NameSuffix ), "Third" );
            var delete = PresetsNames.PaletteName( 0, PaletteCard.DeleteSuffix );
            host.Click( delete );
            host.Click( delete + ConfirmAction.ConfirmSuffix );
            await Switch( host );
            Assert.Equal( "Second", host.Find<TextBox>( PresetsNames.PaletteName( 0, PaletteCard.NameSuffix ) ).Text );
            Assert.Equal( "Third", host.Find<TextBox>( PresetsNames.PaletteName( 1, PaletteCard.NameSuffix ) ).Text );
            Assert.False( host.Document.Dirty );
            Assert.False( host.Styles.Dirty );
        } );
    }

    [AvaloniaFact]
    public async Task SwitchKeepsPresetNamesAfterAReorderRenumbersTheirControls( )
    {
        var first = StyleLibrary.BuiltIns.Presets[0];
        var library = PresetsTestHost.Seeded( ) with
        {
            Presets = [first with { Name = "First" }, first with { Id = Guid.NewGuid( ), Name = "Second" }]
        };

        await PresetsTestHost.Run( async host =>
        {
            host.Click( PresetsNames.PresetName( 0, PresetRow.DownSuffix ) );
            await Switch( host );
            Assert.Equal( "Second", host.Find<TextBox>( PresetsNames.PresetName( 0, PresetRow.NameSuffix ) ).Text );
            Assert.Equal( "First", host.Find<TextBox>( PresetsNames.PresetName( 1, PresetRow.NameSuffix ) ).Text );
            Assert.False( host.Document.Dirty );
            Assert.False( host.Styles.Dirty );
        }, library, section: ConfiguratorSections.Presets, languages: SettingsPseudoLocaleTests.SwitchLanguages( ConfiguratorTestText.Pseudo( ) ) );
    }

    [AvaloniaFact]
    public async Task SwitchKeepsFixedSlotEditsAndClosesItsColourFlyout( )
    {
        await Run( "presets", async host =>
        {
            var name = PresetsNames.SlotName( 1, SlotCard.ColorSuffix );
            var color = host.Find<ColorField>( name );
            color.Popup.ShowAt( color );
            host.Window.UpdateLayout( );
            SettingsWindowTests.Type( color.HexBox, "#123456" );
            await Switch( host );
            Assert.False( color.Popup.IsOpen );
            Assert.Equal( new Rgba( 18, 52, 86 ), host.Library.Slots[1]!.Style.Stroke );
            Assert.Equal( "#123456", host.Find<ColorField>( name ).HexBox.Text, ignoreCase: true );
            Assert.False( host.Document.Dirty );
            Assert.False( host.Styles.Dirty );
        } );
    }

    [AvaloniaFact]
    public async Task SwitchKeepsToolbarLayoutEditsInTheirOwnCells( )
    {
        await Run( "toolbar", async host =>
        {
            var name = ToolbarNames.Cell( ToolbarNames.LayoutRow( "quickColors" ), ToolbarLayout.Simple );
            var cell = host.Find<CheckBox>( name );
            var edited = cell.IsChecked != true;
            cell.IsChecked = edited;
            await Switch( host );
            Assert.Equal( edited, host.Find<CheckBox>( name ).IsChecked );
            Assert.Equal( edited, host.Document.Config.Toolbar.ValueIn( ToolbarLayout.Simple, ToolbarLayoutSetting.QuickColors ) );
            Assert.False( host.Document.Dirty );
            Assert.False( host.Styles.Dirty );
        } );
    }
}
