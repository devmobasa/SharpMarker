using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using SharpMarker.Config;
using SharpMarker.Services.Styles;

namespace SharpMarker.Configurator.Tests;

public sealed partial class LanguageLayoutTests
{
    [AvaloniaTheory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task ChineseEditorsPromptsAndFooterStatesFitAtBothSizes( bool minimum )
    {
        await PresetsTestHost.Run( async host =>
        {
            SetChineseSize( host.Window, minimum );
            await CapturePresets( host, minimum );
            await CaptureProfilesAndBoards( host, minimum );
            await CaptureBindings( host, minimum );
            await CaptureFields( host, minimum );
        }, EditorLibrary( ), text: ConfiguratorTestText.ForScenario( null ) );

        await PresetsTestHost.Run( async host =>
        {
            SetChineseSize( host.Window, minimum );
            await CaptureFooterStates( host, minimum );
        }, PresetsTestHost.Seeded( ), text: ConfiguratorTestText.ForScenario( null ) );

        await PresetsTestHost.Run( async host =>
        {
            SetChineseSize( host.Window, minimum );
            host.Type( PresetsNames.PaletteName( 0, PaletteCard.NameSuffix ), "Mine" );
            host.Document.Update( config => config with { Drawing = config.Drawing with { DefaultThickness = 20 } } );
            Assert.True( host.Store.Save( host.Library with { Palettes = [host.Library.Palettes[0] with { Name = "Theirs" }] } ).Success );
            host.Click( EditorNames.Save );
            await host.UntilIdleAsync( ( ) => host.Styles.SaveConflict );
            Assert.False( host.Document.Dirty );
            await Capture( host.Window, "partial-save-footer", null, minimum );
        }, PresetsTestHost.Seeded( ), text: ConfiguratorTestText.ForScenario( null ) );
    }

    private static void SetChineseSize( Window window, bool minimum )
    {
        window.FontFamily = new( ChineseFontFixture.LatinFamily );
        window.Width = minimum ? window.MinWidth : NormalWidth;
        window.Height = minimum ? window.MinHeight : NormalHeight;
    }

    private static StyleLibrary EditorLibrary( )
    {
        var library = PresetsTestHost.Seeded( );
        var extra = library.Presets[0] with { Id = Guid.NewGuid( ), Name = "Audit" };

        return library with { Presets = library.Presets.Add( extra ) };
    }

    private async Task CapturePresets( PresetsTestHost host, bool minimum )
    {
        host.Type( PresetsNames.PaletteName( 0, PaletteCard.NameSuffix ), "Custom" );
        await Confirm( host, PresetsNames.RestorePalettes, "palette-restore", minimum );
        host.Click( PresetsNames.AddPalette );
        await Confirm( host, PresetsNames.PaletteName( 1, PaletteCard.DeleteSuffix ), "palette-delete", minimum );
        await Confirm( host, PresetsNames.PresetName( 0, PresetRow.DeleteSuffix ), "preset-delete", minimum );
        await Confirm( host, PresetsNames.SlotName( 1, SlotCard.ClearSuffix ), "slot-clear", minimum );
        host.Type( PresetsNames.PresetName( 0, PresetRow.NameSuffix ), "" );
        await CaptureEditor( host, PresetsNames.PresetName( 0, PresetRow.NameSuffix ), "preset-validation", minimum );
        host.Type( PresetsNames.PaletteName( 0, PaletteCard.NameSuffix ), "" );
        await CaptureEditor( host, PresetsNames.PaletteName( 0, PaletteCard.NameSuffix ), "palette-validation", minimum );
        await CaptureEditor( host, PresetsNames.PaletteName( 1, PaletteCard.NameSuffix ), "palette-new", minimum );
    }

    private async Task Confirm( PresetsTestHost host, string action, string name, bool minimum )
    {
        var trigger = host.Find<Button>( action );
        Assert.True( trigger.IsEnabled );
        trigger.BringIntoView( );
        host.Click( action );
        var cancel = action + ConfirmAction.CancelSuffix;
        Assert.True( host.Find<Button>( cancel ).IsEffectivelyVisible );
        await CaptureEditor( host, cancel, name, minimum );
        Assert.True( host.Find<Button>( cancel ).IsEffectivelyVisible );
        host.Click( cancel );
    }

    private async Task CaptureProfilesAndBoards( PresetsTestHost host, bool minimum )
    {
        EditorTests.SelectSection( host.Window, "renderProfiles" );
        host.Click( "profile_add" );
        host.Click( "profile_0_addMapping" );
        await CaptureEditor( host, "profile_0_0_from", "profile-mapping", minimum );
        host.TypeColor( "profile_0_0_from", "invalid" );
        await CaptureEditor( host, "profile_0_0_from", "profile-validation", minimum );
        host.Type( "profile_0_id", "" );
        await CaptureEditor( host, "profile_0_id", "profile-identity", minimum );
        EditorTests.SelectSection( host.Window, ConfiguratorSections.Boards );
        host.Click( "add_board_template" );
        await CaptureEditor( host, "template_0_name", "board-editor", minimum );
        host.Type( "template_0_name", "" );
        await CaptureEditor( host, "template_0_name", "board-validation", minimum );
        BoardGalleryTestActions.Delete( host.Window, "board-1" );
        await Capture( host.Window, "board-removal", null, minimum );
    }

    private async Task CaptureBindings( PresetsTestHost host, bool minimum )
    {
        EditorTests.SelectSection( host.Window, ConfiguratorSections.Keybindings );
        var edit = KeybindingNames.Of( KeybindingNames.EditText, CommandIds.ToolPen );
        host.Find<Control>( edit ).BringIntoView( );
        host.Click( edit );
        var editor = KeybindingNames.Of( KeybindingNames.TextEditor, CommandIds.ToolPen );
        await CaptureEditor( host, editor, "shortcut-editor", minimum );
        host.Type( editor, "NotAKey" );
        await CaptureEditor( host, editor, "shortcut-invalid", minimum );
        host.Type( editor, "Ctrl+K" );
        host.Click( KeybindingNames.Of( KeybindingNames.TextApply, CommandIds.ToolPen ) );
        await CaptureEditor( host, KeybindingNames.Of( KeybindingNames.ConflictPanel, CommandIds.ToolPen ), "shortcut-conflict", minimum );
        host.Click( KeybindingNames.Of( KeybindingNames.ConflictCancel, CommandIds.ToolPen ) );
        host.Click( KeybindingNames.Find );
        await Capture( host.Window, "shortcut-find", null, minimum );
        await CaptureBindingReset( host, minimum );
    }

    private async Task CaptureBindingReset( PresetsTestHost host, bool minimum )
    {
        host.Click( KeybindingNames.Of( KeybindingNames.Add, CommandIds.ToolPen ) );
        await Capture( host.Window, "shortcut-recorder", null, minimum );
        host.Click( KeybindingNames.ResetShown );
        Assert.True( host.Find<Button>( KeybindingNames.ResetConfirm ).IsEffectivelyVisible );
        await CaptureEditor( host, KeybindingNames.ResetConfirm, "shortcut-reset", minimum );
        host.Click( KeybindingNames.ResetCancel );
    }

    private async Task CaptureFields( PresetsTestHost host, bool minimum )
    {
        EditorTests.SelectSection( host.Window, SettingsCatalogNames.Drawing );
        var font = FontPopoverTests.Field( host.Window, "drawing_fontFamily" );
        font.Button.BringIntoView( );
        FontPopoverTests.Open( font );
        await Capture( host.Window, "font-picker", null, minimum );
        font.Popup.Hide( );
        host.Document.Update( config => config with { Drawing = config.Drawing with { FontCycle = ["Sans", "Missing Face", "Serif"] } } );
        host.Window.Rebuild( );
        EditorTests.SelectSection( host.Window, SettingsCatalogNames.Drawing );
        await CapturePageScroll( host.Window, "font-cycle", minimum );
        var color = host.Window.GetVisualDescendants( ).OfType<ColorField>( )
            .First( box => box.Name?.EndsWith( ".dragColor", StringComparison.Ordinal ) == true );
        color.BringIntoView( );
        host.Window.UpdateLayout( );
        color.Popup.ShowAt( color );
        Assert.True( color.HexBox.Focus( ) );
        SettingsWindowTests.Type( color.HexBox, "invalid" );
        await Capture( host.Window, "drag-validation", null, minimum );
        color.Close( );
        EditorTests.SelectSection( host.Window, ConfiguratorSections.Overlay );
        var field = host.Window.GetVisualDescendants( ).OfType<ColorField>( ).First( );
        field.BringIntoView( );
        field.Popup.ShowAt( field );
        await Capture( host.Window, "color-flyout", null, minimum );
        Assert.True( field.HexBox.Focus( ) );
        SettingsWindowTests.Type( field.HexBox, "#12" );
        Assert.Equal( "#12", field.HexBox.Text );
        var panel = Assert.IsAssignableFrom<Control>( field.Popup.Content );
        var message = AboutWindowTests.Find<TextBlock>( panel, field.Name + ColorField.MessageSuffix );
        Assert.Equal( "使用 #rrggbb 或 #rrggbbaa。", message.Text );
        await Capture( host.Window, "color-flyout-invalid", null, minimum );
        field.Close( );
        EditorTests.SelectSection( host.Window, "pdf" );
        var choice = host.Find<ComboBox>( "pdf_fit" );
        choice.BringIntoView( );
        choice.IsDropDownOpen = true;
        await Capture( host.Window, "choice-open", null, minimum );
        choice.IsDropDownOpen = false;
        EditorTests.SelectSection( host.Window, "capture" );
        await Capture( host.Window, "path-editors", null, minimum );
        host.Document.Update( config => config with { Capture = config.Capture with { Enabled = false } } );
        host.Window.Rebuild( );
        host.Click( EditorNames.ResetPage( "capture" ) );
        var cancel = EditorNames.ResetPage( "capture" ) + ResetPrompt.CancelSuffix;
        Assert.True( host.Find<Button>( cancel ).IsEffectivelyVisible );
        await CaptureEditor( host, cancel, "reset-page", minimum );
        host.Click( cancel );
        host.Click( EditorNames.ResetAll );
        Assert.True( host.Find<Button>( EditorNames.ResetAll + ResetPrompt.CancelSuffix ).IsEffectivelyVisible );
        await Capture( host.Window, "reset-all", null, minimum );
    }

    private async Task CaptureFooterStates( PresetsTestHost host, bool minimum )
    {
        host.Document.Update( config => config with { Drawing = config.Drawing with { DefaultThickness = 20 } } );
        host.Window.Rebuild( );
        Assert.True( host.Showing( EditorNames.Save ) );
        await Capture( host.Window, "dirty-footer", null, minimum );
        host.Window.Close( );
        await Capture( host.Window, "close-prompt", null, minimum );
        host.Click( EditorNames.ContinueEditing );
        Assert.True( await host.Document.SaveAsync( ) );
        host.Window.Rebuild( );
        await Capture( host.Window, "saved-footer", null, minimum );
        host.Document.Update( config => config with { Drawing = config.Drawing with { DefaultThickness = 24 } } );
        Assert.True( new ConfigurationStore( host.Paths ).Save( new AppConfig { Drawing = new( ) { DefaultThickness = 12 } } ).Success );
        Assert.False( await host.Document.SaveAsync( ) );
        host.Window.Rebuild( );
        await Capture( host.Window, "conflict-footer", null, minimum );
        host.Window.Close( );
        await Capture( host.Window, "conflict-close", null, minimum );
        host.Click( EditorNames.ContinueEditing );
        await host.Document.ReloadAsync( discard: true );
        var blocked = host.Document.WritePath;
        File.Delete( blocked );
        Directory.CreateDirectory( blocked );
        try
        {
            host.Document.Update( config => config with { Drawing = config.Drawing with { DefaultThickness = 30 } } );
            Assert.False( await host.Document.SaveAsync( ) );
            host.Window.Rebuild( );
            await Capture( host.Window, "failure-footer", null, minimum );
        }
        finally
        {
            Directory.Delete( blocked );
        }

        File.WriteAllText( blocked, "{" );
        await host.Document.ReloadAsync( discard: true );
        Assert.True( host.Document.BrokenFile );
        host.Window.Rebuild( );
        await Capture( host.Window, "broken-config-footer", null, minimum );
        File.WriteAllText( host.Paths.Styles, "{" );
        await host.Styles.ReloadAsync( discard: true );
        Assert.True( host.Styles.BrokenFile );
        host.Window.Rebuild( );
        await Capture( host.Window, "broken-files-footer", null, minimum );
    }

    private async Task CaptureEditor( PresetsTestHost host, string control, string name, bool minimum )
    {
        host.Window.UpdateLayout( );
        await AboutWindowTests.Settle( );
        var target = host.Find<Control>( control );
        Assert.True( target.IsEffectivelyVisible );
        target.BringIntoView( );
        host.Window.UpdateLayout( );
        await AboutWindowTests.Settle( );
        await Capture( host.Window, name, null, minimum );
    }
}
