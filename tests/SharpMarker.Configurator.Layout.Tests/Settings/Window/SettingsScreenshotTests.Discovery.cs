using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

public sealed partial class SettingsScreenshotTests
{
    public static TheoryData<string, bool> DiscoveryStates
    {
        get
        {
            var cases = new TheoryData<string, bool>( );
            string[] states = ["changed", "changed-empty", "row-menu", "key-menu", "bind-menu", "colours", "filename", "filename-invalid", "hold-hints"];
            foreach ( var state in states )
            {
                cases.Add( state, false );
                cases.Add( state, true );
            }

            return cases;
        }
    }

    [AvaloniaTheory]
    [MemberData( nameof( DiscoveryStates ) )]
    public async Task DiscoveryStatesRenderInBothLanguages( string state, bool chinese )
    {
        var text = chinese ? ConfiguratorLanguages.Shipped.Resolve( SharpMarker.Config.UiLanguageNames.SimplifiedChinese, new( ) ) : ConfiguratorText.English;
        await SettingsScreenshot.Render( $"settings-discovery-{state}-{text.Language}", async ( window, document ) =>
        {
            window.Height = 1000;
            if ( state == "changed" )
            {
                document.Update( config => config with
                {
                    Drawing = config.Drawing with { DefaultThickness = 12 },
                    Toolbar = config.Toolbar.WithItemShownIn( ToolbarLayout.Simple, CommandIds.ToolPen, false ) with
                    {
                        ItemOrder = [CommandIds.ToolHighlighter, CommandIds.ToolPen]
                    },
                    Keybindings = config.Keybindings.SetItem( new( CommandIds.ToolPen ), ["Ctrl+K"] )
                } );
                window.Rebuild( );
            }

            switch ( state )
            {
                case "changed" or "changed-empty":
                    AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, "changed_settings" ) );

                    break;
                case "row-menu":
                    EditorTests.SelectSection( window, SettingsCatalogNames.Drawing );
                    var field = AboutWindowTests.Find<NumericUpDown>( window, "drawing_defaultThickness" );
                    var settingRow = field.GetVisualAncestors( ).OfType<Border>( ).First( row => row.ContextMenu is not null );
                    OpenDiscoveryMenu( window, settingRow );

                    break;
                case "key-menu":
                    EditorTests.SelectSection( window, ConfiguratorSections.Keybindings );
                    var more = AboutWindowTests.Find<Button>( window, "keybindings_more" );
                    more.Flyout!.ShowAt( more );

                    break;
                case "bind-menu":
                    EditorTests.SelectSection( window, ConfiguratorSections.Keybindings );
                    var row = AboutWindowTests.Find<Border>( window, KeybindingNames.Of( KeybindingNames.Row, CommandIds.ToolPen ) );
                    row.BringIntoView( );
                    window.UpdateLayout( );
                    OpenDiscoveryMenu( window, row );

                    break;
                case "colours":
                    EditorTests.SelectSection( window, "clickHighlight" );
                    var colour = AboutWindowTests.Find<ColorField>( window, "clickHighlight_fillColor" );
                    colour.Popup.ShowAt( colour );

                    break;
                case "filename" or "filename-invalid":
                    EditorTests.SelectSection( window, "capture" );
                    var template = AboutWindowTests.Find<TextBox>( window, "capture_filenameTemplate" );
                    SettingsWindowTests.Type( template, state == "filename" ? "%Y-%m-%d {board} {page}" : "{unknown}" );

                    break;
                default:
                    EditorTests.OpenSetting( window, ConfiguratorSections.Overlay, "holdHints" );
                    AboutWindowTests.Find<CheckBox>( window, "overlay_holdHints" ).BringIntoView( );

                    break;
            }

            await AboutWindowTests.Settle( );
        }, text: text );
    }

    private static void OpenDiscoveryMenu( Window window, Control row )
    {
        var point = row.TranslatePoint( new Avalonia.Point( row.Bounds.Width / 2, row.Bounds.Height / 2 ), window )!.Value;
        window.MouseMove( point );
        row.ContextMenu!.Open( row );
    }
}
