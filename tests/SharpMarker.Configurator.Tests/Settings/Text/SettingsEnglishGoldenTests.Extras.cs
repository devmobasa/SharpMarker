using System.Text;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

public sealed partial class SettingsEnglishGoldenTests
{
    [AvaloniaFact]
    [System.Runtime.Versioning.SupportedOSPlatform( "linux" )]
    [Trait( "Category", "Linux" )]
    public async Task AdditionalSettingsEnglishRemainsUnchanged( )
    {
        var rows = new StringBuilder( );
        await ExtraEditors( rows );
        await ExtraPresets( rows );
        await ExtraBindings( rows );
        await ExtraBackground( rows );
        await ExtraPickerStates( rows );
        Verify( rows.ToString( ) );
    }

    private static async Task ExtraEditors( StringBuilder rows )
    {
        await SettingsWindowTests.With( async ( window, document, paths ) =>
        {
            EditorTests.SelectSection( window, "renderProfiles" );
            ClickExtra( window, "profile_add" );
            ClickExtra( window, "profile_0_addMapping" );
            ExtraPage( rows, "Profile mapping", window, paths );
            SettingsWindowTests.Type( AboutWindowTests.Find<ColorField>( window, "profile_0_0_from" ).HexBox, "invalid" );
            ExtraPage( rows, "Invalid RGB mapping", window, paths );
            SettingsWindowTests.Type( AboutWindowTests.Find<TextBox>( window, "profile_0_id" ), "" );
            ExtraPage( rows, "Empty profile identity", window, paths );

            EditorTests.SelectSection( window, ConfiguratorSections.Boards );
            ClickExtra( window, "add_board_template" );
            ExtraPage( rows, "Custom board", window, paths );
            var name = window.GetVisualDescendants( ).OfType<TextBox>( ).Last( box => box.Name?.EndsWith( "_name", StringComparison.Ordinal ) == true );
            SettingsWindowTests.Type( name, "" );
            ExtraPage( rows, "Board validation", window, paths );
            BoardGalleryTestActions.Delete( window, "board-1" );
            ExtraPage( rows, "Board removal", window, paths );

            EditorTests.SelectSection( window, SettingsCatalogNames.Drawing );
            ExtraPage( rows, "Drag tools and font list", window, paths );
            foreach ( var color in window.GetVisualDescendants( ).OfType<ColorField>( )
                         .Where( box => box.Name?.EndsWith( ".dragColor", StringComparison.Ordinal ) == true ).Select( field => field.HexBox ).Take( 1 ) )
            {
                SettingsWindowTests.Type( color, "invalid" );
                ExtraPage( rows, "Invalid drag colour", window, paths );
            }

            EditorTests.SelectSection( window, SettingsCatalogNames.Toolbar );
            ExtraPage( rows, "Toolbar layouts and items", window, paths );
            EditorTests.SelectSection( window, "capture" );
            ExtraPage( rows, "Path editors", window, paths );
            EditorTests.SelectSection( window, ConfiguratorSections.Overlay );
            EditorTests.OpenSetting( window, ConfiguratorSections.Overlay, StatusBarNames.BackgroundKey );
            foreach ( var field in window.GetVisualDescendants( ).OfType<ColorField>( ).ToArray( ) )
            {
                EditorTests.OpenSetting( window, ConfiguratorSections.Overlay, field.Name![(ConfiguratorSections.Overlay.Length + 1)..] );
                PageScroll.BringIntoView( field );
                field.Popup.ShowAt( field );
                window.UpdateLayout( );
                await AboutWindowTests.Settle( );
                ExtraControl( rows, "Colour flyout " + field.Name, ( Control ) field.Popup.Content!, paths.StateDirectory );
                SettingsWindowTests.Type( field.HexBox, "#12" );
                ExtraControl( rows, "Colour validation " + field.Name, ( Control ) field.Popup.Content!, paths.StateDirectory );
                field.Close( );
            }

            // The document is edited behind the window, so the rebuild after it shows the unsaved edit; pages are built only when they show, so no
            // other page's rebuild refreshes the status by the way. Capture it after the rebuild's queued updates have finished.
            document.Update( _ => new AppConfig( ) );
            document.Update( config => config with { Drawing = config.Drawing with { DefaultThickness = 19 } } );
            window.Rebuild( );
            await AboutWindowTests.Settle( );
            Assert.True( document.Dirty );

            ClickExtra( window, EditorNames.ResetAll );
            Capture( rows, "All-settings reset confirmation", window, paths.StateDirectory );
            await Task.CompletedTask;
        } );
    }

    private static async Task ExtraPresets( StringBuilder rows )
    {
        await PresetsTestHost.Run( async host =>
        {
            host.Click( PresetsNames.AddPalette );
            ExtraPage( rows, "Added palette and slot editors", host.Window, host.Paths );
            host.Click( PresetsNames.PaletteName( 0, PaletteCard.DeleteSuffix ) );
            ExtraPage( rows, "Palette delete confirmation", host.Window, host.Paths );
            host.Click( PresetsNames.PaletteName( 0, PaletteCard.DeleteSuffix ) + ConfirmAction.CancelSuffix );
            host.Click( PresetsNames.RestorePalettes );
            ExtraPage( rows, "Palette restore confirmation", host.Window, host.Paths );
            host.Click( PresetsNames.RestorePalettes + ConfirmAction.CancelSuffix );
            host.Click( PresetsNames.SlotName( 1, SlotCard.ClearSuffix ) );
            ExtraPage( rows, "Slot clear confirmation", host.Window, host.Paths );
            host.Click( PresetsNames.SlotName( 1, SlotCard.ClearSuffix ) + ConfirmAction.CancelSuffix );
            host.Type( PresetsNames.PresetName( 0, PresetRow.NameSuffix ), "" );
            ExtraPage( rows, "Preset name validation", host.Window, host.Paths );
            host.Type( PresetsNames.PaletteName( 0, PaletteCard.NameSuffix ), "" );
            ExtraPage( rows, "Palette name validation and footer", host.Window, host.Paths );
            await Task.CompletedTask;
        }, PresetsTestHost.Seeded( ) );
    }

    private static async Task ExtraBindings( StringBuilder rows )
    {
        await KeybindingsPageTests.Run( async host =>
        {
            host.Click( KeybindingNames.Of( KeybindingNames.Chip, CommandIds.ToolPen, 0 ) );
            ExtraControl( rows, "Key recording", host.Find<Border>( KeybindingNames.Of( KeybindingNames.Row, CommandIds.ToolPen ) ), "" );
            host.Press( Key.LeftCtrl, RawInputModifiers.Control, PhysicalKey.ControlLeft );
            ExtraControl( rows, "Held modifier preview", host.Find<Border>( KeybindingNames.Of( KeybindingNames.Row, CommandIds.ToolPen ) ), "" );
            host.Press( Key.K, RawInputModifiers.Control, PhysicalKey.K );
            host.Release( Key.K, RawInputModifiers.Control, PhysicalKey.K );
            ExtraControl( rows, "Replace or swap conflict", host.Find<Border>( KeybindingNames.Of( KeybindingNames.ConflictPanel, CommandIds.ToolPen ) ), "" );
            host.Click( KeybindingNames.Of( KeybindingNames.ConflictCancel, CommandIds.ToolPen ) );
            host.Click( KeybindingNames.Find );
            ExtraControl( rows, "Find by shortcut prompt", ( Control ) host.Window.Content!, "" );
            await Task.CompletedTask;
        } );
    }

    private static void ClickExtra( Window window, string name ) => AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, name ) );

    /// <summary>
    /// The page as a scenario left it. A page in tabs is read a tab at a time into one capture, so the scenario covers the whole page as it
    /// did before the page had tabs.
    /// </summary>
    private static void ExtraPage( StringBuilder rows, string scope, Window window, AppPaths paths )
    {
        PrepareFrame( window );
        var page = AboutWindowTests.Find<ScrollViewer>( window, EditorNames.SettingsPage );
        var section = EditorTests.Sections( window ).SelectedItem is ListBoxItem { Tag: string shown } ? shown : "";
        var values = new HashSet<string>( StringComparer.Ordinal );
        EditorTests.ForEachTab( window, section, _ => AddValues( values, ( Control ) page.Content! ) );

        WriteValues( rows, scope, values, paths.StateDirectory );
    }

    internal static void ExtraControl( StringBuilder rows, string scope, Control root, string path )
    {
        var values = new HashSet<string>( StringComparer.Ordinal );
        AddValues( values, root );

        WriteValues( rows, scope, values, path );
    }

    /// <summary>The texts, captions, placeholders, tooltips and accessible names that show in a control and below it.</summary>
    private static void AddValues( HashSet<string> values, Control root )
    {
        foreach ( var control in root.GetSelfAndVisualDescendants( ).OfType<Control>( ).Where( control => control.IsEffectivelyVisible ) )
        {
            Add( values, "Text", CaptureText( control ) );
            Add( values, "Content", control is ContentControl { Content: string text } ? text : null );
            Add( values, "Placeholder", control is TextBox box ? box.PlaceholderText : null );
            Add( values, "Tooltip", ToolTip.GetTip( control ) as string );
            Add( values, "Name", AutomationProperties.GetName( control ) );
            Add( values, "Help", AutomationProperties.GetHelpText( control ) );
        }
    }

    private static void WriteValues( StringBuilder rows, string scope, HashSet<string> values, string path )
    {
        foreach ( var value in values.Order( StringComparer.Ordinal ) )
        {
            var normalized = path.Length == 0 ? value : value.Replace( path, "<config>", StringComparison.Ordinal );
            rows.Append( (scope + " | " + normalized).TrimEnd( ) + '\n' );
        }
    }
}
