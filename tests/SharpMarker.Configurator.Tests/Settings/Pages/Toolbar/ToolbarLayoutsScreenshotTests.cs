using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

/// <summary>
/// Renders the Toolbar page's two grids, at 1x and 2x with <see cref="ScreenshotScales" />. With <c>WAYSCRIBER_SCREENSHOT_OUTPUT</c>
/// set, each frame is also saved there as a PNG for review.
/// </summary>
public sealed class ToolbarLayoutsScreenshotTests
{
    private const double TallHeight = 1200;

    [AvaloniaTheory]
    [InlineData( "defaults" )]
    [InlineData( "mixed" )]
    [InlineData( "mixed-simple" )]
    [InlineData( "items" )]
    [InlineData( "items-hidden" )]
    [InlineData( "narrow" )]
    [InlineData( "items-narrow" )]
    public async Task EachStateRendersTheGrids( string state )
    {
        await SettingsScreenshotTests.Render( "toolbar-grid-" + state, async ( window, _ ) =>
        {
            window.Height = TallHeight;
            Arrange( window, state );
            window.UpdateLayout( );
            await AboutWindowTests.Settle( );
            Scroll( window, state );
            window.UpdateLayout( );
        } );
    }

    private static void Scroll( EditorWindow window, string state )
    {
        if ( state.StartsWith( "items", StringComparison.Ordinal ) )
        {
            AboutWindowTests.Find<Button>( window, ToolbarNames.Restore ).BringIntoView( );

            return;
        }

        AboutWindowTests.Find<CheckBox>( window, ToolbarNames.Cell( ToolbarNames.LayoutRow( "useIcons" ), ToolbarLayout.Advanced ) ).BringIntoView( );
    }

    private static void Arrange( EditorWindow window, string state )
    {
        EditorTests.SelectSection( window, SettingsCatalogNames.Toolbar );
        if ( state.StartsWith( "mixed", StringComparison.Ordinal ) )
        {
            Mix( window );
        }

        if ( state == "mixed-simple" )
        {
            AboutWindowTests.Find<ComboBox>( window, FieldNames.Of( ToolbarLayoutSettings.Section, "layout" ) ).SelectedItem = "Simple";
        }

        if ( state == "items-hidden" )
        {
            HideItems( window );
        }

        if ( state.EndsWith( "narrow", StringComparison.Ordinal ) )
        {
            HideItems( window );
            window.Width = window.MinWidth;
        }
    }

    private static void Mix( EditorWindow window )
    {
        AboutWindowTests.Find<CheckBox>( window, ToolbarNames.Cell( ToolbarNames.LayoutRow( "presets" ), ToolbarLayout.Simple ) ).IsChecked = false;
        AboutWindowTests.Find<CheckBox>( window, ToolbarNames.Cell( ToolbarNames.LayoutRow( "quickColors" ), ToolbarLayout.Advanced ) ).IsChecked = false;
        AboutWindowTests.Find<CheckBox>( window, ToolbarNames.Cell( ToolbarNames.LayoutRow( "useIcons" ), ToolbarLayout.Simple ) ).IsChecked = false;
        AboutWindowTests.Find<CheckBox>( window, ToolbarNames.Cell( ToolbarNames.LayoutRow( "useIcons" ), ToolbarLayout.Regular ) ).IsChecked = false;
    }

    private static void HideItems( EditorWindow window )
    {
        AboutWindowTests.Find<CheckBox>( window, ToolbarNames.Cell( ToolbarNames.ItemRow( CommandIds.ToolText ), ToolbarLayout.Simple ) ).IsChecked = false;
        AboutWindowTests.Find<CheckBox>( window, ToolbarNames.Cell( ToolbarNames.ItemRow( CommandIds.ToolRectangle ),
            ToolbarLayout.Advanced ) ).IsChecked = false;

        AboutWindowTests.Find<CheckBox>( window, ToolbarNames.Cell( ToolbarNames.ItemRow( CommandIds.EditUndo ), ToolbarLayout.Regular ) ).IsChecked = false;
    }
}
