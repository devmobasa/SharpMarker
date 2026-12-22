using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

public sealed partial class SettingsScreenshotTests
{
    private const double DragHintScreenshotContextPixels = 180;

    private const double ToolRowScreenshotContextPixels = 360;

    [AvaloniaTheory]
    [InlineData( "hints" )]
    [InlineData( "suggestions" )]
    [InlineData( "tool-rows" )]
    public async Task DragShortcutSettingsAreReadable( string state )
    {
        var name = state switch
        {
            "hints" => "drag-tool-hints",
            "suggestions" => "drag-key-suggestions",
            _ => "drag-tool-rows"
        };

        await SettingsScreenshot.Render( name, ( window, _ ) =>
        {
            EditorTests.SelectSection( window, state == "hints" ? SettingsCatalogNames.Drawing : ConfiguratorSections.Keybindings );
            if ( state == "suggestions" )
            {
                AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, DragKeybindingNames.Suggest ) );
            }
            else if ( state == "hints" )
            {
                var field = AboutWindowTests.Find<CheckBox>( window, FieldNames.Of( SettingsCatalogNames.Drawing, "dragToolHints" ) );
                ScrollPast( field, DragHintScreenshotContextPixels );
            }
            else
            {
                var row = AboutWindowTests.Find<Border>( window, KeybindingNames.Of( KeybindingNames.Row, SharpMarker.Config.CommandIds.ToolLine ) );
                ScrollPast( row, ToolRowScreenshotContextPixels );
            }

            return Task.CompletedTask;
        } );
    }

    private static void ScrollPast( Control field, double context )
    {
        PageScroll.BringIntoView( field );
        var scroll = field.GetVisualAncestors( ).OfType<ScrollViewer>( ).First( );
        PageScroll.ScrollTo( scroll, scroll.Offset + new Vector( 0, context ) );
    }
}
