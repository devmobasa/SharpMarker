using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using SharpMarker.Config;
using static SharpMarker.Configurator.Tests.HyprlandTestBinds;

namespace SharpMarker.Configurator.Tests;

/// <summary>The Keybindings page inside Hyprland: the "Taken by Hyprland" filter, the badges, the recording warning and finding a taken key.</summary>
public sealed partial class SettingsScreenshotTests
{
    private const double NarrowToolbarHeight = 250;

    [AvaloniaTheory]
    [InlineData( "filter", false )]
    [InlineData( "filter", true )]
    [InlineData( "badges", false )]
    [InlineData( "warning", false )]
    [InlineData( "warning", true )]
    [InlineData( "find", false )]
    [InlineData( "narrow", false )]
    public async Task EachHyprlandKeybindingStateRendersTheWholeWindow( string state, bool chinese )
    {
        var text = chinese ? ConfiguratorTestText.ForScenario( null ) : ConfiguratorText.English;
        var name = "settings-hyprland-" + state + (chinese ? "-zh" : "");
        await SettingsScreenshot.Render( name, async ( window, _ ) =>
        {
            ArrangeHyprland( window, state );
            EditorTests.SelectSection( window, ConfiguratorSections.Keybindings );
            ActHyprland( window, state );
            await AboutWindowTests.Settle( );
            if ( state is "narrow" )
            {
                ScrollPastToolbar( window );
                await AboutWindowTests.Settle( );
            }
        }, Source( Reading( [.. All] ) ), text );
    }

    private static void ArrangeHyprland( EditorWindow window, string state )
    {
        if ( state is "narrow" )
        {
            window.Width = window.MinWidth;
            window.Height = window.MinHeight;
        }

        window.Rebuild( );
    }

    private static void ActHyprland( EditorWindow window, string state )
    {
        switch ( state )
        {
            case "filter" or "narrow":
                ClickHyprland( window, KeybindingNames.Filter( KeybindingFilter.TakenByHyprland ) );

                break;
            case "badges":
                SettingsWindowTests.Type( AboutWindowTests.Find<TextBox>( window, KeybindingNames.Search ), "passthrough" );

                break;
            case "warning":
                SettingsWindowTests.Type( AboutWindowTests.Find<TextBox>( window, KeybindingNames.Search ), CommandIds.ToolPen );
                ClickHyprland( window, KeybindingNames.Of( KeybindingNames.Add, CommandIds.ToolPen ) );
                window.KeyPress( Key.K, RawInputModifiers.Control | RawInputModifiers.Alt, PhysicalKey.K, null );

                break;
            case "find":
                ClickHyprland( window, KeybindingNames.Find );
                window.KeyPress( Key.F10, RawInputModifiers.Shift, PhysicalKey.F10, null );

                break;
        }
    }

    /// <summary>Scrolls the page past its toolbar, which fills a narrow window, to the rows and their badges.</summary>
    private static void ScrollPastToolbar( EditorWindow window )
    {
        var page = window
            .GetVisualDescendants( )
            .OfType<ScrollViewer>( )
            .OrderByDescending( scroll => scroll.Extent.Height )
            .First( );

        page.Offset = new Avalonia.Vector( 0, NarrowToolbarHeight );
    }

    private static void ClickHyprland( Window window, string name ) => AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, name ) );
}
