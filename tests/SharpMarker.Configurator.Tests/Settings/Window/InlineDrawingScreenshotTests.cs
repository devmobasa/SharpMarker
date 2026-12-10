using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using SharpMarker.Config;
using SharpMarker.Services.Previews;

namespace SharpMarker.Configurator.Tests;

public sealed class InlineDrawingScreenshotTests
{
    private const double ViewMargin = 156;

    [AvaloniaTheory]
    [InlineData( UiTheme.Dark, false )]
    [InlineData( UiTheme.Light, false )]
    [InlineData( UiTheme.Dark, true )]
    [InlineData( UiTheme.Light, true )]
    public async Task DrawingSamplesRenderInsideTheirCards( UiTheme theme, bool chinese )
    {
        var text = chinese ? ConfiguratorLanguage.Resolve( UiLanguageNames.SimplifiedChinese ) : ConfiguratorText.English;
        var variant = $"{theme.ToString( ).ToLowerInvariant( )}-{(chinese ? "zh-CN" : "en")}";
        await SettingsScreenshotTests.Render( "drawing-inline-text-" + variant, async ( window, document ) =>
        {
            document.Update( config => config with
            {
                Ui = config.Ui with { Theme = theme },
                Drawing = config.Drawing with { DefaultThickness = 15, StrokeHalo = StrokeHalo.On, TextHalo = true, FontSize = 36 }
            } );
            window.Rebuild( );
            await ScrollTo( window, "defaultThickness" );
            await ScreenshotScales.CaptureAll( window, "drawing-inline-pen-halo-" + variant );
            await ScrollTo( window, "smoothingPasses" );
            await ScreenshotScales.CaptureAll( window, "drawing-inline-smoothing-" + variant );
            await ScrollTo( window, "fontSize" );
        }, text: text );
    }

    [AvaloniaTheory]
    [InlineData( UiLanguageNames.English )]
    [InlineData( UiLanguageNames.SimplifiedChinese )]
    public async Task DrawingPreviewShowsTheWarningForAFaintMappedPenWithHalo( string language )
    {
        var text = ConfiguratorLanguage.Resolve( language );
        var profile = new RenderProfileConfig { Id = "pale", Mappings = [new( ) { From = "#FF4040", To = "#F8F9FC" }] };
        await SettingsScreenshotTests.Render( $"drawing-preview-mapped-pen-warning-{language}", async ( window, document ) =>
        {
            document.Update( config => config with
            {
                Drawing = config.Drawing with { DefaultColor = "red", StrokeHalo = StrokeHalo.On },
                RenderProfiles = config.RenderProfiles with { Active = profile.Id, Profiles = [profile] }
            } );
            window.Rebuild( );
            EditorTests.SelectSection( window, SettingsCatalogNames.Drawing );
            var image = AboutWindowTests.Find<Control>( window, StylePreviewNames.Image( StylePreviewBoard.Whiteboard ) );

            PageScroll.BringIntoView( image );
            await AboutWindowTests.Settle( );

            Assert.True( AboutWindowTests.Find<Border>( window, StylePreviewNames.Warning( StylePreviewBoard.Whiteboard ) ).IsVisible );
        }, text: text );
    }

    private static async Task ScrollTo( EditorWindow window, string key )
    {
        EditorTests.OpenSetting( window, SettingsCatalogNames.Drawing, key );
        var image = AboutWindowTests.Find<Control>( window, FieldNames.Of( SettingsCatalogNames.Drawing, key ) + "_sample" );
        image.BringIntoView( new Rect( image.Bounds.Size ).Inflate( ViewMargin ) );
        window.UpdateLayout( );
        await AboutWindowTests.Settle( );
    }
}
