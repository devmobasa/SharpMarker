using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

/// <summary>A search result for a setting with a structured control opens its page, focuses the control's focusable part and highlights the row.</summary>
public sealed class ControlSearchRevealTests
{
    [AvaloniaTheory]
    [InlineData( "screenshot directory", "capture", "screenshotDirectory" )]
    [InlineData( "session file", SettingNames.Session, "path" )]
    [InlineData( "font family for new text", SettingsCatalogNames.Drawing, "fontFamily" )]
    [InlineData( "next previous font", SettingsCatalogNames.Drawing, "fontCycle" )]
    [InlineData( "pen smoothing", SettingsCatalogNames.Drawing, "smoothingPasses" )]
    [InlineData( "recognizes shapes", SettingsCatalogNames.Drawing, "recognitionSensitivity" )]
    [InlineData( "horizontal position", ToolbarLayoutSettings.Section, "positionX" )]
    [InlineData( "vertical position", ToolbarLayoutSettings.Section, "positionY" )]
    [InlineData( "visible items", ToolbarLayoutSettings.Section, "hiddenItems" )]
    [InlineData( "tool order", ToolbarLayoutSettings.Section, "itemOrder" )]
    [InlineData( "statusBarPosition", ConfiguratorSections.Overlay, StatusBarNames.PositionKey )]
    [InlineData( "floating badge position", ConfiguratorSections.Overlay, "floatingBadgePosition" )]
    [InlineData( "row of chips sits", ConfiguratorSections.InputHud, "position" )]
    [InlineData( "Pen feel controls", SettingsCatalogNames.Toolbar, "strokeControls" )]
    [InlineData( "Shapes per page", SettingNames.Session, "maxShapesPerPage" )]
    public async Task TheResultFocusesTheControlAndHighlightsItsRow( string query, string section, string key )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            document.Update( config => config with
            {
                Toolbar = config.Toolbar with { HiddenItems = [CommandIds.ToolPen], ItemOrder = ["tool.text"] }
            } );

            window.Rebuild( );
            var box = AboutWindowTests.Find<TextBox>( window, EditorNames.SettingsSearch );
            box.Focus( );
            SettingsWindowTests.Type( box, query );
            window.UpdateLayout( );

            window.KeyPress( Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null );
            window.UpdateLayout( );

            var expected = FieldNames.Of( section, key );
            var focused = window.FocusManager!.GetFocusedElement( ) as Control;

            // An editable box focuses its inner text box; the control the setting names holds it.
            Assert.Contains( focused!.GetSelfAndVisualAncestors( ).OfType<Control>( ), control => control.Name == expected );
            var row = focused!
                .GetVisualAncestors( )
                .OfType<Border>( )
                .First( border => border.Name is null && RowSpotlight.IsShown( border ) );

            Assert.True( RowSpotlight.IsShown( row ) );
            await Task.CompletedTask;
        } );
    }

    [AvaloniaTheory]
    [InlineData( false, "Saved undo depth" )]
    [InlineData( true, "Saved undo depth" )]
    [InlineData( true, "保存的撤销深度" )]
    public async Task SavedUndoDepthSearchFocusesAndHighlightsTheInactiveRowWithoutChangingTheDraft( bool chinese, string query )
    {
        var text = chinese ? ConfiguratorTestText.ForScenario( null ) : ConfiguratorText.English;
        await SettingsWindowTests.WithText( text, async ( window, document, _ ) =>
        {
            var box = AboutWindowTests.Find<TextBox>( window, EditorNames.SettingsSearch );
            box.Focus( );
            SettingsWindowTests.Type( box, query );
            window.UpdateLayout( );
            window.KeyPress( Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null );
            window.UpdateLayout( );

            var name = FieldNames.Of( SettingNames.Session, "maxPersistedUndoDepth" );
            var number = AboutWindowTests.Find<NumericUpDown>( window, name );
            var follow = AboutWindowTests.Find<CheckBox>( window, name + "_runtime" );
            var row = Assert.IsType<Border>( window.FocusManager!.GetFocusedElement( ) );
            Assert.True( RowSpotlight.IsShown( row ) );
            Assert.Contains( number, row.GetVisualDescendants( ) );
            Assert.Contains( follow, row.GetVisualDescendants( ) );
            Assert.False( number.IsEnabled );
            Assert.Null( document.Config.Session.MaxPersistedUndoDepth );
            Assert.False( document.Dirty );

            await Task.CompletedTask;
        } );
    }
}
