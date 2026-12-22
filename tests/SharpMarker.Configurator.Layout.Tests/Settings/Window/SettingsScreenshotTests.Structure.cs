using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using SharpMarker.Config;
using SharpMarker.Services.Diagnostics;

namespace SharpMarker.Configurator.Tests;

public sealed partial class SettingsScreenshotTests
{
    public static TheoryData<string, bool> StructureStates
    {
        get
        {
            var cases = new TheoryData<string, bool>( );
            string[] states =
            [
                "capture", "groups", "requires", "advanced", "advanced-collapsed", "sidebar", "font-popover",
                "segments", "segments-narrow", "click", "hud", "spotlight", "group-search"
            ];
            foreach ( var state in states )
            {
                cases.Add( state, false );
                cases.Add( state, true );
            }

            return cases;
        }
    }

    [AvaloniaTheory]
    [MemberData( nameof( StructureStates ) )]
    public async Task StructureStatesRenderInBothLanguagesAndScales( string state, bool chinese )
    {
        var text = chinese ? ConfiguratorLanguages.Shipped.Resolve( UiLanguageNames.SimplifiedChinese, new( ) ) : ConfiguratorText.English;
        await SettingsScreenshot.Render( $"settings-structure-{state}-{text.Language}", async ( window, document ) =>
        {
            window.Width = state switch
            {
                "segments-narrow" => 640,
                "sidebar" => 960,
                _ => 1100
            };
            document.Update( config => config with { Ui = config.Ui with { ReducedMotion = ReducedMotion.On } } );
            window.Rebuild( );
            PrepareStructureState( window, document, state );
            await AboutWindowTests.Settle( );
            if ( state == "sidebar" )
            {
                var sections = EditorTests.Sections( window );
                sections.ScrollIntoView( sections.Items.OfType<ListBoxItem>( ).Last( ) );
                await AboutWindowTests.Settle( );
            }
        }, text: text );
    }

    private static void PrepareStructureState( EditorWindow window, ConfigurationDocument document, string state )
    {
        switch ( state )
        {
            case "capture":
                window.Height = 1400;
                EditorTests.SelectSection( window, "capture" );

                break;
            case "groups":
                EditorTests.SelectSection( window, SettingsCatalogNames.Drawing );
                window.Height = 1400;

                break;
            case "requires":
                EditorTests.SelectSection( window, "daemon" );

                break;
            case "advanced":
                document.Update( config => config with { Performance = config.Performance with { BufferCount = 4 } } );
                window.Rebuild( );
                EditorTests.SelectSection( window, "performance" );

                break;
            case "advanced-collapsed":
                EditorTests.SelectSection( window, "daemon" );
                AboutWindowTests.Find<Expander>( window, "settings_card_daemon_advanced" ).BringIntoView( );

                break;
            case "group-search":
                SettingsSearchWindowTests.Search( window, "floating badge" );

                break;
            case "font-popover":
                EditorTests.SelectSection( window, SettingsCatalogNames.Drawing );
                var font = FontPopoverTests.Field( window, "drawing_fontFamily" );
                font.Button.BringIntoView( );
                window.UpdateLayout( );
                FontPopoverTests.Open( font );

                break;
            case "sidebar":
                document.Update( config => config with
                {
                    Daemon = config.Daemon with { Enabled = false },
                    Keybindings = config.Keybindings
                        .SetItem( new( CommandIds.ToolPen ), ["Ctrl+Alt+Shift+K"] )
                        .SetItem( new( "tool.eraser" ), ["Ctrl+Alt+Shift+K"] )
                } );
                window.Rebuild( );
                window.DiagnosticsSource = _ => Task.FromResult<DoctorReport?>( DiagnosticsSamples.Report( ) );
                window.RefreshSidebarStatus( );

                break;
            case "segments" or "segments-narrow":
                EditorTests.SelectSection( window, "pdf" );

                break;
            case "click":
                EditorTests.SelectSection( window, "clickHighlight" );

                break;
            case "hud":
                EditorTests.SelectSection( window, "inputHud" );
                AboutWindowTests.Find<Control>( window, "inputHud_fontSize_preview" ).BringIntoView( );

                break;
            default:
                EditorTests.OpenSetting( window, ConfiguratorSections.Overlay, "spotlightDimOpacity" );
                AboutWindowTests.Find<Control>( window, "overlay_spotlightDimOpacity_preview" ).BringIntoView( );

                break;
        }
    }
}
