using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

public sealed partial class SettingsWindowTests
{
    [AvaloniaTheory]
    [InlineData( false, "Save & Apply All Changes", "Saved config.json.", "en" )]
    [InlineData( true, "保存并应用所有更改", "已保存 config.json。", "zh-CN" )]
    public async Task SavingAllChangesIdentifiesTheSavedFileWhenThePaletteConflicts( bool chinese, string caption, string saved, string language )
    {
        var text = chinese ? ConfiguratorLanguage.Resolve( UiLanguageNames.SimplifiedChinese ) : ConfiguratorText.English;
        await PresetsTestHost.Run( async host =>
        {
            var pen = new CommandId( CommandIds.ToolPen );
            EditorTests.SelectSection( host.Window, ConfiguratorSections.Keybindings );
            host.Document.Update( config => config with { Keybindings = config.Keybindings.SetItem( pen, ["Ctrl+Alt+9"] ) } );
            EditorTests.SelectSection( host.Window, ConfiguratorSections.Presets );
            host.Type( PresetsNames.PaletteName( 0, PaletteCard.NameSuffix ), "Draft palette" );
            Assert.True( host.Store.Save( host.Library with { Palettes = [host.Library.Palettes[0] with { Name = "External palette" }] } ).Success );

            host.Click( EditorNames.Save );
            await host.UntilIdleAsync( ( ) => host.Styles.SaveConflict );

            Assert.Contains( saved, host.Text( EditorNames.SaveDetail ) );
            Assert.Equal( caption, host.Find<Button>( EditorNames.Save ).Content );
            Assert.Equal( ["Ctrl+Alt+9"], new ConfigurationStore( host.Paths ).Load( ).Config.Keybindings[pen] );
            Assert.Equal( "Draft palette", host.Library.Palettes[0].Name );
            Assert.Equal( "External palette", host.Store.Load( ).Value!.Palettes[0].Name );

            await ScreenshotScales.CaptureAll( host.Window, $"colour-partial-save-{language}" );

            EditorTests.SelectSection( host.Window, ToggleShortcut.Section );
            host.Type( FieldNames.Of( ToggleShortcut.Section, ToggleShortcut.Key ), "Super+XF86Clear" );
            await AboutWindowTests.Settle( );

            var detail = host.Text( EditorNames.SaveDetail );
            Assert.False( host.Find<Button>( EditorNames.Save ).IsEnabled );
            Assert.Contains( text.Editor.FixToSave( text.Background.ShortcutInvalid, 0 ), detail );
            Assert.Contains( text.Editor.StylesLabel, detail );
            Assert.Contains( saved, detail );

            await ScreenshotScales.CaptureAll( host.Window, $"colour-partial-save-invalid-shortcut-{language}" );
        }, PresetsTestHost.Seeded( ), text: text );
    }

    [AvaloniaFact]
    public async Task RevertAsksBeforeDiscardingBothTheShortcutAndPaletteDrafts( )
    {
        await PresetsTestHost.Run( async host =>
        {
            var pen = new CommandId( CommandIds.ToolPen );
            var paletteName = PresetsNames.PaletteName( 0, PaletteCard.NameSuffix );
            EditorTests.SelectSection( host.Window, ConfiguratorSections.Keybindings );
            host.Document.Update( config => config with { Keybindings = config.Keybindings.SetItem( pen, ["Ctrl+Alt+9"] ) } );
            EditorTests.SelectSection( host.Window, ConfiguratorSections.Presets );
            host.Type( paletteName, "Draft palette" );

            host.Click( EditorNames.Discard );

            Assert.Equal( "Revert all unsaved Settings changes?", host.Text( EditorNames.Discard + ConfirmAction.QuestionSuffix ) );
            Assert.True( host.Find<Button>( EditorNames.Discard + ConfirmAction.CancelSuffix ).IsFocused );

            host.Click( EditorNames.Discard + ConfirmAction.CancelSuffix );

            Assert.False( host.Showing( EditorNames.Discard + ConfirmAction.QuestionSuffix ) );
            Assert.Equal( ["Ctrl+Alt+9"], host.Document.Config.Keybindings[pen] );
            Assert.Equal( "Draft palette", host.Library.Palettes[0].Name );

            host.Click( EditorNames.Discard );
            host.Click( EditorNames.Discard + ConfirmAction.ConfirmSuffix );
            await host.UntilIdleAsync( ( ) => !host.Showing( EditorNames.Discard ) );

            Assert.DoesNotContain( pen, host.Document.Config.Keybindings.Keys );
            Assert.Equal( "Wayscriber", host.Library.Palettes[0].Name );
        }, PresetsTestHost.Seeded( ) );
    }

    [AvaloniaFact]
    public async Task ColourEditsCanRevertAndSaveThroughTheExistingSaveBar( )
    {
        await With( async ( window, document, paths ) =>
        {
            var apply = AboutWindowTests.Find<Button>( window, EditorNames.Save );
            var revert = AboutWindowTests.Find<Button>( window, EditorNames.Discard );

            AboutWindowTests.SelectRadio( window, "profile_pick_print" );
            Assert.Equal( "Save & Apply All Changes", apply.Content );
            Assert.Equal( "Revert", revert.Content );
            Assert.True( document.Dirty );
            Assert.Null( document.SavedConfig.RenderProfiles.Active );
            AboutWindowTests.Click( revert );
            AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, EditorNames.Discard + ConfirmAction.ConfirmSuffix ) );
            await Until( ( ) => !revert.IsVisible );

            Assert.Null( document.Config.RenderProfiles.Active );
            Assert.True( AboutWindowTests.Find<RadioButton>( window, "profile_pick_normal" ).IsChecked );
            AboutWindowTests.SelectRadio( window, "profile_pick_high-contrast" );
            AboutWindowTests.Click( apply );
            await Until( ( ) => !apply.IsVisible );

            Assert.Equal( RenderProfileNames.HighContrast, new ConfigurationStore( paths ).Load( ).Config.RenderProfiles.Active );
        }, section: RenderProfileNames.Section );
    }
}
