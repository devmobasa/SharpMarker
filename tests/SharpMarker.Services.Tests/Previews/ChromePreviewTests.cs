using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Services.Previews;

namespace SharpMarker.Services.Tests;

public sealed class ChromePreviewTests
{
    private static readonly ChromePreviewSample Sample = new( "Ctrl Z", "Left click", "Ctrl", new EnglishStylePreviewText( ), new EnglishChromePreviewText( ) );

    [Theory]
    [InlineData( ChromePreviewKind.StatusBar )]
    [InlineData( ChromePreviewKind.ZoomPill )]
    public void PillPreviewsUseOverlayColoursAndRefreshWhenTheDraftChanges( ChromePreviewKind kind )
    {
        using var renderer = new StylePreviewRenderer( );
        var draft = new AppConfig
        {
            Overlay = new( )
            {
                StatusBarPosition = BadgePosition.TopLeft,
                ZoomPillPosition = BadgePosition.TopLeft,
                StatusBarBackground = "#123456",
                ZoomPillBackground = "#123456"
            }
        };
        var original = renderer.RenderChrome( draft, kind, 640, 160, 1, 0, Sample );
        Assert.Equal( new Rgba( 18, 52, 86 ), Pixel( original, 10, 20 ) );
        var before = original.Bgra.ToArray( );
        var changed = draft with
        {
            Overlay = draft.Overlay with
            {
                StatusBarBackground = "#654321",
                ZoomPillBackground = "#654321",
                StatusBarFontFamily = "Serif",
                ZoomPillFontFamily = "Serif"
            }
        };
        var after = renderer.RenderChrome( changed, kind, 640, 160, 1, 0, Sample );
        Assert.Equal( new Rgba( 101, 67, 33 ), Pixel( after, 10, 20 ) );
        Assert.NotEqual( before, after.Bgra.ToArray( ) );
    }

    [Fact]
    public void FractionalScalingUsesTheComposersHalfPixelRounding( )
    {
        using var renderer = new StylePreviewRenderer( );
        var pixels = renderer.RenderChrome( new( ), ChromePreviewKind.Spotlight, 303, 161, 1.5, 0, Sample );
        Assert.Equal( 455, pixels.Width );
        Assert.Equal( 242, pixels.Height );
    }

    [Theory]
    [InlineData( 1 )]
    [InlineData( 2 )]
    public void ClickPreviewUsesTheConfiguredRingColourRadiusFillAndLifetime( int scale )
    {
        using var renderer = new StylePreviewRenderer( );
        var config = new AppConfig { ClickHighlight = new( ) { FillColor = "#ff0000ff", OutlineColor = "#00ff00ff", Radius = 40, DurationMs = 500 } };
        var start = renderer.RenderChrome( config, ChromePreviewKind.ClickHighlight, 320, 160, scale, 0, Sample );
        Assert.Equal( new Rgba( 255, 0, 0 ), Pixel( start, 160 * scale, 80 * scale ) );
        Assert.True( Pixel( start, 170 * scale, 80 * scale ).G > 200 );
        var startOutside = Pixel( start, 180 * scale, 80 * scale );
        var startCenter = Pixel( start, 160 * scale, 80 * scale );
        var middle = renderer.RenderChrome( config, ChromePreviewKind.ClickHighlight, 320, 160, scale, 250, Sample );
        Assert.NotEqual( startOutside, Pixel( middle, 180 * scale, 80 * scale ) );
        var gone = renderer.RenderChrome( config, ChromePreviewKind.ClickHighlight, 320, 160, scale, 500, Sample );
        Assert.NotEqual( startCenter, Pixel( gone, 160 * scale, 80 * scale ) );
        Assert.Equal( 320 * scale, gone.Width );
    }

    [Fact]
    public void EveryAuthoredClickAppearanceOptionChangesTheSamplePixels( )
    {
        using var renderer = new StylePreviewRenderer( );
        var draft = new AppConfig { ClickHighlight = new( ) { FillColor = "#ff0000ff", OutlineColor = "#00ff00ff" } };
        var normal = renderer.RenderChrome( draft, ChromePreviewKind.ClickHighlight, 320, 160, 1, 100, Sample ).Bgra.ToArray( );
        ClickHighlightConfig[] changes =
        [
            draft.ClickHighlight with { Radius = 80 },
            draft.ClickHighlight with { OutlineThickness = 10 },
            draft.ClickHighlight with { DurationMs = 1000 },
            draft.ClickHighlight with { FillColor = "#0000ffff" },
            draft.ClickHighlight with { OutlineColor = "#0000ffff" },
            draft.ClickHighlight with { UsePenColor = true }
        ];
        foreach ( var click in changes )
        {
            var changed = renderer.RenderChrome( draft with { ClickHighlight = click }, ChromePreviewKind.ClickHighlight, 320, 160, 1, 100, Sample );
            Assert.NotEqual( normal, changed.Bgra.ToArray( ) );
        }
    }

    [Fact]
    public void SpotlightPixelsFollowDimAndFeatherWhileItsOpeningStaysClear( )
    {
        using var renderer = new StylePreviewRenderer( );
        var draft = new AppConfig { Overlay = new( ) { SpotlightDimOpacity = .8f, SpotlightFeather = 0, SpotlightMagnification = 1 } };
        var hard = renderer.RenderChrome( draft, ChromePreviewKind.Spotlight, 320, 160, 1, 0, Sample );
        var hardCorner = Pixel( hard, 2, 2 );
        Assert.True( Pixel( hard, 160, 80 ).R > hardCorner.R );
        var hardPixels = hard.Bgra.ToArray( );
        var soft = renderer.RenderChrome( draft with { Overlay = draft.Overlay with { SpotlightFeather = .8f } },
            ChromePreviewKind.Spotlight, 320, 160, 1, 0, Sample ).Bgra.ToArray( );
        Assert.NotEqual( hardPixels, soft );
        var light = renderer.RenderChrome( draft with { Overlay = draft.Overlay with { SpotlightDimOpacity = .2f } },
            ChromePreviewKind.Spotlight, 320, 160, 1, 0, Sample );
        Assert.True( hardCorner.R < Pixel( light, 2, 2 ).R );
        var magnified = renderer.RenderChrome( draft with { Overlay = draft.Overlay with { SpotlightMagnification = 2 } },
            ChromePreviewKind.Spotlight, 320, 160, 1, 0, Sample );
        Assert.NotEqual( hardPixels, magnified.Bgra.ToArray( ) );
    }

    [Fact]
    public void HudPixelsFollowMouseRepeatFontAndEntrySettings( )
    {
        using var renderer = new StylePreviewRenderer( );
        var draft = new AppConfig( );
        var normal = renderer.RenderChrome( draft, ChromePreviewKind.InputHud, 480, 160, 1, 0, Sample ).Bgra.ToArray( );
        InputHudConfig[] changes =
        [
            draft.InputHud with { ShowMouse = false },
            draft.InputHud with { CombineRepeats = false },
            draft.InputHud with { FontSize = 24 },
            draft.InputHud with { MaxEntries = 1 },
            draft.InputHud with { ShowBareModifiers = true }
        ];
        foreach ( var hud in changes )
        {
            var changed = renderer.RenderChrome( draft with { InputHud = hud }, ChromePreviewKind.InputHud, 480, 160, 1, 0, Sample );
            Assert.NotEqual( normal, changed.Bgra.ToArray( ) );
        }
    }

    private static Rgba Pixel( RasterPixels pixels, int x, int y )
    {
        var offset = (y * pixels.Width + x) * 4;
        var bytes = pixels.Bgra.Span;

        return new( bytes[offset + 2], bytes[offset + 1], bytes[offset], bytes[offset + 3] );
    }
}
