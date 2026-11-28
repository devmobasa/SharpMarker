using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media.Imaging;
using Avalonia.VisualTree;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

/// <summary>
/// Renders the states the Configurator polish changed, with Skia at 1x. With <c>WAYSCRIBER_SCREENSHOT_OUTPUT</c> set, each frame is
/// also saved there as a PNG for review.
/// </summary>
public sealed class PolishScreenshotTests
{
    [AvaloniaFact]
    public async Task TheHaloChoiceShowsOffAsACaption( )
    {
        await Shoot( "polish-choice-closed", async window =>
        {
            EditorTests.SelectSection( window, SettingsCatalogNames.Drawing );
            await Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task TheOpenChoiceListShowsCaptions( )
    {
        await Shoot( "polish-choice-open", async window =>
        {
            EditorTests.SelectSection( window, "pdf" );
            AboutWindowTests.Find<ComboBox>( window, FieldNames.Of( SettingNames.Pdf, "fit" ) ).IsDropDownOpen = true;
            await Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task ASearchJumpHighlightsTheRow( )
    {
        await Shoot( "polish-highlight", async window =>
        {
            var box = AboutWindowTests.Find<TextBox>( window, EditorNames.SettingsSearch );
            box.Focus( );
            SettingsWindowTests.Type( box, "halo" );
            window.UpdateLayout( );
            window.KeyPress( Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null );
            await Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task RecordingShowsTheHintBesideTheLivePreview( )
    {
        await Shoot( "polish-recording-hint", async window =>
        {
            EditorTests.SelectSection( window, ConfiguratorSections.Keybindings );
            AboutWindowTests.Find<Border>( window, KeybindingNames.Of( KeybindingNames.Row, CommandIds.ToolPen ) ).BringIntoView( );
            AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, KeybindingNames.Of( KeybindingNames.Add, CommandIds.ToolPen ) ) );
            window.KeyPress( Key.LeftCtrl, RawInputModifiers.Control, PhysicalKey.ControlLeft, null );
            window.KeyPress( Key.LeftShift, RawInputModifiers.Control | RawInputModifiers.Shift, PhysicalKey.ShiftLeft, null );
            AboutWindowTests.Find<Border>( window, KeybindingNames.Of( KeybindingNames.Row, CommandIds.ToolPen ) ).BringIntoView( );
            await Task.CompletedTask;
        } );
    }

    /// <summary>The Overlay page opens on its first tab: when it opens, the settings for several monitors and the monitors' roles.</summary>
    [AvaloniaFact]
    public async Task TheOverlayPageOpensOnItsFirstTab( )
    {
        await Shoot( "polish-overlay-tabs", async window =>
        {
            EditorTests.SelectSection( window, ConfiguratorSections.Overlay );
            await Task.CompletedTask;
        } );
    }

    /// <summary>The Status & badges tab, with a changed setting counted on it and the status bar's look folded away.</summary>
    [AvaloniaFact]
    public async Task TheStatusTabCountsItsChangesAndFoldsTheLook( )
    {
        await Shoot( "polish-overlay-status", async window =>
        {
            EditorTests.SelectSection( window, ConfiguratorSections.Overlay );
            var status = GeneratedSettingsPage.TabName( ConfiguratorSections.Overlay, SettingsTabNames.Status );
            AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, status ) );
            AboutWindowTests.Find<CheckBox>( window, FieldNames.Of( ConfiguratorSections.Overlay, "showFloatingBadge" ) ).IsChecked = false;
            await Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task TheSidebarFitsAt960By720( )
    {
        await Shoot( "polish-sidebar", async window =>
        {
            EditorTests.SelectSection( window, ConfiguratorSections.Boards );
            await Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task PaletteChipsShowTheirButtonsOnlyOnHoverOrFocus( )
    {
        await PresetsTestHost.Run( async host =>
        {
            var hovered = host.Find<ColorField>( PresetsNames.PaletteColor( 0, 1 ) ).TranslatePoint( new Point( 4, 4 ), host.Window )!.Value;
            host.Window.MouseMove( hovered );
            host.Find<Button>( PresetsNames.PaletteTool( 0, PaletteCard.RemoveInfix, 3 ) ).Focus( NavigationMethod.Tab );
            await Capture( host.Window, "polish-chips" );
        } );

        await PresetsTestHost.Run( async host => await Capture( host.Window, "polish-chips-rest" ) );
    }

    [AvaloniaFact]
    public async Task FocusRingsShowOnTheKeybindingChipButtons( )
    {
        await Shoot( "polish-focus-chip-remove", async window =>
        {
            EditorTests.SelectSection( window, ConfiguratorSections.Keybindings );
            AboutWindowTests.Find<Border>( window, KeybindingNames.Of( KeybindingNames.Row, CommandIds.ToolPen ) ).BringIntoView( );
            await AboutWindowTests.Settle( );
            AboutWindowTests.Find<Button>( window, KeybindingNames.Of( KeybindingNames.RemoveChip, CommandIds.ToolPen, 0 ) ).Focus( NavigationMethod.Tab );
            await AboutWindowTests.Settle( );
            await Task.CompletedTask;
        } );

        await Shoot( "polish-focus-add", async window =>
        {
            EditorTests.SelectSection( window, ConfiguratorSections.Keybindings );
            AboutWindowTests.Find<Border>( window, KeybindingNames.Of( KeybindingNames.Row, CommandIds.ToolPen ) ).BringIntoView( );
            await AboutWindowTests.Settle( );
            AboutWindowTests.Find<Button>( window, KeybindingNames.Of( KeybindingNames.Add, CommandIds.ToolPen ) ).Focus( NavigationMethod.Tab );
            await Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task TheNumberSpinnerKeepsTheFieldsRoundedRightEdge( )
    {
        await Shoot( "polish-spinner", async window =>
        {
            EditorTests.SelectSection( window, SettingsCatalogNames.Drawing );
            await Task.CompletedTask;
        } );
    }

    private static async Task Shoot( string name, Func<EditorWindow, Task> arrange )
    {
        await SettingsWindowTests.With( async ( window, _, _ ) =>
        {
            await arrange( window );
            await Capture( window, name );
        } );
    }

    private static async Task Capture( Window window, string name )
    {
        window.UpdateLayout( );
        await AboutWindowTests.Settle( );
        AvaloniaHeadlessPlatform.ForceRenderTimerTick( 3 );
        using var frame = window.CaptureRenderedFrame( )!;

        Save( frame, name );
    }

    private static void Save( Bitmap frame, string name )
    {
        if ( Environment.GetEnvironmentVariable( "WAYSCRIBER_SCREENSHOT_OUTPUT" ) is not { Length: > 0 } folder )
        {
            return;
        }

        Directory.CreateDirectory( folder );
        frame.Save( Path.Combine( folder, name + "-1x.png" ), PngBitmapEncoderOptions.Default );
    }
}
