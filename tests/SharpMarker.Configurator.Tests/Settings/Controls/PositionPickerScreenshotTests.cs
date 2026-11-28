using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

/// <summary>
/// Renders each miniature-screen picker scrolled into view, in English and Simplified Chinese, at 1x and 2x: a chosen place with its
/// hint, the other chrome drawn faintly, keyboard focus on a place, and the toolbar's preview. With <c>WAYSCRIBER_SCREENSHOT_OUTPUT</c>
/// set, each frame is saved there as a PNG for review.
/// </summary>
public sealed class PositionPickerScreenshotTests
{
    private static readonly string StatusBar = FieldNames.Of( ConfiguratorSections.Overlay, StatusBarNames.PositionKey );

    private static readonly string Badge = FieldNames.Of( ConfiguratorSections.Overlay, "floatingBadgePosition" );

    private static readonly string InputHud = FieldNames.Of( ConfiguratorSections.InputHud, "position" );

    private static readonly string Preview = FieldNames.Of( ToolbarLayoutSettings.Section, "position" );

    /// <summary>Room kept in view around a picker, so its echo, hint and the row around it show too.</summary>
    private const double ViewMargin = 48;

    [AvaloniaTheory]
    [InlineData( false, false )]
    [InlineData( false, true )]
    [InlineData( null, false )]
    public async Task EachPickerRendersItsPlacesTheOtherChromeAndItsHint( bool? pseudo, bool minimum )
    {
        var locale = (pseudo is null ? "chinese" : "english") + (minimum ? "-minimum" : "");
        await SettingsWindowTests.WithText( ConfiguratorTestText.ForScenario( pseudo ), async ( window, document, _ ) =>
        {
            document.Update( config => config with
            {
                Overlay = config.Overlay with { StatusBarPosition = BadgePosition.BottomRight, FloatingBadgeAlways = true },
                InputHud = config.InputHud with { Enabled = true, Position = InputHudPosition.TopCenter },
                Toolbar = config.Toolbar with { PositionX = 0.3f, PositionY = 0.85f }
            } );

            window.Rebuild( );
            await Capture( window, ConfiguratorSections.Overlay, StatusBar, "position-status-" + locale, StatusBarNames.PositionKey );
            await Capture( window, ConfiguratorSections.Overlay, Badge, "position-badge-" + locale, "floatingBadgePosition" );
            await Capture( window, ToolbarLayoutSettings.Section, Preview, "position-toolbar-" + locale );
            EditorTests.SelectSection( window, ConfiguratorSections.InputHud );
            Assert.True( AboutWindowTests.Find<RadioButton>( window, InputHud + PositionPicker.PlaceInfix + "TopCenter" ).Focus( NavigationMethod.Tab ) );
            window.KeyPress( Key.Right, RawInputModifiers.None, PhysicalKey.ArrowRight, null );
            await Capture( window, ConfiguratorSections.InputHud, InputHud, "position-hud-" + locale );
        }, minimum: minimum );
    }

    /// <param name="key">The setting the target belongs to, whose tab and card are opened first.</param>
    private static async Task Capture( EditorWindow window, string section, string target, string name, string? key = null )
    {
        EditorTests.SelectSection( window, section );
        if ( key is not null )
        {
            EditorTests.OpenSetting( window, section, key );
        }

        window.UpdateLayout( );
        var control = AboutWindowTests.Find<Control>( window, target );
        control.BringIntoView( new Rect( control.Bounds.Size ).Inflate( ViewMargin ) );
        window.UpdateLayout( );
        await AboutWindowTests.Settle( );
        await ScreenshotScales.CaptureAll( window, name );
    }
}
