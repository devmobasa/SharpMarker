using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

public sealed class ColourCardScreenshotTests
{
    private const double ViewMargin = 108;

    [AvaloniaTheory]
    [InlineData( UiTheme.Dark, false )]
    [InlineData( UiTheme.Light, false )]
    [InlineData( UiTheme.Dark, true )]
    [InlineData( UiTheme.Light, true )]
    public async Task ColourCardsAndTheSaveBarRender( UiTheme theme, bool chinese )
    {
        var text = chinese ? ConfiguratorLanguage.Resolve( UiLanguageNames.SimplifiedChinese ) : ConfiguratorText.English;
        var variant = $"{theme.ToString( ).ToLowerInvariant( )}-{(chinese ? "zh-CN" : "en")}";
        await SettingsScreenshotTests.Render( "colour-profile-mapping-editor-" + variant, async ( window, document ) =>
        {
            document.Update( config => config with { Ui = config.Ui with { Theme = theme }, RenderProfiles = ExampleProfile( ) } );
            window.Rebuild( );
            EditorTests.OpenSetting( window, ConfiguratorSections.Overlay, "colorProfile" );
            await ScrollTo( window, FieldNames.Of( ConfiguratorSections.Overlay, "colorProfile" ) );
            await ScreenshotScales.CaptureAll( window, "colour-profile-fallback-choices-" + variant );

            EditorTests.SelectSection( window, ConfiguratorSections.Presets );
            await ScrollTo( window, "palette_0_gallery" );
            await ScreenshotScales.CaptureAll( window, "quick-colour-swatch-gallery-" + variant );
            AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, "palette_0_gallery" ) );
            await ScreenshotScales.CaptureAll( window, "quick-colour-editor-revealed-" + variant );

            EditorTests.SelectSection( window, RenderProfileNames.Section );
            window.Height = 1080;
            AboutWindowTests.SelectRadio( window, "profile_pick_print" );
            await ScrollTo( window, "profile_preview_print" );
            AssertProfileCardLayout( window, "profile_preview_print" );
            await ScreenshotScales.CaptureAll( window, "colour-profile-cards-" + variant );
            AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, EditorNames.Discard ) );
            await ScreenshotScales.CaptureAll( window, "colour-revert-confirmation-" + variant );
            AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, EditorNames.Discard + ConfirmAction.CancelSuffix ) );

            AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, "profile_0_edit" ) );
            await ScrollTo( window, "profile_0_0_to" );
            AssertProfileCardLayout( window, "profile_preview_ocean" );
        }, text: text );
    }

    private static void AssertProfileCardLayout( Window window, string name )
    {
        var preview = AboutWindowTests.Find<StylePreviewImage>( window, name );
        var card = preview.GetVisualAncestors( ).OfType<Border>( ).First( );

        Assert.Equal( new Thickness( 2 * CompanionTheme.Unit ), card.Padding );
        Assert.Equal( 144, preview.Bounds.Height, 1.0 );
    }

    private static RenderProfilesConfig ExampleProfile( ) => new( )
    {
        Profiles =
        [
            new( )
            {
                Id = "ocean",
                Name = "Ocean",
                Mappings = [new( ) { From = "#FF4040", To = "#35C0E8" }]
            }
        ]
    };

    private static async Task ScrollTo( Window window, string name )
    {
        window.UpdateLayout( );
        var control = AboutWindowTests.Find<Control>( window, name );
        control.BringIntoView( new Rect( control.Bounds.Size ).Inflate( ViewMargin ) );
        window.UpdateLayout( );
        await AboutWindowTests.Settle( );
    }
}
