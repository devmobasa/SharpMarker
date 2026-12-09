using SharpMarker.Config;
using SharpMarker.Services.Previews;

namespace SharpMarker.Services.Tests;

/// <summary>The settings preview passes default and unavailable desktop accents through to the renderer's theme default.</summary>
public sealed class ChromeAccentPreviewTests
{
    [Fact]
    public void ThemePreviewUsesTheComposersPixelSizeAtFractionalScale( )
    {
        using var renderer = new StylePreviewRenderer( );

        var pixels = renderer.RenderChrome( new UiConfig( ), 160, 56, 5.0 / 3 );

        Assert.Equal( (267, 93), (pixels.Width, pixels.Height) );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void AnUnavailableDesktopAccentUsesTheThemeDefaultAndCustomBlueStaysExplicit( bool light )
    {
        using var renderer = new StylePreviewRenderer( );
        var ui = new UiConfig { Theme = light ? UiTheme.Light : UiTheme.Dark };
        var standard = renderer.RenderChrome( ui, 160, 48, 1 );
        var unavailable = renderer.RenderChrome( ui with { Accent = UiAccentNames.Desktop }, 160, 48, 1 );
        var custom = renderer.RenderChrome( ui with { Accent = "#3584E4" }, 160, 48, 1 );

        Assert.Equal( standard.Bgra.ToArray( ), unavailable.Bgra.ToArray( ) );
        Assert.NotEqual( standard.Bgra.ToArray( ), custom.Bgra.ToArray( ) );
    }
}
