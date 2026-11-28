using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

/// <summary>
/// Renders the structured controls: the colour flyout, the font picker and font cycle, the sliders, the toolbar items card and the board
/// removal notice. With <c>WAYSCRIBER_SCREENSHOT_OUTPUT</c> set, each frame is also saved there as a PNG for review.
/// </summary>
public sealed class ControlsScreenshotTests
{
    private static readonly BoardsConfig Boards = new( )
    {
        Start = "kanban",
        Templates =
        [
            new( ) { Id = "overlay", Name = "Desktop", Pinned = true },
            new( ) { Id = "kanban", Name = "Kanban", Color = "#203040", Paper = "grid", Spacing = 48, PenColor = "#ffd166" }
        ]
    };

    [AvaloniaTheory]
    [InlineData( "colour-flyout" )]
    [InlineData( "colour-flyout-invalid" )]
    [InlineData( "font-picker" )]
    [InlineData( "font-cycle" )]
    [InlineData( "sliders" )]
    [InlineData( "sliders-toolbar" )]
    [InlineData( "toolbar-items" )]
    [InlineData( "toolbar-items-narrow" )]
    [InlineData( "board-removed" )]
    [InlineData( "folder-fields" )]
    public async Task EachControlStateRendersTheWholeWindow( string state )
    {
        await SettingsScreenshotTests.Render( "controls-" + state, async ( window, document ) =>
        {
            Arrange( window, document, state );
            await AboutWindowTests.Settle( );
            if ( state.StartsWith( "colour-flyout", StringComparison.Ordinal ) )
            {
                var color = AboutWindowTests.Find<ColorField>( window, BoardsNames.Template( 1, BoardsNames.Color ) );
                color.Popup.ShowAt( color );
                await AboutWindowTests.Settle( );
                SettingsWindowTests.Type( color.HexBox, state.EndsWith( "invalid", StringComparison.Ordinal ) ? "#20304" : "#203040" );
            }
        } );
    }

    private static void Arrange( EditorWindow window, ConfigurationDocument document, string state )
    {
        window.Height = 900;
        switch ( state )
        {
            case "colour-flyout" or "colour-flyout-invalid" or "board-removed":
                BoardsPage( window, document, state );

                break;
            case "font-picker" or "font-cycle" or "sliders":
                Drawing( window, document, state );

                break;
            case "folder-fields":
                EditorTests.SelectSection( window, "capture" );

                break;
            default:
                Toolbar( window, document, state );

                break;
        }
    }

    private static void BoardsPage( EditorWindow window, ConfigurationDocument document, string state )
    {
        window.Height = 1500;
        document.Update( config => config with { Boards = Boards } );
        window.Rebuild( );
        EditorTests.SelectSection( window, ConfiguratorSections.Boards );
        if ( state == "board-removed" )
        {
            window.Height = 1100;
            BoardGalleryTestActions.Invoke( window, "overlay", BoardsNames.Reset );

            return;
        }

        window.Height = 1100;
        BoardGalleryTestActions.Select( window, "kanban" );
    }

    private static void Drawing( EditorWindow window, ConfigurationDocument document, string state )
    {
        window.Height = state == "font-picker" ? 700 : 1300;
        EditorTests.SelectSection( window, SettingsCatalogNames.Drawing );
        if ( state == "font-cycle" )
        {
            document.Update( config => config with { Drawing = config.Drawing with { FontCycle = ["Sans", "Missing Face", "Serif", "Monospace"] } } );
            window.Rebuild( );
            EditorTests.SelectSection( window, SettingsCatalogNames.Drawing );
        }
        else if ( state == "font-picker" )
        {
            FontPopoverTests.Open( FontPopoverTests.Field( window, "drawing_fontFamily" ) );
        }
        else
        {
            AboutWindowTests.Find<Avalonia.Controls.Slider>( window, FieldNames.Of( SettingsCatalogNames.Drawing, "smoothingPasses" ) ).Value = 5;
        }
    }

    private static void Toolbar( EditorWindow window, ConfigurationDocument document, string state )
    {
        window.Height = 2100;
        if ( state == "toolbar-items-narrow" )
        {
            window.Width = window.MinWidth;
        }

        if ( state != "sliders-toolbar" )
        {
            document.Update( config => config with
            {
                Toolbar = config.Toolbar with
                {
                    HiddenItems = ["tool.laser", "tool.highlighter", "future.item"],
                    ItemOrder = ["tool.text", CommandIds.ToolPen]
                }
            } );

            window.Rebuild( );
        }
        else
        {
            window.Height = 1100;
        }

        EditorTests.SelectSection( window, SettingsCatalogNames.Toolbar );
    }
}
