using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

public partial class SettingsPseudoLocaleTests
{
    [AvaloniaFact]
    [Trait( "Category", "WindowsKnownFailure" )]
    public async Task ProfileBoardListAndColourEditorsUseTheSelectedSnapshot( )
    {
        await WithWindow( host =>
        {
            EditorTests.SelectSection( host.Window, "renderProfiles" );
            Probe( host, "Empty profiles" );
            host.Click( "profile_add" );
            Probe( host, "Profile editor" );
            host.Type( "profile_0_id", "print" );
            Probe( host, "Invalid profile" );
            host.Click( "profile_0_addMapping" );
            Probe( host, "Profile mapping" );
            host.TypeColor( "profile_0_0_from", "invalid" );
            Probe( host, "Invalid RGB mapping" );
            host.Type( "profile_0_id", "" );
            Probe( host, "Empty profile identity" );

            EditorTests.SelectSection( host.Window, ConfiguratorSections.Boards );
            Probe( host, "Empty boards" );
            host.Click( "add_board_template" );
            Probe( host, "Custom board" );
            host.Type( "template_0_name", "" );
            Probe( host, "Board validation" );
            BoardGalleryTestActions.Delete( host.Window, "board-1" );
            Probe( host, "Board removal" );

            EditorTests.SelectSection( host.Window, SettingsCatalogNames.Drawing );
            Probe( host, "Drag tools and filled font list" );
            var drag = host.Window
                .GetVisualDescendants( )
                .OfType<ColorField>( )
                .First( box => box.Name?.EndsWith( ".dragColor", StringComparison.Ordinal ) == true ).HexBox;
            SettingsWindowTests.Type( drag, "invalid" );
            // The picker face echoes the user's unsaved draft, which is not interface copy.
            Assert.Equal( "invalid", drag.Text );
            _savedNames.Add( "invalid" );
            Probe( host, "Invalid drag colour" );
            var fonts = host.Find<ListEditor>( "drawing_fontCycle_list" );
            while ( !fonts.IsEmpty )
            {
                AboutWindowTests.Click( fonts.Find( ListEditor.RemoveInfix, 0 )! );
            }

            Probe( host, "Empty font list" );
            FontPopoverTests.ChooseTyped( host.Window, "drawing_fontFamily", "Missing probe font" );
            Probe( host, "Missing font" );
            EditorTests.SelectSection( host.Window, "capture" );
            Probe( host, "Paths and filenames" );
            EditorTests.SelectSection( host.Window, ConfiguratorSections.Overlay );
            var colors = host.Window
                .GetVisualDescendants( )
                .OfType<ColorField>( )
                .ToArray( );
            foreach ( var color in colors )
            {
                color.Popup.ShowAt( color );
                host.Window.UpdateLayout( );
                Probe( host, "Colour flyout shell" );
                ProbeControl( "Colour flyout " + color.Name, ( Control ) color.Popup.Content!, host.Paths.StateDirectory );
                SettingsWindowTests.Type( color.HexBox, "#12" );
                ProbeControl( "Colour validation " + color.Name, ( Control ) color.Popup.Content!, host.Paths.StateDirectory );
                color.Close( );
            }

            return Task.CompletedTask;
        } );

        Verify( );
    }

    [AvaloniaFact]
    [Trait( "Category", "WindowsKnownFailure" )]
    public async Task PresetEditorsAndConfirmationPromptsUseTheSelectedSnapshot( )
    {
        await WithWindow( host =>
        {
            Probe( host, "Seeded presets and slots" );
            host.Click( PresetsNames.PresetName( 0, PresetRow.DeleteSuffix ) );
            Probe( host, "Preset delete question" );
            host.Click( PresetsNames.PresetName( 0, PresetRow.DeleteSuffix ) + ConfirmAction.CancelSuffix );
            host.Click( PresetsNames.AddPalette );
            Probe( host, "Added palette and slot editors" );
            host.Type( PresetsNames.PaletteName( 1, PaletteCard.NameSuffix ), "" );
            host.Click( PresetsNames.PaletteName( 1, PaletteCard.DeleteSuffix ) );
            Probe( host, "Unnamed palette delete question" );
            host.Click( PresetsNames.PaletteName( 1, PaletteCard.DeleteSuffix ) + ConfirmAction.CancelSuffix );
            host.Click( PresetsNames.PaletteName( 0, PaletteCard.DeleteSuffix ) );
            Probe( host, "Named palette delete question" );
            host.Click( PresetsNames.PaletteName( 0, PaletteCard.DeleteSuffix ) + ConfirmAction.CancelSuffix );
            host.Click( PresetsNames.RestorePalettes );
            Probe( host, "Palette restore confirmation" );
            host.Click( PresetsNames.RestorePalettes + ConfirmAction.CancelSuffix );
            host.Click( PresetsNames.SlotName( 1, SlotCard.ClearSuffix ) );
            Probe( host, "Slot clear confirmation" );
            host.Click( PresetsNames.SlotName( 1, SlotCard.ClearSuffix ) + ConfirmAction.CancelSuffix );
            host.Type( PresetsNames.PresetName( 0, PresetRow.NameSuffix ), "" );
            host.Type( PresetsNames.PaletteName( 0, PaletteCard.NameSuffix ), "" );
            Probe( host, "Preset and palette validation" );
            host.Click( EditorNames.ResetPage( "presets" ) );
            Probe( host, "Preset reset question" );
            var libraries = PresetsAndDocumentsLanguageTests.InvalidLibraries( host.Library );
            foreach ( var library in libraries )
            {
                host.Styles.Update( _ => library );
                host.Window.Rebuild( );
                Probe( host, "Empty lists and invalid preset library" );
            }

            return Task.CompletedTask;
        } );

        Verify( );
    }
}
