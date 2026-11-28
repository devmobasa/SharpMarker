using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

/// <summary>
/// A card names the switch its rows need once: not at all when the switch is a row of the card, and otherwise on its first row that needs
/// it. The status bar's card says once that the overlay's own choices last until the setting changes.
/// </summary>
public sealed class PrerequisiteNoteTests
{
    private static bool IsNoteShown( Window window, string section, string key ) =>
        AboutWindowTests.Find<TextBlock>( window, FieldNames.Of( section, key ) + StructureNames.NoteSuffix ).IsEffectivelyVisible;

    /// <summary>The Toolbar's Enabled switch heads its Appearance card, so none of the rows below it repeats that they need it.</summary>
    [AvaloniaFact]
    public async Task RowsBelowTheirOwnCardsSwitchNameItNowhere( )
    {
        await SettingsWindowTests.With( async ( window, _, _ ) =>
        {
            EditorTests.SelectSection( window, SettingsCatalogNames.Toolbar );

            Assert.False( IsNoteShown( window, SettingsCatalogNames.Toolbar, "layout" ) );
            Assert.False( IsNoteShown( window, SettingsCatalogNames.Toolbar, "idleFade" ) );

            EditorTests.OpenSetting( window, ConfiguratorSections.Overlay, "showStatusBoard" );

            Assert.False( IsNoteShown( window, ConfiguratorSections.Overlay, "showStatusBoard" ) );
            Assert.False( IsNoteShown( window, ConfiguratorSections.Overlay, "floatingBadgePosition" ) );

            await Task.CompletedTask;
        } );
    }

    /// <summary>A card whose switch is on another card names it on its first row only.</summary>
    [AvaloniaFact]
    public async Task ACardNeedingAnotherCardsSwitchNamesItOnItsFirstRow( )
    {
        await SettingsWindowTests.With( async ( window, _, _ ) =>
        {
            EditorTests.OpenSetting( window, SettingsCatalogNames.Toolbar, ToolbarLayoutSettings.ItemsKey );

            Assert.True( IsNoteShown( window, SettingsCatalogNames.Toolbar, ToolbarLayoutSettings.ItemsKey ) );
            Assert.False( IsNoteShown( window, SettingsCatalogNames.Toolbar, "itemOrder" ) );

            EditorTests.OpenSetting( window, ConfiguratorSections.Overlay, StatusBarNames.PositionKey );

            Assert.True( IsNoteShown( window, ConfiguratorSections.Overlay, StatusBarNames.PositionKey ) );
            Assert.False( IsNoteShown( window, ConfiguratorSections.Overlay, StatusBarNames.PaddingKey ) );

            await Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task TheStatusBarCardSaysOnceThatOverlayChoicesLast( )
    {
        await SettingsWindowTests.With( async ( window, _, _ ) =>
        {
            EditorTests.OpenSetting( window, ConfiguratorSections.Overlay, "showStatusBoard" );

            var notes = window
                .GetVisualDescendants( )
                .OfType<TextBlock>( )
                .Where( block => block.IsEffectivelyVisible && block.Text == ConfiguratorText.English.Structure.StatusChoices );

            var board = SettingsCatalog.Setting( ConfiguratorSections.Overlay, "showStatusBoard", ConfiguratorText.English );
            Assert.Single( notes );
            Assert.Equal( "The board's name.", board.Description );

            await Task.CompletedTask;
        } );
    }
}
