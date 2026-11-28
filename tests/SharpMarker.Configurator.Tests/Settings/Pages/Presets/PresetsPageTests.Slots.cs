using System.Collections.Immutable;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using SharpMarker.Config;
using SharpMarker.Domain;

namespace SharpMarker.Configurator.Tests;

/// <summary>The preset slots of the Presets &amp; colours page: saved and empty slots, their edits, Clear and the key an empty slot names.</summary>
public sealed partial class PresetsPageTests
{
    [AvaloniaFact]
    public async Task ASavedSlotShowsItsToolColourWidthAndOpacity( )
    {
        await PresetsTestHost.Run( host =>
        {
            Assert.Equal( "Width 6 px · Opacity 100 %", host.Text( PresetsNames.SlotName( 1, SlotCard.CaptionSuffix ) ) );
            Assert.Equal( "Width 18 px · Opacity 35 %", host.Text( PresetsNames.SlotName( 3, SlotCard.CaptionSuffix ) ) );
            Assert.Equal( "#ff4040", host.Find<ColorField>( PresetsNames.SlotName( 1, SlotCard.ColorSuffix ) ).Text );
            Assert.Equal( 6, host.Find<Slider>( PresetsNames.SlotName( 1, SlotCard.WidthSuffix ) ).Value );
            Assert.Equal( 35, host.Find<Slider>( PresetsNames.SlotName( 3, SlotCard.OpacitySuffix ) ).Value );
            Assert.Equal( "35 %", host.Text( PresetsNames.SlotName( 3, SlotCard.OpacitySuffix ) + SliderField.ValueSuffix ) );
            Assert.False( host.Exists( PresetsNames.SlotName( 0, SlotCard.ColorSuffix ) ) );

            return Task.CompletedTask;
        }, PresetsTestHost.Seeded( ) );
    }

    [AvaloniaFact]
    public async Task ASlotsColourWidthAndOpacityAreEditedInPlace( )
    {
        await PresetsTestHost.Run( host =>
        {
            host.TypeColor( PresetsNames.SlotName( 1, SlotCard.ColorSuffix ), "#102030" );
            host.Find<Slider>( PresetsNames.SlotName( 1, SlotCard.WidthSuffix ) ).Value = 9.5;
            host.Find<Slider>( PresetsNames.SlotName( 1, SlotCard.OpacitySuffix ) ).Value = 40;

            var slot = host.Library.Slots[1]!;
            Assert.Equal( new Rgba( 0x10, 0x20, 0x30 ), slot.Style.Stroke );
            Assert.Equal( 9.5f, slot.Style.Width );
            Assert.Equal( 0.4f, slot.Style.Opacity );
            Assert.Equal( Tool.Pen, slot.Tool );
            Assert.Equal( "Width 9.5 px · Opacity 40 %", host.Text( PresetsNames.SlotName( 1, SlotCard.CaptionSuffix ) ) );
            Assert.Equal( "9.5 px", host.Text( PresetsNames.SlotName( 1, SlotCard.WidthSuffix ) + SliderField.ValueSuffix ) );
            Assert.True( host.Styles.Dirty );

            return Task.CompletedTask;
        }, PresetsTestHost.Seeded( ) );
    }

    [AvaloniaFact]
    public async Task TheWidthSliderFollowsTheConfigurationsThicknessLimits( )
    {
        await PresetsTestHost.Run( host =>
        {
            var width = host.Find<Slider>( PresetsNames.SlotName( 1, SlotCard.WidthSuffix ) );
            Assert.Equal( (1, 50), (width.Minimum, width.Maximum) );

            host.Document.Update( config => config with { Drawing = config.Drawing with { MaxThickness = 30 } } );
            host.Window.Rebuild( );
            EditorTests.SelectSection( host.Window, ConfiguratorSections.Presets );

            width = host.Find<Slider>( PresetsNames.SlotName( 1, SlotCard.WidthSuffix ) );
            Assert.Equal( (1, 30), (width.Minimum, width.Maximum) );
            Assert.False( host.Styles.Dirty );

            return Task.CompletedTask;
        }, PresetsTestHost.Seeded( ) );
    }

    [AvaloniaFact]
    public async Task ClearingASlotAsksFirstAndLeavesTheChangeInTheDraft( )
    {
        await PresetsTestHost.Run( host =>
        {
            host.Click( PresetsNames.SlotName( 1, SlotCard.ClearSuffix ) );

            Assert.True( host.Showing( PresetsNames.SlotName( 1, SlotCard.ClearSuffix ) + ConfirmAction.QuestionSuffix ) );
            Assert.NotNull( host.Library.Slots[1] );

            host.Click( PresetsNames.SlotName( 1, SlotCard.ClearSuffix ) + ConfirmAction.CancelSuffix );
            Assert.False( host.Showing( PresetsNames.SlotName( 1, SlotCard.ClearSuffix ) + ConfirmAction.QuestionSuffix ) );
            Assert.NotNull( host.Library.Slots[1] );

            host.Click( PresetsNames.SlotName( 1, SlotCard.ClearSuffix ) );
            host.Click( PresetsNames.SlotName( 1, SlotCard.ClearSuffix ) + ConfirmAction.ConfirmSuffix );

            Assert.Null( host.Library.Slots[1] );
            Assert.True( host.Styles.Dirty );
            Assert.False( host.Exists( PresetsNames.SlotName( 1, SlotCard.ColorSuffix ) ) );
            Assert.StartsWith( "In the overlay, Shift+2", host.Text( PresetsNames.SlotName( 1, SlotCard.CaptionSuffix ) ) );

            return Task.CompletedTask;
        }, PresetsTestHost.Seeded( ) );
    }

    [AvaloniaFact]
    public async Task AnEmptySlotNamesTheKeyThatSavesTheCurrentToolThere( )
    {
        await PresetsTestHost.Run( host =>
        {
            Assert.Equal( "In the overlay, Shift+1 saves the current tool here.", host.Text( PresetsNames.SlotName( 0, SlotCard.CaptionSuffix ) ) );
            Assert.Equal( "In the overlay, Shift+5 saves the current tool here.", host.Text( PresetsNames.SlotName( 4, SlotCard.CaptionSuffix ) ) );

            return Task.CompletedTask;
        }, PresetsTestHost.Seeded( ) );
    }

    [AvaloniaFact]
    public async Task ARebindingOfTheSaveKeyShowsInTheEmptySlot( )
    {
        await PresetsTestHost.Run( host =>
        {
            var save = new CommandId( "style.save-preset-1" );
            host.Document.Update( config => config with { Keybindings = config.Keybindings.SetItem( save, ["Ctrl+Alt+9"] ) } );
            host.Window.Rebuild( );
            EditorTests.SelectSection( host.Window, ConfiguratorSections.Presets );

            Assert.Equal( "In the overlay, Ctrl+Alt+9 saves the current tool here.", host.Text( PresetsNames.SlotName( 0, SlotCard.CaptionSuffix ) ) );
            Assert.Equal( "In the overlay, Shift+5 saves the current tool here.", host.Text( PresetsNames.SlotName( 4, SlotCard.CaptionSuffix ) ) );

            return Task.CompletedTask;
        }, PresetsTestHost.Seeded( ) );
    }

    [AvaloniaFact]
    public async Task AnUnboundSaveKeyIsSaidSoAndKeybindingsIsSuggested( )
    {
        await PresetsTestHost.Run( host =>
        {
            var save = new CommandId( "style.save-preset-3" );
            host.Document.Update( config => config with { Keybindings = config.Keybindings.SetItem( save, ImmutableArray<string>.Empty ) } );
            host.Window.Rebuild( );
            EditorTests.SelectSection( host.Window, ConfiguratorSections.Presets );

            Assert.Equal( "Save preset 3 has no shortcut; assign one in Keybindings.", host.Text( PresetsNames.SlotName( 2, SlotCard.CaptionSuffix ) ) );

            return Task.CompletedTask;
        }, PresetsTestHost.Seeded( ) );
    }

    [AvaloniaFact]
    public async Task ARebindingMadeWhileThePageIsOpenReachesTheEmptySlotWithoutRebuildingIt( )
    {
        await PresetsTestHost.Run( host =>
        {
            var save = new CommandId( "style.save-preset-1" );
            host.Document.Update( config => config with { Keybindings = config.Keybindings.SetItem( save, ["Ctrl+Alt+8"] ) } );
            host.Type( PresetsNames.PaletteName( 0, PaletteCard.NameSuffix ), "Edited" );

            Assert.Equal( "In the overlay, Ctrl+Alt+8 saves the current tool here.", host.Text( PresetsNames.SlotName( 0, SlotCard.CaptionSuffix ) ) );

            return Task.CompletedTask;
        }, PresetsTestHost.Seeded( ) );
    }
}
