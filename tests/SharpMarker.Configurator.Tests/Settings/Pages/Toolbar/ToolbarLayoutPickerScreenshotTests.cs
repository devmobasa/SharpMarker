using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

public sealed class ToolbarLayoutPickerScreenshotTests
{
    private const double ViewMargin = 70;

    [AvaloniaTheory]
    [InlineData( UiTheme.Dark, false )]
    [InlineData( UiTheme.Light, false )]
    [InlineData( UiTheme.Dark, true )]
    [InlineData( UiTheme.Light, true )]
    public async Task ToolbarLayoutCardsAndPositionScreenRender( UiTheme theme, bool chinese )
    {
        var text = chinese ? ConfiguratorLanguage.Resolve( UiLanguageNames.SimplifiedChinese ) : ConfiguratorText.English;
        var variant = $"{theme.ToString( ).ToLowerInvariant( )}-{(chinese ? "zh-CN" : "en")}";
        await SettingsScreenshotTests.Render( "toolbar-layout-search-spotlight-" + variant, async ( window, document ) =>
        {
            document.Update( config => config with { Ui = config.Ui with { Theme = theme } } );
            window.Rebuild( );
            EditorTests.OpenSetting( window, ToolbarLayoutSettings.Section, "positionY" );
            await ScrollTo( window, FieldNames.Of( ToolbarLayoutSettings.Section, "position" ) );
            await ScreenshotScales.CaptureAll( window, "toolbar-position-screen-" + variant );
            EditorTests.OpenSetting( window, ToolbarLayoutSettings.Section, "layout" );
            await ScrollTo( window, FieldNames.Of( ToolbarLayoutSettings.Section, "layout" ) );
            var picker = AboutWindowTests.Find<Control>( window, FieldNames.Of( ToolbarLayoutSettings.Section, "layout" ) );
            var thumbnails = picker.GetVisualDescendants( ).OfType<StylePreviewImage>( ).ToArray( );
            Assert.Equal( 3, thumbnails.Length );
            Assert.All( thumbnails, thumbnail => Assert.NotNull( thumbnail.Source ) );
            await ScreenshotScales.CaptureAll( window, "toolbar-layout-cards-" + variant );
            window.ApplyReducedMotion( true );
            SettingsSearchWindowTests.Search( window, chinese ? "布局" : "layout" );
            AboutWindowTests.Click( AboutWindowTests.Find<Button>( window,
                SearchResultsView.ResultName( SearchKind.Setting, ToolbarLayoutSettings.Section, "layout" ) ) );
        }, text: text );
    }

    private static async Task ScrollTo( Window window, string name )
    {
        window.UpdateLayout( );
        var target = AboutWindowTests.Find<Control>( window, name );
        target.BringIntoView( new Rect( target.Bounds.Size ).Inflate( ViewMargin ) );
        window.UpdateLayout( );
        await AboutWindowTests.Settle( );
    }
}
